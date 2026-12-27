using Gise.Payment.Domain.Common;
using Gise.Payment.Domain.Enums;

namespace Gise.Payment.Domain.Entities;

// Id = ProcessPayment.PaymentId: komut iki kez gelse de para bir kez çekilir.
public class Payment : BaseEntity
{
    public Guid OrderId { get; set; }
    public decimal Amount { get; set; }
    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    public string CardLast4 { get; set; } = string.Empty;
    public string? FailureReason { get; set; }
    public DateTime? CompletedAt { get; set; }
    public DateTime? RefundedAt { get; set; }
}
