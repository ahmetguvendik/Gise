using Gise.Notification.Domain.Common;

namespace Gise.Notification.Domain.Entities;

public class CampaignSubscriber : BaseEntity
{
    public string CustomerId { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string UnsubscribeToken { get; set; } = string.Empty;
    public bool IsSubscribed { get; set; }

    // İzin kanıtı: ne zaman verildi, ne zaman geri alındı.
    public DateTime? SubscribedAt { get; set; }
    public DateTime? UnsubscribedAt { get; set; }
}
