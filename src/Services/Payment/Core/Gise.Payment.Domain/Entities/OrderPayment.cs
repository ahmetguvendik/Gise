using Gise.Payment.Domain.Common;

namespace Gise.Payment.Domain.Entities;

// Ödeme ve iade bu satırda çakışır: kapanan siparişte para çekilmez, çekilen iadesiz kalmaz.
public class OrderPayment : BaseEntity
{
    public Guid? PaidPaymentId { get; set; }

    public DateTime? ClosedAt { get; set; }
}
