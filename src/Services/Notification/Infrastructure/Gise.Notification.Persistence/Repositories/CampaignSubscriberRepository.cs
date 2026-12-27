using Gise.Notification.Application.Interfaces;
using Gise.Notification.Domain.Entities;
using Gise.Notification.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;

namespace Gise.Notification.Persistence.Repositories;

public sealed class CampaignSubscriberRepository : ICampaignSubscriberRepository
{
    private readonly NotificationDbContext _context;

    public CampaignSubscriberRepository(NotificationDbContext context)
    {
        _context = context;
    }

    public Task<CampaignSubscriber?> GetByCustomerIdAsync(string customerId, CancellationToken cancellationToken)
        => _context.CampaignSubscribers.FirstOrDefaultAsync(s => s.CustomerId == customerId, cancellationToken);

    public Task<CampaignSubscriber?> GetByTokenAsync(string token, CancellationToken cancellationToken)
        => _context.CampaignSubscribers.FirstOrDefaultAsync(s => s.UnsubscribeToken == token, cancellationToken);

    public Task<int> CountSubscribedAsync(CancellationToken cancellationToken)
        => _context.CampaignSubscribers.CountAsync(s => s.IsSubscribed, cancellationToken);

    public async Task AddAsync(CampaignSubscriber subscriber, CancellationToken cancellationToken)
        => await _context.CampaignSubscribers.AddAsync(subscriber, cancellationToken);
}
