using Gise.Reservation.Application.Features.Queries.EventSeat.Request;
using Gise.Reservation.Application.Features.Queries.EventSeat.Response;
using Gise.Reservation.Application.Interfaces;
using MediatR;
using Microsoft.Extensions.DependencyInjection;

namespace Gise.Reservation.Application.Features.Handlers.EventSeat.QueryHandlers;

public sealed class GetEventSeatsQueryHandler : IRequestHandler<GetEventSeatsQuery, GetEventSeatsResponse>
{
    private readonly ISeatMapCache _cache;
    private readonly IServiceScopeFactory _scopeFactory;

    public GetEventSeatsQueryHandler(ISeatMapCache cache, IServiceScopeFactory scopeFactory)
    {
        _cache = cache;
        _scopeFactory = scopeFactory;
    }

    public Task<GetEventSeatsResponse> Handle(GetEventSeatsQuery request, CancellationToken cancellationToken)
    {
        var eventId = request.EventId;
        return _cache.GetAsync(eventId, request.Fresh, async token =>
        {
            // Harita isteğin bitiminden sonra da kullanılır: kendi scope'unda kurulur.
            await using var scope = _scopeFactory.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<EventSeatMapBuilder>().BuildAsync(eventId, token);
        }, cancellationToken);
    }
}
