using Gise.Notification.Domain.Common;
using Gise.Notification.Domain.Enums;

namespace Gise.Notification.Domain.Entities;

public class CampaignDelivery : BaseEntity
{
    public Guid CampaignId { get; set; }
    public Guid SubscriberId { get; set; }
    public CampaignDeliveryStatus Status { get; set; }
    public DateTime? SentAt { get; set; }
    public int RetryCount { get; set; }
    public DateTime? NextAttemptAt { get; set; }
    public string? Error { get; set; }
}
