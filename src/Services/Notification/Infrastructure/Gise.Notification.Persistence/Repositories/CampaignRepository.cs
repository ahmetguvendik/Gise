using Gise.Notification.Application.Common;
using Gise.Notification.Application.Features.Queries.Campaign.Response;
using Gise.Notification.Application.Interfaces;
using Gise.Notification.Domain.Entities;
using Gise.Notification.Domain.Enums;
using Gise.Notification.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Gise.Notification.Persistence.Repositories;

public sealed class CampaignRepository : ICampaignRepository
{
    private readonly NotificationDbContext _context;

    public CampaignRepository(NotificationDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(Campaign campaign, CancellationToken cancellationToken)
        => await _context.Campaigns.AddAsync(campaign, cancellationToken);

    public async Task<PagedResult<CampaignSummary>> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        var deliveries = _context.CampaignDeliveries;

        var items = await _context.Campaigns.AsNoTracking()
            .OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CampaignSummary
            {
                Id = c.Id,
                Title = c.Title,
                Description = c.Description,
                CreatedAt = c.CreatedAt,
                Preparing = c.RecipientsPreparedAt == null,
                RecipientCount = deliveries.Count(d => d.CampaignId == c.Id),
                SentCount = deliveries.Count(d => d.CampaignId == c.Id && d.Status == CampaignDeliveryStatus.Sent),
                SkippedCount = deliveries.Count(d => d.CampaignId == c.Id && d.Status == CampaignDeliveryStatus.Skipped),
                FailedCount = deliveries.Count(d => d.CampaignId == c.Id && d.Status == CampaignDeliveryStatus.Failed)
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<CampaignSummary>
        {
            Items = items,
            TotalCount = await _context.Campaigns.CountAsync(cancellationToken),
            Page = page,
            PageSize = pageSize
        };
    }
}
