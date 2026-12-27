using Gise.Notification.Application.Emails;
using Gise.Notification.Application.Interfaces;
using Gise.Notification.Domain.Entities;
using Gise.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Gise.Notification.InboxWorker;

// Inbox döngüsünden ayrı: büyük bir kampanya bilet e-postalarını bekletmez.
public sealed class CampaignSender : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<CampaignSender> _logger;
    private readonly IEmailSender _emailSender;
    private readonly int _dailyLimit;
    private readonly int _batchSize;
    private readonly TimeSpan _pollInterval;
    private readonly int _maxRetryCount;
    private readonly TimeSpan _sendTimeout;
    private readonly string _unsubscribeUrl;
    private readonly TimeZoneInfo _timeZone;

    public CampaignSender(IServiceScopeFactory scopeFactory, ILogger<CampaignSender> logger, IConfiguration configuration, IEmailSender emailSender)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _emailSender = emailSender;

        var campaign = configuration.GetRequiredSection("Campaign");
        _dailyLimit = campaign.GetValue<int>("DailyEmailLimit");
        _batchSize = campaign.GetValue<int>("BatchSize");
        _pollInterval = TimeSpan.FromSeconds(campaign.GetValue<int>("PollIntervalSeconds"));
        _maxRetryCount = campaign.GetValue<int>("MaxRetryCount");
        _sendTimeout = TimeSpan.FromSeconds(campaign.GetValue<int>("SendTimeoutSeconds"));

        var notification = configuration.GetRequiredSection("Notification");
        _unsubscribeUrl = $"{notification["WebBaseUrl"]?.TrimEnd('/')}/abonelik-iptali";
        _timeZone = TimeZoneInfo.FindSystemTimeZoneById(notification["TimeZone"] ?? throw new InvalidOperationException("Notification:TimeZone ayarı eksik."));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SendPendingAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Kampanya gönderim turu tamamlanamadı.");
            }

            await Task.Delay(_pollInterval, stoppingToken);
        }
    }

    private async Task SendPendingAsync(CancellationToken cancellationToken)
    {
        // Günlük sınır: aynı Gmail hesabından parola ve bilet e-postaları da gider.
        var allowed = Math.Min(_batchSize, _dailyLimit - await SentTodayAsync(cancellationToken));

        for (var i = 0; i < allowed; i++)
        {
            if (!await SendNextAsync(cancellationToken))
                break;
        }
    }

    private async Task<int> SentTodayAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InboxWorkerDbContext>();

        var today = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _timeZone).Date;
        var startOfDay = TimeZoneInfo.ConvertTimeToUtc(today, _timeZone);
        return await db.CampaignDeliveries.CountAsync(d => d.SentAt >= startOfDay, cancellationToken);
    }

    // false: bekleyen yok ya da gönderilemedi; SMTP sorunluysa tur burada biter.
    private async Task<bool> SendNextAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<InboxWorkerDbContext>();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // SKIP LOCKED: kopyalar aynı alıcıya iki kez göndermez.
        var delivery = (await db.CampaignDeliveries
            .FromSql($"""
                SELECT d.* FROM campaign_deliveries d
                WHERE d.status = 'Pending'
                  AND (d.next_attempt_at IS NULL OR d.next_attempt_at <= now())
                ORDER BY d.created_at, d.id
                LIMIT 1
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken))
            .FirstOrDefault();

        if (delivery is null)
            return false;

        var campaign = await db.Campaigns.AsNoTracking().SingleAsync(c => c.Id == delivery.CampaignId, cancellationToken);
        var subscriber = await db.CampaignSubscribers.AsNoTracking().SingleAsync(s => s.Id == delivery.SubscriberId, cancellationToken);
        var succeeded = true;

        if (subscriber.IsSubscribed)
            succeeded = await TrySendAsync(campaign, subscriber, delivery, cancellationToken);
        else
            delivery.Status = CampaignDeliveryStatus.Skipped;

        // Kapanışta da yazılır: gönderilmiş e-posta ikinci kez gitmesin.
        await db.SaveChangesAsync(CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);

        return succeeded;
    }

    private async Task<bool> TrySendAsync(Campaign campaign, CampaignSubscriber subscriber, CampaignDelivery delivery, CancellationToken cancellationToken)
    {
        var email = EmailTemplates.Campaign(campaign.Title, campaign.Description, $"{_unsubscribeUrl}?t={subscriber.UnsubscribeToken}");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(_sendTimeout);

        try
        {
            await _emailSender.SendAsync(subscriber.Email, email.Subject, email.HtmlBody, timeout.Token);

            delivery.Status = CampaignDeliveryStatus.Sent;
            delivery.SentAt = DateTime.UtcNow;
            delivery.Error = null;
            return true;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            delivery.RetryCount++;
            delivery.Error = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;

            if (delivery.RetryCount >= _maxRetryCount)
            {
                delivery.Status = CampaignDeliveryStatus.Failed;
                _logger.LogError(ex, "Kampanya e-postası {Id} {RetryCount} denemede gönderilemedi.", delivery.Id, delivery.RetryCount);
            }
            else
            {
                // Gecikme saatlere uzar: SMTP kesintisi ya da Gmail'in günlük sınırı kalıcı hata sayılmasın.
                delivery.NextAttemptAt = DateTime.UtcNow.AddMinutes(Math.Min(Math.Pow(2, delivery.RetryCount), 360));
                _logger.LogWarning(ex, "Kampanya e-postası {Id} gönderilemedi, {RetryCount}. deneme {NextAttemptAt} sonrasında.",
                    delivery.Id, delivery.RetryCount, delivery.NextAttemptAt);
            }

            return false;
        }
    }
}
