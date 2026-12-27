using MediatR;

namespace Gise.Reservation.Application.Features.Commands.SeatHold.Request;

public sealed class ConfirmHoldCommand : IRequest
{
    public Guid OrderId { get; set; }
}
