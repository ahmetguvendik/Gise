using Gise.Notification.Domain.Common;

namespace Gise.Notification.Domain.Entities;

public class Campaign : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;

    // Alıcı listesi çıkarılınca dolar; aynı olay yeniden gelirse liste ikinci kez kurulmaz.
    public DateTime? RecipientsPreparedAt { get; set; }
}
