using MediatR;

namespace Gise.Payment.Application.Features.Commands.Payment.Request;

// Sonradan gelen ödeme isteği para çekmez; komut tekrar gelirse zararsızdır.
public sealed class RefundPaymentCommand : IRequest
{
    public Guid OrderId { get; set; }
}
