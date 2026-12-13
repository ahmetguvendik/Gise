using Gise.Catalog.Domain.Common;
using Gise.Catalog.Domain.Enums;

namespace Gise.Catalog.Domain.Entities;

public class Venue : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;

    // Yalnızca görünümü belirler (bkz. VenueType). Bölüm düzeniyle birlikte değişir.
    public VenueType Type { get; set; } = VenueType.Hall;

    public ICollection<Section> Sections { get; set; } = [];
}
