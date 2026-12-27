namespace Gise.Reservation.Application.Features.Queries.EventStock.Response;

public sealed class GetEventAvailabilityResponse
{
    public Guid EventId { get; set; }
    public int SeatCount { get; set; }

    // Sepettekiler dahil: geri açılabilirler.
    public int AvailableCount { get; set; }
}
