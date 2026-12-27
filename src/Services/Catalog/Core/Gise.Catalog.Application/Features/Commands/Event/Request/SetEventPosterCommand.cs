using Gise.Catalog.Application.Features.Commands.Event.Response;
using MediatR;
using System.Text.Json.Serialization;

namespace Gise.Catalog.Application.Features.Commands.Event.Request;

public sealed class SetEventPosterCommand : IRequest<SetEventPosterResponse>
{
    public string? PosterKey { get; set; }

    [JsonIgnore]
    public Guid EventId { get; set; }

    [JsonIgnore]
    public string UserId { get; set; } = string.Empty;

    [JsonIgnore]
    public bool IsAdmin { get; set; }

    [JsonIgnore]
    public bool HasRecentTwoFactor { get; set; }
}
