using MediatR;

namespace Gise.Order.Application.Features.Commands.Order.Request;

public sealed class CancelOrderCommand : IRequest
{
    public Guid OrderId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }
    public bool HasRecentTwoFactor { get; set; }
}
