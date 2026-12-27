using Gise.Order.Application.Features.Commands.Order.Response;
using MediatR;
using System.Text.Json.Serialization;

namespace Gise.Order.Application.Features.Commands.Order.Request;

public sealed class CreateOrderCommand : IRequest<CreateOrderResponse>
{
    public Guid EventId { get; set; }
    public List<Guid> SeatIds { get; set; } = [];

    [JsonIgnore]
    public string CustomerId { get; set; } = string.Empty;

    [JsonIgnore]
    public string CustomerEmail { get; set; } = string.Empty;

    [JsonIgnore]
    public string CustomerName { get; set; } = string.Empty;
}
