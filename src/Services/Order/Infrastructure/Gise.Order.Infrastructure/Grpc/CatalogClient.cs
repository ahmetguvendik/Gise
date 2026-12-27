using Gise.Contracts.Grpc.Catalog;
using Gise.Exceptions;
using Gise.Order.Application.Interfaces;
using Grpc.Core;
using Microsoft.Extensions.Configuration;

namespace Gise.Order.Infrastructure.Grpc;

public sealed class CatalogClient : ICatalogClient
{
    private readonly CatalogGrpc.CatalogGrpcClient _client;
    private readonly TimeSpan _timeout;

    public CatalogClient(CatalogGrpc.CatalogGrpcClient client, IConfiguration configuration)
    {
        _client = client;
        _timeout = TimeSpan.FromSeconds(configuration.GetRequiredSection("Catalog").GetValue<int>("GrpcTimeoutSeconds"));
    }

    public async Task<EventSummary> GetEventSummaryAsync(Guid eventId, CancellationToken cancellationToken)
    {
        try
        {
            var reply = await _client.GetEventSummaryAsync(
                new GetEventSummaryRequest { EventId = eventId.ToString() },
                deadline: DateTime.UtcNow.Add(_timeout),
                cancellationToken: cancellationToken);

            return new EventSummary(reply.Title, reply.StartsAt.ToDateTime(), reply.VenueName, reply.City);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
        {
            throw NotFoundException.Event(eventId);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.FailedPrecondition)
        {
            throw BusinessException.EventNotOnSale(eventId);
        }
        // Kimlik hatasını müşteri düzeltemez: hizmet kullanılamıyor sayılır.
        catch (RpcException ex) when (ex.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded
            or StatusCode.Unauthenticated or StatusCode.PermissionDenied)
        {
            throw ServiceUnavailableException.Catalog();
        }
    }
}
