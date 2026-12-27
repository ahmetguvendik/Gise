using Gise.Contracts.Commands;
using Gise.Exceptions;
using Gise.Reservation.Application.Features.Commands.SeatHold.Request;
using MassTransit;
using MediatR;

namespace Gise.Reservation.CommandWorker.Messaging;

public sealed class ConfirmSeatsConsumer : IConsumer<ConfirmSeats>
{
    private readonly IMediator _mediator;

    public ConfirmSeatsConsumer(IMediator mediator)
    {
        _mediator = mediator;
    }

    public async Task Consume(ConsumeContext<ConfirmSeats> context)
    {
        try
        {
            await _mediator.Send(new ConfirmHoldCommand { OrderId = context.Message.OrderId }, context.CancellationToken);
            await context.Publish(new SeatsConfirmed { OrderId = context.Message.OrderId });
        }
        catch (AppException ex)
        {
            // İş kuralı hatası yeniden denenmez (iptal ve iade); diğer hatalar denenir.
            await context.Publish(new SeatConfirmationFailed
            {
                OrderId = context.Message.OrderId,
                Reason = ex.Message
            });
        }   
    }
}
