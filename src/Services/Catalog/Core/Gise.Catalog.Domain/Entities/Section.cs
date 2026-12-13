using Gise.Catalog.Domain.Common;
using Gise.Catalog.Domain.Enums;

namespace Gise.Catalog.Domain.Entities;

// Mekânın bir bölümü: "A Blok", "Balkon". Fiyat bölüm bazında belirlenir (bkz. PriceCategory).
public class Section : BaseEntity
{
    public Guid VenueId { get; set; }
    public string Name { get; set; } = string.Empty;

    // Bölümün yeri: sahneye göre yön ve kat (0 en alt: parter ya da saha). Yalnızca görünümü belirler; Hall tipinde yok sayılır.
    public SectionZone Zone { get; set; } = SectionZone.Center;
    public int Level { get; set; }

    public ICollection<Seat> Seats { get; set; } = [];
}
