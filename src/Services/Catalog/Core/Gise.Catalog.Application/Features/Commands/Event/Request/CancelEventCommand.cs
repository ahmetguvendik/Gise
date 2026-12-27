using Gise.Catalog.Application.Features.Commands.Event.Response;
using MediatR;
using System.Text.Json.Serialization;

namespace Gise.Catalog.Application.Features.Commands.Event.Request;

public sealed class CancelEventCommand : IRequest<CancelEventResponse>
{
    public string Reason { get; set; } = string.Empty;

    [JsonIgnore]
    public Guid EventId { get; set; }
}
