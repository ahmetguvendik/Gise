namespace Gise.Notification.Domain.Enums;

public enum CampaignDeliveryStatus
{
    Pending,
    Sent,

    // Sırası gelmeden abonelikten çıkmış.
    Skipped,
    Failed
}
