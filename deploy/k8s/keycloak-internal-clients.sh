#!/usr/bin/env bash
# gRPC çağıran servislerin Keycloak servis hesaplarını (gise-svc-order, gise-svc-reservation, gise-svc-search) oluşturur ya da
# gizli anahtarlarını .secrets.env'dekiyle eşitler (bkz. tasarım 6 ve 14). Realm JSON'u yalnızca ilk kurulumda içe aktarıldığı
# için var olan kümede bu betik çalıştırılır; anahtarlar yoksa önce ./secrets.sh (deploy.sh onu çağırır) üretir. Anahtarlar
# ekrana yazılmaz. Tekrar çalıştırılabilir. Compose karşılığı: ../scripts/keycloak-internal-clients.sh
#
# Kullanım (deploy/k8s'ten):  ./keycloak-internal-clients.sh
set -euo pipefail
cd "$(dirname "$0")"
get() { grep -E "^$1=" .secrets.env | head -1 | cut -d= -f2-; }
SVC_ORDER_CLIENT_SECRET=$(get SVC_ORDER_CLIENT_SECRET)
SVC_RESERVATION_CLIENT_SECRET=$(get SVC_RESERVATION_CLIENT_SECRET)
SVC_SEARCH_CLIENT_SECRET=$(get SVC_SEARCH_CLIENT_SECRET)
for v in SVC_ORDER_CLIENT_SECRET SVC_RESERVATION_CLIENT_SECRET SVC_SEARCH_CLIENT_SECRET; do
  [ -n "${!v}" ] || { echo ".secrets.env içinde $v yok; önce ./secrets.sh (ya da deploy.sh) çalıştırın." >&2; exit 1; }
done
kubectl -n gise exec -i keycloak-0 -c keycloak -- env \
  SVC_ORDER_CLIENT_SECRET="$SVC_ORDER_CLIENT_SECRET" \
  SVC_RESERVATION_CLIENT_SECRET="$SVC_RESERVATION_CLIENT_SECRET" \
  SVC_SEARCH_CLIENT_SECRET="$SVC_SEARCH_CLIENT_SECRET" \
  bash -s <<'INNER'
set -euo pipefail
kc=/opt/keycloak/bin/kcadm.sh
$kc config credentials --server http://localhost:8080/auth --realm master \
  --user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD" >/dev/null

ensure_client() {
  local id=$1 name=$2 secret=$3 uuid
  uuid=$($kc get clients -r gise -q clientId="$id" --fields id --format csv --noquotes | head -1)
  if [ -z "$uuid" ]; then
    $kc create clients -r gise -s clientId="$id" -s "name=$name" -s enabled=true -s publicClient=false \
      -s clientAuthenticatorType=client-secret -s "secret=$secret" -s standardFlowEnabled=false \
      -s directAccessGrantsEnabled=false -s implicitFlowEnabled=false -s serviceAccountsEnabled=true \
      -s fullScopeAllowed=false >/dev/null 2>&1
    uuid=$($kc get clients -r gise -q clientId="$id" --fields id --format csv --noquotes | head -1)
    echo "oluşturuldu: $id"
  else
    $kc update "clients/$uuid" -r gise -s "secret=$secret" -s serviceAccountsEnabled=true -s fullScopeAllowed=false >/dev/null
    echo "güncellendi: $id"
  fi
  # Token'a "gise-internal" kitlesini ekleyen eşleyici: servis token'ı yalnızca gRPC'de, kullanıcı token'ı (gise-api) REST'te geçer.
  if ! $kc get "clients/$uuid/protocol-mappers/models" -r gise --fields name --format csv --noquotes | grep -qx gise-internal-audience; then
    $kc create "clients/$uuid/protocol-mappers/models" -r gise -s name=gise-internal-audience -s protocol=openid-connect \
      -s protocolMapper=oidc-audience-mapper -s consentRequired=false \
      -s 'config."included.custom.audience"=gise-internal' -s 'config."id.token.claim"=false' \
      -s 'config."access.token.claim"=true' >/dev/null 2>&1
  fi
}

ensure_client gise-svc-order "Gişe Order (servisler arası gRPC)" "$SVC_ORDER_CLIENT_SECRET"
ensure_client gise-svc-reservation "Gişe Reservation (servisler arası gRPC)" "$SVC_RESERVATION_CLIENT_SECRET"
ensure_client gise-svc-search "Gişe Search (servisler arası gRPC)" "$SVC_SEARCH_CLIENT_SECRET"
INNER
