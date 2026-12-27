namespace Gise.Contracts.Commands;

public sealed class SeatReservationFailed
{
    public Guid OrderId { get; set; }

    public string ErrorCode { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}
