using MediatR;

namespace Gise.Order.Application.Features.Commands.Order.Request;

// Ödemesi süren siparişleri saga'nın kendi telafisi iade eder.
public sealed class RefundEventOrdersCommand : IRequest
{
    public Guid EventId { get; set; }
}
