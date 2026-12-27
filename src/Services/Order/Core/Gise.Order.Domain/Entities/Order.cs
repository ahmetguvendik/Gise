using Gise.Order.Domain.Common;
using Gise.Order.Domain.Enums;

namespace Gise.Order.Domain.Entities;

public class Order : BaseEntity
{
    public string CustomerId { get; set; } = string.Empty;

    public string CustomerEmail { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public Guid EventId { get; set; }

    // Siparişlerim Catalog'a sormadan listelensin diye kopya.
    public string EventTitle { get; set; } = string.Empty;
    public DateTime EventStartsAt { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public decimal TotalAmount { get; set; }

    public DateTime ExpiresAt { get; set; }

    // Ödeme beklerken son denemenin red sebebi; kapanışta iptal sebebi.
    public string? FailureReason { get; set; }

    // Ön yüz "Öde"nin sonucunu bununla tanır.
    public Guid? LastPaymentId { get; set; }

    public ICollection<OrderItem> Items { get; set; } = [];
}
