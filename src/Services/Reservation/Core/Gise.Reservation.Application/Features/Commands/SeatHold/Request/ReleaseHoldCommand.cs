using MediatR;

namespace Gise.Reservation.Application.Features.Commands.SeatHold.Request;

public sealed class ReleaseHoldCommand : IRequest
{
    public Guid OrderId { get; set; }

    public Guid EventId { get; set; }
    public string CustomerId { get; set; } = string.Empty;
}
