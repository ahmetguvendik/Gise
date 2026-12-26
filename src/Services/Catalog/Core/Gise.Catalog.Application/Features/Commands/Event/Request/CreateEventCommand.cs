using Gise.Catalog.Application.Features.Commands.Event.Response;
using MediatR;
using System.Text.Json.Serialization;

namespace Gise.Catalog.Application.Features.Commands.Event.Request;

public sealed class CreateEventCommand : IRequest<CreateEventResponse>
{
    public string Title { get; set; } = string.Empty;
    public Guid VenueId { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset? SalesStartsAt { get; set; }

    // Body'den gelmez — controller JWT'deki sub'dan set eder.
    [JsonIgnore]
    public string OrganizerId { get; set; } = string.Empty;
}
