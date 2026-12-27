using Gise.Notification.Domain.Entities;

namespace Gise.Notification.Application.Interfaces;

public interface ICampaignSubscriberRepository
{
    Task<CampaignSubscriber?> GetByCustomerIdAsync(string customerId, CancellationToken cancellationToken);

    Task<CampaignSubscriber?> GetByTokenAsync(string token, CancellationToken cancellationToken);

    Task<int> CountSubscribedAsync(CancellationToken cancellationToken);

    Task AddAsync(CampaignSubscriber subscriber, CancellationToken cancellationToken);
}
