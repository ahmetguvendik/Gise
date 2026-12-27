using Gise.Order.Application.Features.Commands.Order.Response;
using MediatR;
using System.Text.Json.Serialization;

namespace Gise.Order.Application.Features.Commands.Order.Request;

// Kart hiçbir yere yazılmaz; Payment'a yalnızca son dört hanesi gider.
public sealed class PayOrderCommand : IRequest<PayOrderResponse>
{
    public string CardNumber { get; set; } = string.Empty;
    public int ExpiryMonth { get; set; }

    public int ExpiryYear { get; set; }
    public string Cvc { get; set; } = string.Empty;

    [JsonIgnore]
    public Guid OrderId { get; set; }

    [JsonIgnore]
    public string CustomerId { get; set; } = string.Empty;
}
