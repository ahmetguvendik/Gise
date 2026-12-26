using System.Text.Json.Serialization;
using Gise.Catalog.Application.Caching;
using Gise.Catalog.Domain.Enums;

namespace Gise.Catalog.Application.Features.Queries.Event.Response;

public sealed class GetEventByIdResponse : ICacheableResponse
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public Guid VenueId { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime StartsAt { get; set; }
    public DateTime? SalesStartsAt { get; set; }

    // Afiş yoksa boş; ön yüz o zaman renkli yer tutucuyu çizer.
    public string? PosterUrl { get; set; }
    public string? PosterSrcset { get; set; }
    public string OrganizerId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    // Admin taslağa geri gönderdiyse sebebi; yalnızca sahibi ve admin görür (taslak başkasına 404).
    public string? ReturnReason { get; set; }

    // İptal edildiyse dolu; sayfada "iptal edildi" uyarısı bununla gösterilir.
    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public List<EventPriceResponse> Prices { get; set; } = [];

    // Yayındaki ve iptal edilmiş etkinlik herkese aynı görünür; taslak ve onay bekleyen yalnızca sahibine ve admin'e,
    // o yüzden önbelleğe yazılmaz. API yanıtına ve önbellek kaydına girmez.
    [JsonIgnore]
    public bool CanBeCached => Status is nameof(EventStatus.Published) or nameof(EventStatus.Cancelled);
}

public sealed class EventPriceResponse
{
    public Guid SectionId { get; set; }
    public string SectionName { get; set; } = string.Empty;
    public decimal Price { get; set; }
}
