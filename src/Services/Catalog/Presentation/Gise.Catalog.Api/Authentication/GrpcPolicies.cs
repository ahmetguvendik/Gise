using Gise.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Gise.Catalog.Api.Authentication;

// Her RPC yalnızca onu çağıran servise açık (token'daki "azp").
public static class GrpcPolicies
{
    public const string EventSeats = "Grpc" + nameof(EventSeats);
    public const string EventSummary = "Grpc" + nameof(EventSummary);
    public const string PublishedEvents = "Grpc" + nameof(PublishedEvents);

    public static AuthorizationBuilder AddCatalogGrpcPolicies(this AuthorizationBuilder builder) => builder
        .AddInternalPolicy(EventSeats, InternalClients.Reservation)
        .AddInternalPolicy(EventSummary, InternalClients.Order)
        .AddInternalPolicy(PublishedEvents, InternalClients.Search);
}
