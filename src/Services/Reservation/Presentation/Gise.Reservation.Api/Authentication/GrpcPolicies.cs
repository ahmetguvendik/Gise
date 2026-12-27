using Gise.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Gise.Reservation.Api.Authentication;

// Yalnızca servisler arası şema: REST uçları herkese açık okuma.
public static class GrpcPolicies
{
    public const string Availability = "Grpc" + nameof(Availability);

    public static AuthorizationBuilder AddReservationGrpcPolicies(this AuthorizationBuilder builder) => builder
        .AddInternalPolicy(Availability, InternalClients.Search);
}
