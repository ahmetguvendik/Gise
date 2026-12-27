using Gise.Ticket.Domain.Common;
using Gise.Ticket.Domain.Enums;

namespace Gise.Ticket.Domain.Entities;

public class Ticket : BaseEntity
{
    public Guid OrderId { get; set; }
    public Guid EventId { get; set; }
    public Guid SeatId { get; set; }

    // Keycloak sub.
    public string CustomerId { get; set; } = string.Empty;

    // Catalog'a sormadan gösterilsin diye siparişten kopyalanır.
    public string EventTitle { get; set; } = string.Empty;
    public DateTime EventStartsAt { get; set; }
    public string VenueName { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string Row { get; set; } = string.Empty;
    public int Number { get; set; }
    public decimal Price { get; set; }

    // Kapıda okutulan tek şey: tahmin edilemez olmalı.
    public string Code { get; set; } = string.Empty;
    public TicketStatus Status { get; set; } = TicketStatus.Valid;

    public string PdfKey { get; set; } = string.Empty;
    public DateTime? CheckedInAt { get; set; }

    public string? CheckedInBy { get; set; }

    // Bir bilet yalnızca bir kez aktarılır.
    public DateTime? TransferredAt { get; set; }

    // xmin: aktarım kabulü, okutma ve güncelleme çakışırsa yalnızca biri geçer.
    public uint Version { get; set; }
}
