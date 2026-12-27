#!/bin/sh
# Tekrar çalıştırmak dashboard değişikliklerini ezer; yeni API ucu buraya eklenmezse gateway 404 döner.
set -e

ADMIN="http://apisix:9180/apisix/admin"

put() {
  status=$(curl -s -o /tmp/response -w "%{http_code}" -X PUT "$ADMIN/$1" \
    -H "X-API-KEY: $APISIX_ADMIN_KEY" -H "Content-Type: application/json" -d "$2")
  case "$status" in
    200|201) echo "  $1" ;;
    *) echo "  $1 yazılamadı (HTTP $status): $(cat /tmp/response)"; exit 1 ;;
  esac
}

tries=0
until curl -sf -o /dev/null -H "X-API-KEY: $APISIX_ADMIN_KEY" "$ADMIN/routes"; do
  tries=$((tries + 1))
  if [ "$tries" -ge 30 ]; then
    echo "APISIX yönetim API'sine ulaşılamadı (anahtar yanlış ya da APISIX açılmadı)."
    exit 1
  fi
  sleep 2
done

upstream() {
  put "upstreams/$1" "{\"name\": \"$1\", \"type\": \"roundrobin\", \"nodes\": {\"$2\": 1}}"
}

# Aynı gruptaki route'lar tek sayacı paylaşır: ayarları birebir aynı olmalı (APISIX şartı).
limits() {
  group="$1"; count="$2"; title="$3"
  group_field=""
  if [ -n "$group" ]; then
    group_field="\"group\": \"$group\", "
  fi
  cat <<JSON
{
    "limit-count": {${group_field}"count": $count, "time_window": 60, "key_type": "var", "key": "remote_addr", "policy": "local", "rejected_code": 429},
    "response-rewrite": {
      "vars": [["status", "==", 429]],
      "headers": {"set": {"Content-Type": "application/problem+json; charset=utf-8", "Retry-After": "60"}},
      "body": "{\"type\":\"https://tools.ietf.org/html/rfc6585#section-4\",\"title\":\"$title\",\"status\":429,\"detail\":\"Lütfen bir dakika sonra tekrar deneyin.\",\"errorCode\":\"RATE_LIMIT_EXCEEDED\"}"
    }
  }
JSON
}

group_limits() {
  case "$1" in
    search) limits search 600 "Çok fazla istek gönderdiniz." ;;
    # Sıra bekleyenler sık yoklar: koltuk haritasının sayacını tüketmesin.
    queue) limits queue 600 "Çok fazla istek gönderdiniz." ;;
    *) limits "$1" 300 "Çok fazla istek gönderdiniz." ;;
  esac
}

endpoint() {
  id="$1"; method="$2"; uri="$3"; upstream="$4"; group="$5"; desc="$6"
  put "routes/$id" "{
  \"name\": \"$method $uri\",
  \"desc\": \"$desc\",
  \"methods\": [\"$method\"],
  \"uri\": \"$uri\",
  \"upstream_id\": \"$upstream\",
  \"priority\": 10,
  \"plugins\": $(group_limits "$group")
}"
}

# Kötüye kullanıma açık uç: daha dar, kendi sayacı; kaynağın toplamından düşmez.
strict_endpoint() {
  id="$1"; method="$2"; uri="$3"; upstream="$4"; count="$5"; title="$6"; desc="$7"
  put "routes/$id" "{
  \"name\": \"$method $uri\",
  \"desc\": \"$desc (dakikada $count)\",
  \"methods\": [\"$method\"],
  \"uri\": \"$uri\",
  \"upstream_id\": \"$upstream\",
  \"priority\": 20,
  \"plugins\": $(limits "" "$count" "$title")
}"
}

echo "Upstream'ler:"
upstream catalog catalog-api:8080
upstream reservation reservation-api:8080
upstream order order-api:8080
upstream ticket ticket-api:8080
upstream search search-api:8080
upstream seatmap seatmap-api:8080
upstream identity identity-api:8080
upstream audit audit-api:8080
upstream notification notification-api:8080
upstream healthcheck healthcheck-api:8080
upstream client client:80
upstream keycloak keycloak:8080

echo "Genel kurallar"
# Yalnızca JSON; seviye 1 yeter (557 KB → ~100 KB), seviye 5 az kazandırıp CPU'yu ikiye katlar.
put global_rules/gzip '{"plugins": {"gzip": {"types": ["application/json", "application/problem+json"], "min_length": 1024, "comp_level": 1, "vary": true}}}'

echo "Catalog: etkinlikler"
endpoint events-mine     GET    /api/events/mine           catalog events "Organizatörün etkinlikleri, taslaklar dahil"
endpoint events-pending  GET    /api/events/pending        catalog events "Onay bekleyenler (admin)"
endpoint events-get      GET    /api/events/:id            catalog events "Etkinlik detayı"
endpoint events-create   POST   /api/events                catalog events "Taslak oluşturma"
endpoint events-update   PUT    /api/events/:id            catalog events "Ad, tarih ve mekân"
endpoint events-delete   DELETE /api/events/:id            catalog events "Taslağı silme"
endpoint events-prices   PUT    /api/events/:id/prices     catalog events "Bölüm fiyatları"
endpoint events-poster   PUT    /api/events/:id/poster     catalog events "Afiş"
endpoint events-submit   POST   /api/events/:id/submit     catalog events "Onaya gönderme"
endpoint events-withdraw POST   /api/events/:id/withdraw   catalog events "Onaydan geri çekme"
endpoint events-return   POST   /api/events/:id/return     catalog events "Taslağa geri gönderme (admin)"
endpoint events-publish  POST   /api/events/:id/publish    catalog events "Yayınlama (admin)"
endpoint events-cancel   POST   /api/events/:id/cancel     catalog events "İptal (admin)"

echo "Catalog: mekânlar"
endpoint venues-list   GET    /api/venues            catalog venues "Mekânlar"
endpoint venues-get    GET    /api/venues/:id        catalog venues "Mekân ve bölümleri"
endpoint venues-create POST   /api/venues            catalog venues "Mekân oluşturma (admin)"
endpoint venues-update PUT    /api/venues/:id        catalog venues "Ad ve şehir (admin)"
endpoint venues-layout PUT    /api/venues/:id/layout catalog venues "Bölüm düzeni (admin)"
endpoint venues-delete DELETE /api/venues/:id        catalog venues "Mekân silme (admin)"

echo "Catalog: afişler"
# Her izin depoya dosya yükletir: depo şişirmeye karşı dar.
strict_endpoint media-upload-url POST /api/media/upload-url catalog 20 "Çok fazla dosya yükleme isteği gönderdiniz." "Yükleme için imzalı adres"
endpoint media-commit POST /api/media/commit catalog media "Yüklenen afişi doğrulama ve boyutlandırma"
endpoint media-policy GET  /api/media/policy catalog media "Yükleme kuralları (tür, boyut)"

echo "Reservation"
endpoint reservation-seats GET /api/reservation/events/:eventId/seats reservation reservation "Koltuk durumu"
endpoint reservation-queue-status GET  /api/reservation/events/:eventId/queue reservation queue "Bekleme sırası durumu"
endpoint reservation-queue-join   POST /api/reservation/events/:eventId/queue reservation queue "Bekleme sırasına girme"

echo "Order"
# Her sipariş koltuk tutar: koltukları satışa kapatmaya karşı dar.
strict_endpoint orders-create POST /api/orders order 10 "Çok fazla sipariş denemesi yaptınız." "Sipariş açma, koltukları tutar"
endpoint orders-mine   GET  /api/orders/mine       order orders "Müşterinin siparişleri"
endpoint orders-get    GET  /api/orders/:id        order orders "Sipariş durumu"
endpoint orders-pay    POST /api/orders/:id/pay    order orders "Ödeme"
endpoint orders-cancel POST /api/orders/:id/cancel order orders "Siparişten vazgeçme"

echo "Ticket"
endpoint tickets-mine     GET  /api/tickets/mine         ticket tickets "Müşterinin biletleri"
endpoint tickets-download GET  /api/tickets/:id/download ticket tickets "Bilet PDF'i (imzalı adres)"
endpoint tickets-gate-events GET /api/tickets/gate/events ticket tickets "Girişi açık etkinlikler (görevli)"
endpoint tickets-check-in POST /api/tickets/check-in     ticket tickets "Kapıda okutma (görevli)"
# Her teklif e-posta gönderir: e-posta yağdırmaya karşı dar.
strict_endpoint tickets-transfer POST /api/tickets/:id/transfer ticket 10 "Çok fazla aktarım isteği gönderdiniz." "Bileti e-postayla aktarma"
endpoint tickets-transfer-cancel  POST /api/tickets/:id/transfer/cancel         ticket tickets "Aktarımı geri alma (gönderen)"
endpoint tickets-incoming         GET  /api/tickets/transfers/incoming          ticket tickets "Bana gönderilen biletler"
endpoint tickets-transfer-accept  POST /api/tickets/transfers/:id/accept        ticket tickets "Aktarımı kabul etme (alıcı)"
endpoint tickets-transfer-decline POST /api/tickets/transfers/:id/decline       ticket tickets "Aktarımı reddetme (alıcı)"

echo "Search"
endpoint search-events  GET /api/search/events  search search "Ana sayfa listesi ve arama"
endpoint search-suggest GET /api/search/suggest search search "Yazarken öneri"

echo "Identity: hesap"
endpoint account-activity GET /api/account/activity identity account "Son girişler ve hesap güvenliği hareketleri"
endpoint users-search      GET    /api/users                  identity users "Kullanıcı arama (admin)"
endpoint users-role-grant  PUT    /api/users/:id/roles/:role  identity users "Rol verme (admin)"
endpoint users-role-revoke DELETE /api/users/:id/roles/:role  identity users "Rol alma (admin)"
endpoint users-disable     POST   /api/users/:id/disable       identity users "Hesabı devre dışı bırakma (admin)"
endpoint users-enable      POST   /api/users/:id/enable        identity users "Hesabı yeniden etkinleştirme (admin)"

echo "Notification: kampanyalar"
endpoint campaigns-list GET /api/campaigns notification campaigns "Kampanyalar (admin)"
# Her kampanya izin veren herkese e-posta gönderir.
strict_endpoint campaigns-create POST /api/campaigns notification 5 "Çok fazla kampanya gönderme isteği gönderdiniz." "Kampanya e-postası gönderme (admin)"
endpoint campaigns-subscription-get GET  /api/campaigns/subscription notification campaigns "Kampanya e-postası izni"
endpoint campaigns-subscription-put PUT  /api/campaigns/subscription notification campaigns "Kampanya e-postası iznini değiştirme"
endpoint campaigns-unsubscribe      POST /api/campaigns/unsubscribe  notification campaigns "E-postadaki bağlantıyla abonelikten çıkma (girişsiz)"

echo "Audit"
endpoint audit-records GET /api/audit/records audit audit "Denetim kayıtları (admin)"

echo "Sistem durumu"
endpoint system-health GET /api/system/health healthcheck system "Sistem durumu (admin)"

echo "SeatMap"
# Yalnızca WebSocket (istemci negotiate adımını atlar).
put routes/seatmap-hub "{
  \"name\": \"GET /hubs/seatmap\",
  \"desc\": \"Koltuk haritası, anlık (SignalR WebSocket)\",
  \"methods\": [\"GET\"],
  \"uri\": \"/hubs/seatmap\",
  \"upstream_id\": \"seatmap\",
  \"enable_websocket\": true,
  \"priority\": 10,
  \"plugins\": $(limits seatmap 120 "Çok fazla bağlantı denemesi.")
}"

echo "Keycloak (/auth)"
# Konsol ve master realm kapalı; login-actions IP başına dar (Keycloak'ın kaba kuvvet koruması hesap başına).
put routes/auth-login-actions "{
  \"name\": \"POST /auth/realms/gise/login-actions/*\",
  \"desc\": \"Giriş, kayıt ve parola sıfırlama formları (dakikada 30)\",
  \"methods\": [\"POST\"],
  \"uri\": \"/auth/realms/gise/login-actions/*\",
  \"upstream_id\": \"keycloak\",
  \"priority\": 20,
  \"plugins\": $(limits "" 30 "Çok fazla giriş denemesi yaptınız.")
}"
put routes/auth-realm "{
  \"name\": \"/auth/realms/gise/*\",
  \"desc\": \"gise realm'i: giriş sayfaları, token, hesap API'si\",
  \"uri\": \"/auth/realms/gise/*\",
  \"upstream_id\": \"keycloak\",
  \"priority\": 10,
  \"plugins\": $(limits auth 300 "Çok fazla istek gönderdiniz.")
}"
put routes/auth-resources "{
  \"name\": \"GET /auth/resources/*\",
  \"desc\": \"Keycloak'ın giriş ve hesap sayfalarının tema dosyaları\",
  \"methods\": [\"GET\"],
  \"uri\": \"/auth/resources/*\",
  \"upstream_id\": \"keycloak\",
  \"priority\": 10,
  \"plugins\": $(limits auth-resources 600 "Çok fazla istek gönderdiniz.")
}"
put routes/auth-not-found '{
  "name": "Tanımsız /auth yolu",
  "desc": "Yayınlanmayan Keycloak yolları (yönetim konsolu, master realm): 404",
  "uri": "/auth/*",
  "priority": 1,
  "plugins": {
    "fault-injection": {"abort": {"http_status": 404, "body": "{\"type\":\"https://tools.ietf.org/html/rfc9110#section-15.5.5\",\"title\":\"İstenen adres bulunamadı.\",\"status\":404,\"errorCode\":\"ROUTE_NOT_FOUND\"}"}},
    "response-rewrite": {"vars": [["status", "==", 404]], "headers": {"set": {"Content-Type": "application/problem+json; charset=utf-8"}}}
  }
}'

echo "Diğer"
# Yanıt, route'ların etcd'den yüklendiğini de kanıtlar.
put routes/gateway-health '{
  "name": "GET /gateway-health",
  "desc": "Gateway sağlığı (yukarı akışsız)",
  "methods": ["GET"],
  "uri": "/gateway-health",
  "priority": 20,
  "plugins": {"fault-injection": {"abort": {"http_status": 200, "body": "ok"}}}
}'
# Tanımlı olmayan API yolu ya da yöntemi istemciye (index.html) düşmesin: 404 ProblemDetails.
put routes/api-not-found '{
  "name": "Tanımsız API yolu",
  "desc": "Yukarıdaki uçlara uymayan /api istekleri: 404",
  "uri": "/api/*",
  "priority": 1,
  "plugins": {
    "fault-injection": {"abort": {"http_status": 404, "body": "{\"type\":\"https://tools.ietf.org/html/rfc9110#section-15.5.5\",\"title\":\"İstenen adres bulunamadı.\",\"status\":404,\"errorCode\":\"ROUTE_NOT_FOUND\"}"}},
    "response-rewrite": {"vars": [["status", "==", 404]], "headers": {"set": {"Content-Type": "application/problem+json; charset=utf-8"}}}
  }
}'
put routes/client '{"name": "client", "desc": "React istemcisi: API ve /auth yollarına uymayan her istek", "uri": "/*", "upstream_id": "client"}'

echo "APISIX hazır."
