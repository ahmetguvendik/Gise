using Gise.Exceptions;
using Gise.Reservation.Application.Features.Commands.SalesQueue.Request;
using Gise.Reservation.Application.Features.Queries.SalesQueue.Response;
using Gise.Reservation.Application.Interfaces;
using Gise.Reservation.Application.SalesQueue;
using MediatR;
using Microsoft.Extensions.Configuration;

namespace Gise.Reservation.Application.Features.Handlers.SalesQueue.CommandHandlers;

public sealed class JoinSalesQueueCommandHandler : IRequestHandler<JoinSalesQueueCommand, SalesQueueStatusResponse>
{
    private readonly IEventStockRepository _eventStockRepository;
    private readonly ISalesQueue _salesQueue;
    private readonly TimeProvider _timeProvider;
    private readonly int _admitPerMinute;

    public JoinSalesQueueCommandHandler(IEventStockRepository eventStockRepository, ISalesQueue salesQueue, TimeProvider timeProvider,
        IConfiguration configuration)
    {
        _eventStockRepository = eventStockRepository;
        _salesQueue = salesQueue;
        _timeProvider = timeProvider;
        _admitPerMinute = configuration.GetRequiredSection("ReservationRules").GetValue<int>("QueueAdmitPerMinute");
    }

    public async Task<SalesQueueStatusResponse> Handle(JoinSalesQueueCommand request, CancellationToken cancellationToken)
    {
        var stock = await _eventStockRepository.GetByIdAsync(request.EventId, cancellationToken)
            ?? throw NotFoundException.EventStock(request.EventId);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (stock.CancelledAt is not null || stock.StartsAt <= now)
            throw BusinessException.EventNotOnSale(stock.Id);

        long? rank = null;
        if (stock.SalesStartsAt is { } salesStartsAt)
            // Sıra etkinlik başlayana kadar anlamlı; sonrasında Redis kendiliğinden siler.
            rank = await _salesQueue.JoinAsync(stock.Id, request.CustomerId, salesStartsAt, now, stock.StartsAt.AddDays(1));

        return SalesQueueAdmission.Status(stock.SalesStartsAt, rank, _admitPerMinute, now);
    }
}
