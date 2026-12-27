using Gise.Catalog.Domain.Common;
using Gise.Catalog.Domain.Enums;

namespace Gise.Catalog.Domain.Entities;

public class Section : BaseEntity
{
    public Guid VenueId { get; set; }
    public string Name { get; set; } = string.Empty;

    // 0 en alt kat; Hall tipinde yok sayılır.
    public SectionZone Zone { get; set; } = SectionZone.Center;
    public int Level { get; set; }

    public ICollection<Seat> Seats { get; set; } = [];
}
