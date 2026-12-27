namespace Gise.Authentication;

// gise-realm.json'daki istemci adlarıyla aynı: yeni çağıranda realm, gizli anahtar ve burası birlikte değişir.
public static class InternalClients
{
    public const string Order = "gise-svc-order";
    public const string Reservation = "gise-svc-reservation";
    public const string Search = "gise-svc-search";
}
