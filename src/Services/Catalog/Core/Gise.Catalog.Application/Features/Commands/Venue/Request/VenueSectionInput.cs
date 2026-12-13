using Gise.Catalog.Domain.Entities;
using Gise.Catalog.Domain.Enums;
using System.Text.Json.Serialization;

namespace Gise.Catalog.Application.Features.Commands.Venue.Request;

// Mekân oluşturma ve düzen güncellemede aynı girdi: bölümler ve sıraları; koltuklar sıradan üretilir.
public sealed class VenueSectionInput
{
    public string Name { get; set; } = string.Empty;

    // Bölümün sahneye göre yönü ve katı (0 = zemin); yalnızca 3D görünümü belirler. Gönderilmezse sahnenin karşısı, zemin kat.
    [JsonConverter(typeof(JsonStringEnumConverter<SectionZone>))]
    public SectionZone Zone { get; set; } = SectionZone.Center;
    public int Level { get; set; }

    public List<VenueRowInput> Rows { get; set; } = [];
}

public sealed class VenueRowInput
{
    public string Row { get; set; } = string.Empty;
    public int SeatCount { get; set; }
}

public static class VenueSectionInputExtensions
{
    // Her sıradaki koltuklar 1'den başlayarak numaralanır.
    public static List<Section> ToSections(this IEnumerable<VenueSectionInput> sections)
        => sections
            .Select(section => new Section
            {
                Name = section.Name.Trim(),
                Zone = section.Zone,
                Level = section.Level,
                Seats = section.Rows
                    .SelectMany(row => Enumerable.Range(1, row.SeatCount)
                        .Select(number => new Seat { Row = row.Row.Trim(), Number = number }))
                    .ToList()
            })
            .ToList();
}
