using Gise.Catalog.Api.Authentication;
using Gise.Catalog.Application.Features.Queries.Event.Request;
using Gise.Contracts.Grpc.Catalog;
using Gise.Exceptions;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Gise.Catalog.Api.GrpcServices;

// Servisler arası senkron uç (sözleşme: Gise.Contracts/Protos/catalog.proto). Yalnızca 8081'den,
// Docker ağının içinden erişilir; gateway'e açık değil. Her RPC, çağıran servisin Keycloak servis token'ını ister
// (bkz. GrpcPolicies); token yoksa Unauthenticated, çağıran o RPC'ye yetkili değilse PermissionDenied döner.
public sealed class CatalogGrpcService : CatalogGrpc.CatalogGrpcBase
{
    private readonly IMediator _mediator;
    private readonly TimeProvider _timeProvider;

    public CatalogGrpcService(IMediator mediator, TimeProvider timeProvider)
    {
        _mediator = mediator;
        _timeProvider = timeProvider;
    }

    [Authorize(Policy = GrpcPolicies.EventSeats)]
    public override async Task<GetEventSeatsReply> GetEventSeats(GetEventSeatsRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.EventId, out var eventId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "event_id geçerli bir GUID değil."));

        try
        {
            var result = await _mediator.Send(new GetEventSeatsQuery { EventId = eventId }, context.CancellationToken);

            var reply = new GetEventSeatsReply { EventId = result.EventId.ToString() };
            reply.Seats.AddRange(result.Seats.Select(seat => new SeatItem
            {
                SeatId = seat.SeatId.ToString(),
                SectionId = seat.SectionId.ToString(),
                SectionName = seat.SectionName,
                Row = seat.Row,
                Number = seat.Number,
                PriceKurus = decimal.ToInt64(seat.Price * 100)
            }));

            return reply;
        }
        catch (AppException ex)
        {
            throw ToRpcException(ex);
        }
    }

    [Authorize(Policy = GrpcPolicies.EventSummary)]
    public override async Task<GetEventSummaryReply> GetEventSummary(GetEventSummaryRequest request, ServerCallContext context)
    {
        if (!Guid.TryParse(request.EventId, out var eventId))
            throw new RpcException(new Status(StatusCode.InvalidArgument, "event_id geçerli bir GUID değil."));

        try
        {
            var result = await _mediator.Send(new GetEventSummaryQuery { EventId = eventId }, context.CancellationToken);

            // "Başladı mı" önbelleğe girmez: özet önbellekten gelse de saate her çağrıda bakılır.
            if (result.StartsAt <= _timeProvider.GetUtcNow().UtcDateTime)
                throw BusinessException.EventStarted(result.EventId);

            return new GetEventSummaryReply
            {
                EventId = result.EventId.ToString(),
                Title = result.Title,
                StartsAt = Timestamp.FromDateTime(DateTime.SpecifyKind(result.StartsAt, DateTimeKind.Utc)),
                VenueName = result.VenueName,
                City = result.City
            };
        }
        catch (AppException ex)
        {
            throw ToRpcException(ex);
        }
    }

    [Authorize(Policy = GrpcPolicies.PublishedEvents)]
    public override async Task<ListPublishedEventsReply> ListPublishedEvents(ListPublishedEventsRequest request, ServerCallContext context)
    {
        // Çağıranın büyük sayfa istemesi Catalog'u yormasın.
        if (request.Page < 0 || request.PageSize is < 1 or > 500)
            throw new RpcException(new Status(StatusCode.InvalidArgument, "page 0 ya da büyük, page_size 1-500 olmalı."));

        var result = await _mediator.Send(new GetPublishedEventsPageQuery { Page = request.Page, PageSize = request.PageSize }, context.CancellationToken);

        var reply = new ListPublishedEventsReply { HasMore = result.HasMore };
        reply.Events.AddRange(result.Events.Select(e => new PublishedEventItem
        {
            EventId = e.EventId.ToString(),
            VenueId = e.VenueId.ToString(),
            Title = e.Title,
            StartsAt = Timestamp.FromDateTime(DateTime.SpecifyKind(e.StartsAt, DateTimeKind.Utc)),
            VenueName = e.VenueName,
            City = e.City,
            MinPriceKurus = decimal.ToInt64(e.MinPrice * 100),
            PosterKey = e.PosterKey ?? string.Empty
        }));

        return reply;
    }

    // Merkezi hatalar gRPC durum koduna çevrilir; error-code başlığı merkezi kodu taşır, çağıran servis ona göre davranır.
    private static RpcException ToRpcException(AppException ex)
    {
        var code = ex.StatusCode switch
        {
            StatusCodes.Status400BadRequest => StatusCode.InvalidArgument,
            StatusCodes.Status403Forbidden => StatusCode.PermissionDenied,
            StatusCodes.Status404NotFound => StatusCode.NotFound,
            _ => StatusCode.FailedPrecondition
        };
        return new RpcException(new Status(code, ex.Message), new Metadata { { "error-code", ex.ErrorCode } });
    }
}
