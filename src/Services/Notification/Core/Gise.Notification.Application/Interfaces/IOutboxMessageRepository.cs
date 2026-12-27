namespace Gise.Notification.Application.Interfaces;

public interface IOutboxMessageRepository
{
    Task AddCampaignEventAsync<TEvent>(Guid campaignId, TEvent payload, CancellationToken cancellationToken) where TEvent : notnull;
}
