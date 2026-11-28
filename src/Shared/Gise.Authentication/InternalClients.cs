namespace Gise.Authentication;

// gRPC'yi çağıran servislerin Keycloak servis hesapları (deploy/keycloak/gise-realm.json'daki istemci adlarıyla birebir aynı).
// Token'daki "azp" (yetkili taraf) bu adı taşır; sunucu hangi RPC'yi kimin çağırabileceğini buradan denetler. Yeni bir
// çağıran eklenince realm'e istemci (deploy/scripts/keycloak-internal-clients.sh), gizli anahtar ve burası birlikte değişir.
public static class InternalClients
{
    public const string Order = "gise-svc-order";
    public const string Reservation = "gise-svc-reservation";
    public const string Search = "gise-svc-search";
}
