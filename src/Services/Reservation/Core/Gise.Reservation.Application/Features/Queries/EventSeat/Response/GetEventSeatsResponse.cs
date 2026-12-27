namespace Gise.Reservation.Application.Features.Queries.EventSeat.Response;

public sealed class GetEventSeatsResponse
{
    public Guid EventId { get; set; }
    public DateTime StartsAt { get; set; }

    public bool IsOnSale { get; set; }

    // Sepetteki koltuk satılmamış sayılır: geri açılabilir.
    public bool SoldOut { get; set; }
    public List<SeatSectionResponse> Sections { get; set; } = [];
}

public sealed class SeatSectionResponse
{
    public Guid SectionId { get; set; }
    public string SectionName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int AvailableCount { get; set; }
    public List<SeatResponse> Seats { get; set; } = [];
}

public sealed class SeatResponse
{
    public Guid SeatId { get; set; }
    public string Row { get; set; } = string.Empty;
    public int Number { get; set; }

    // SeatMap değişiklikleri aynı adlarla gönderir.
    public string State { get; set; } = string.Empty;

    public bool IsAvailable { get; set; }
}
