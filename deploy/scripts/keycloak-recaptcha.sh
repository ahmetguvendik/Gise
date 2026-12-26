#!/usr/bin/env bash
# Kayıt formuna Google reCAPTCHA'yı ("Ben robot değilim" kutusu) açar ya da kapatır (bkz. tasarım 5.3). deploy/.env'deki
# RECAPTCHA_SITE_KEY ve RECAPTCHA_SECRET_KEY doluysa açılır, ikisi de boşsa kapatılır. Realm JSON'u yalnızca ilk kurulumda
# içe aktarıldığı için her kurulumda bu betik çalıştırılır. Gizli anahtar ekrana yazılmaz. Tekrar çalıştırılabilir.
# Anahtarlar: https://www.google.com/recaptcha/admin — tür "reCAPTCHA v2, kutucuk"; alan adlarına sitenin adresi
# (yerelde localhost) eklenir. Kubernetes karşılığı: ../k8s/keycloak-recaptcha.sh
#
# Kullanım (repo kökünden):  ./deploy/scripts/keycloak-recaptcha.sh
set -euo pipefail

cd "$(dirname "$0")/.."
read_env() { { grep -E "^$1=" .env 2>/dev/null || true; } | head -1 | cut -d= -f2- | sed -e 's/^"//' -e 's/"$//'; }
# Komut satırında verilen değer .env'dekinden önce gelir (denemek için).
SITE_KEY=${RECAPTCHA_SITE_KEY-$(read_env RECAPTCHA_SITE_KEY)}
SECRET_KEY=${RECAPTCHA_SECRET_KEY-$(read_env RECAPTCHA_SECRET_KEY)}
if [ -n "$SITE_KEY$SECRET_KEY" ]; then
  [[ "$SITE_KEY" =~ ^[A-Za-z0-9_-]+$ && "$SECRET_KEY" =~ ^[A-Za-z0-9_-]+$ ]] ||
    { echo "RECAPTCHA_SITE_KEY ve RECAPTCHA_SECRET_KEY ikisi birlikte ve Google'ın verdiği gibi yazılmalı." >&2; exit 1; }
fi

docker compose exec -T -e SITE_KEY="$SITE_KEY" -e SECRET_KEY="$SECRET_KEY" keycloak bash -s <<'EOF'
set -euo pipefail
kc=/opt/keycloak/bin/kcadm.sh
cfg=/tmp/kc-recaptcha.config
trap 'rm -f $cfg' EXIT
$kc config credentials --config $cfg --server http://localhost:8080/auth --realm master \
  --user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD" >/dev/null

# Keycloak'ın hazır kayıt akışında reCAPTCHA adımı vardır, kapalı gelir.
step=$($kc get authentication/flows/registration/executions --config $cfg -r gise \
  --fields id,providerId,priority,authenticationConfig --format csv --noquotes | grep ',registration-recaptcha-action,')
IFS=, read -r step_id _ priority config_id <<<"$step"

# priority gönderilmezse Keycloak adımı sıfırlayıp formun başına alır (parola alanları kaybolur).
require() {
  printf '{"id":"%s","requirement":"%s","priority":%s}' "$step_id" "$1" "$priority" |
    $kc update authentication/flows/registration/executions --config $cfg -r gise -n -f - >/dev/null
}
# Doğrulama kutusu Google'dan çerçeve içinde gelir; Keycloak'ın güvenlik başlığı buna izin vermeli.
allow_frames() {
  $kc update realms/gise --config $cfg \
    -s "browserSecurityHeaders.contentSecurityPolicy=frame-src 'self'$1; frame-ancestors 'self'; object-src 'none';"
}

if [ -n "$SITE_KEY" ]; then
  settings=$(printf '"alias":"gise-recaptcha","config":{"site.key":"%s","secret.key":"%s","action":"register"}' "$SITE_KEY" "$SECRET_KEY")
  if [ -n "$config_id" ]; then
    printf '{"id":"%s",%s}' "$config_id" "$settings" | $kc update "authentication/config/$config_id" --config $cfg -r gise -n -f - >/dev/null
  else
    printf '{%s}' "$settings" | $kc create "authentication/executions/$step_id/config" --config $cfg -r gise -f - >/dev/null 2>&1
  fi
  allow_frames ' https://www.google.com'
  require REQUIRED
  echo "CAPTCHA açık: kayıt formunda reCAPTCHA zorunlu."
else
  require DISABLED
  allow_frames ''
  [ -z "$config_id" ] || $kc delete "authentication/config/$config_id" --config $cfg -r gise
  echo "CAPTCHA kapalı: anahtar verilmediği için kayıt formu reCAPTCHA istemiyor."
fi
EOF
