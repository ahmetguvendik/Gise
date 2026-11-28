using Gise.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Gise.Reservation.Api.Authentication;

// Reservation'ın gRPC ucuna kimin erişebileceği: yalnızca onu gerçekten çağıran servis (en az yetki). Çağıran, token'ındaki
// "azp" ile tanınır (bkz. Gise.Authentication.InternalClients). REST uçları herkese açık okuma olduğu için kullanıcı kimliği
// (AddKeycloakAuthentication) bu serviste kurulmaz; yalnızca servisler arası şema vardır.
public static class GrpcPolicies
{
    public const string Availability = "Grpc" + nameof(Availability);

    public static AuthorizationBuilder AddReservationGrpcPolicies(this AuthorizationBuilder builder) => builder
        // Search, ana sayfadaki "Tükendi" ve "Son N bilet" bilgisini bununla kurar.
        .AddInternalPolicy(Availability, InternalClients.Search);
}
