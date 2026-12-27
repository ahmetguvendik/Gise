using Gise.Payment.Domain.Enums;

namespace Gise.Payment.Application.Features.Commands.Payment.Response;

public sealed class ProcessPaymentResponse
{
    public PaymentStatus Status { get; set; }
    public string? FailureReason { get; set; }
}
