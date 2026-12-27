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

    public string? PosterUrl { get; set; }
    public string? PosterSrcset { get; set; }
    public string OrganizerId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    public string? ReturnReason { get; set; }

    public DateTime? CancelledAt { get; set; }
    public string? CancellationReason { get; set; }
    public List<EventPriceResponse> Prices { get; set; } = [];

    [JsonIgnore]
    public bool CanBeCached => Status is nameof(EventStatus.Published) or nameof(EventStatus.Cancelled);
}

public sealed class EventPriceResponse
{
    public Guid SectionId { get; set; }
    public string SectionName { get; set; } = string.Empty;
    public decimal Price { get; set; }
}
