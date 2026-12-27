using System.Text.Json.Serialization;

namespace Gise.Contracts.Realtime;

// Kalıcı değil: kaybolursa tarayıcı haritayı yeniden yükleyince düzelir.
public sealed class SeatsChanged
{
    public const string Channel = "seatmap:seats-changed";

    public Guid EventId { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter<SeatState>))]
    public SeatState State { get; set; }

    public List<Guid> SeatIds { get; set; } = [];
}
