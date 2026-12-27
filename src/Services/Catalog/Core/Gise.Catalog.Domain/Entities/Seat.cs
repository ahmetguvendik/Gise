using Gise.Catalog.Domain.Common;

namespace Gise.Catalog.Domain.Entities;

// Satış durumu Reservation servisinde.
public class Seat : BaseEntity
{
    public Guid SectionId { get; set; }
    public string Row { get; set; } = string.Empty;
    public int Number { get; set; }
}
