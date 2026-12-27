using System.Diagnostics;
using System.Text.Json;
using Gise.Contracts.Events;
using Gise.Notification.Application.Interfaces;
using Gise.Notification.Domain.Entities;
using Gise.Notification.Persistence.Contexts;

namespace Gise.Notification.Persistence.Repositories;

public sealed class OutboxMessageRepository : IOutboxMessageRepository
{
    private readonly NotificationDbContext _context;

    public OutboxMessageRepository(NotificationDbContext context)
    {
        _context = context;
    }

    public async Task AddCampaignEventAsync<TEvent>(Guid campaignId, TEvent payload, CancellationToken cancellationToken) where TEvent : notnull
        => await _context.OutboxMessages.AddAsync(new OutboxMessage
        {
            Topic = Kafka.CampaignEventsTopic,
            Type = typeof(TEvent).Name,
            Key = campaignId.ToString(),
            Payload = JsonSerializer.Serialize(payload, JsonSerializerOptions.Web),
            TraceParent = Activity.Current?.Id
        }, cancellationToken);
}
