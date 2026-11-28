using Gise.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Gise.Catalog.Api.Authentication;

// Catalog'un gRPC uçlarına kimin erişebileceği: her RPC yalnızca onu gerçekten çağıran servise açık (en az yetki).
// Çağıran, token'ındaki "azp" ile tanınır (bkz. Gise.Authentication.InternalClients).
public static class GrpcPolicies
{
    public const string EventSeats = "Grpc" + nameof(EventSeats);
    public const string EventSummary = "Grpc" + nameof(EventSummary);
    public const string PublishedEvents = "Grpc" + nameof(PublishedEvents);

    public static AuthorizationBuilder AddCatalogGrpcPolicies(this AuthorizationBuilder builder) => builder
        // Reservation, EventPublished ve EventUpdated gelince koltukları ve fiyatları alır.
        .AddInternalPolicy(EventSeats, InternalClients.Reservation)
        // Order, siparişi açarken etkinliğin özetini sorar.
        .AddInternalPolicy(EventSummary, InternalClients.Order)
        // Search, dizini düzenli olarak baştan kurar.
        .AddInternalPolicy(PublishedEvents, InternalClients.Search);
}
