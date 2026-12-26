using Gise.Exceptions;
using Gise.Reservation.Application.Features.Queries.SalesQueue.Request;
using Gise.Reservation.Application.Features.Queries.SalesQueue.Response;
using Gise.Reservation.Application.Interfaces;
using Gise.Reservation.Application.SalesQueue;
using MediatR;
using Microsoft.Extensions.Configuration;

namespace Gise.Reservation.Application.Features.Handlers.SalesQueue.QueryHandlers;

public sealed class GetSalesQueueStatusQueryHandler : IRequestHandler<GetSalesQueueStatusQuery, SalesQueueStatusResponse>
{
    private readonly IEventStockRepository _eventStockRepository;
    private readonly ISalesQueue _salesQueue;
    private readonly TimeProvider _timeProvider;
    private readonly int _admitPerMinute;

    public GetSalesQueueStatusQueryHandler(IEventStockRepository eventStockRepository, ISalesQueue salesQueue, TimeProvider timeProvider,
        IConfiguration configuration)
    {
        _eventStockRepository = eventStockRepository;
        _salesQueue = salesQueue;
        _timeProvider = timeProvider;
        _admitPerMinute = configuration.GetRequiredSection("ReservationRules").GetValue<int>("QueueAdmitPerMinute");
    }

    public async Task<SalesQueueStatusResponse> Handle(GetSalesQueueStatusQuery request, CancellationToken cancellationToken)
    {
        var stock = await _eventStockRepository.GetByIdAsync(request.EventId, cancellationToken)
            ?? throw NotFoundException.EventStock(request.EventId);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        if (stock.CancelledAt is not null || stock.StartsAt <= now)
            throw BusinessException.EventNotOnSale(stock.Id);

        var rank = stock.SalesStartsAt is null ? null : await _salesQueue.GetRankAsync(stock.Id, request.CustomerId);

        return SalesQueueAdmission.Status(stock.SalesStartsAt, rank, _admitPerMinute, now);
    }
}
