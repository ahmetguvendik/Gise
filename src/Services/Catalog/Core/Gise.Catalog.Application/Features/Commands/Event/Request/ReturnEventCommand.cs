using MediatR;
using System.Text.Json.Serialization;

namespace Gise.Catalog.Application.Features.Commands.Event.Request;

public sealed class ReturnEventCommand : IRequest
{
    public string Reason { get; set; } = string.Empty;

    [JsonIgnore]
    public Guid EventId { get; set; }
}
