# Keycloak konteynerinin içinde çalışır; doğrudan çağrılmaz (compose: ./keycloak-2fa.sh, k8s: ../k8s/keycloak-2fa.sh).
#
# Keycloak'ın hazır giriş ve parola sıfırlama akışlarını kopyalar, kopyaya şunları ekler ve realm'e bağlar:
#   - yönetici (admin rolü) paroladan sonra 2FA kodu girer; kurulu değilse ilk girişte kurar. Diğerleri eskisi gibi:
#     kendi açtıysa sorulur.
#   - 2. seviye (acr_values=2): yöneticinin değiştiren işlemlerinden önce ön yüz ister, kod yeniden sorulur ve 300 sn
#     geçerlidir. API'ler aynı süreye bakar (src/Shared/Gise.Authentication/TwoFactor.cs).
#   - parolasını sıfırlayan yönetici mevcut 2FA kodunu girer. Keycloak'ın varsayılanı doğrulayıcıyı yeniden kurdurur:
#     e-postayı ele geçiren 2FA'yı da ele geçirirdi.
# Akış ilk kez bağlanınca yöneticilerin açık oturumları kapatılır. Tekrar çalıştırılabilir.
#
# Telefonunu kaybeden yöneticinin doğrulayıcısını Keycloak yönetim konsolundan silin (Users → kişi → Credentials);
# sonraki girişinde yenisini kurar.
set -euo pipefail

kc=/opt/keycloak/bin/kcadm.sh
cfg=/tmp/kc-2fa.config
trap 'rm -f $cfg' EXIT
$kc config credentials --config $cfg --server http://localhost:8080/auth --realm master \
  --user "$KC_BOOTSTRAP_ADMIN_USERNAME" --password "$KC_BOOTSTRAP_ADMIN_PASSWORD" >/dev/null

LOGIN=gise-giris
RESET=gise-parola-sifirlama

q() { $kc "$@" -r gise --config $cfg; }

flow_id() { q get authentication/flows --fields id,alias --format csv --noquotes | grep -E ",$1\$" | cut -d, -f1 || true; }

# Akışın doğrudan altındaki adımın kimliği (ada göre).
step_id() { q get "authentication/flows/$1/executions" --fields id,level,displayName --format csv --noquotes | grep -E ",0,$2\$" | cut -d, -f1; }

# Gereklilik yazılırken sıra da gönderilir; gönderilmezse Keycloak sırayı 0 yapar.
set_step() { printf '{"id":"%s","requirement":"%s","priority":%s}' "$2" "$3" "$4" | q update "authentication/flows/$1/executions" -n -f - >/dev/null; }

# akış, sağlayıcı, gereklilik, sıra [, ayar adı, ayar JSON'u]
add_step() {
  local id
  id=$(q create "authentication/flows/$1/executions/execution" -s provider="$2" -i)
  set_step "$1" "$id" "$3" "$4"
  [ $# -le 4 ] || printf '{"alias":"%s","config":%s}' "$5" "$6" | q create "authentication/executions/$id/config" -f - >/dev/null
}

# üst akış, ad, gereklilik, sıra
add_flow() {
  q create "authentication/flows/$1/executions/flow" -s alias="$2" -s type=basic-flow -s provider=registration-page-form >/dev/null
  set_step "$1" "$(step_id "$1" "$2")" "$3" "$4"
}

admin_role='{"condUserRole":"admin","negate":"false"}'
not_admin='{"condUserRole":"admin","negate":"true"}'

# Yarım kalmış bir denemenin (bağlanmamış) akışını siler.
drop_flow() {
  local id
  id=$(flow_id "$1")
  [ -z "$id" ] || q delete "authentication/flows/$id"
}

IFS=, read -r browser_flow reset_flow <<<"$($kc get realms/gise --config $cfg --fields browserFlow,resetCredentialsFlow --format csv --noquotes)"

if [ "$reset_flow" != "$RESET" ]; then
  drop_flow $RESET
  q create "authentication/flows/reset%20credentials/copy" -s newName=$RESET >/dev/null
  q delete "authentication/executions/$(step_id $RESET "$RESET Reset - Conditional OTP")"

  add_flow $RESET $RESET-yonetici CONDITIONAL 1000
  add_step $RESET-yonetici conditional-user-role REQUIRED 10 $RESET-yonetici "$admin_role"
  add_step $RESET-yonetici auth-otp-form REQUIRED 20

  add_flow $RESET $RESET-2fa CONDITIONAL 1010
  add_step $RESET-2fa conditional-user-role REQUIRED 10 $RESET-yonetici-degil "$not_admin"
  add_step $RESET-2fa conditional-user-configured REQUIRED 20
  add_step $RESET-2fa reset-otp REQUIRED 30

  $kc update realms/gise --config $cfg -s resetCredentialsFlow=$RESET
  echo "Parola sıfırlama: yönetici mevcut 2FA kodunu girer."
fi

if [ "$browser_flow" != "$LOGIN" ]; then
  drop_flow $LOGIN
  q create authentication/flows/browser/copy -s newName=$LOGIN >/dev/null
  q delete "authentication/executions/$(step_id $LOGIN "$LOGIN forms")"

  add_flow $LOGIN $LOGIN-formlar ALTERNATIVE 1000

  # 1. seviye: parola, ardından yöneticiye zorunlu, diğerlerine kendi açtıysa 2FA.
  add_flow $LOGIN-formlar $LOGIN-seviye1 CONDITIONAL 10
  add_step $LOGIN-seviye1 conditional-level-of-authentication REQUIRED 10 $LOGIN-seviye1 '{"loa-condition-level":"1","loa-max-age":"36000"}'
  add_step $LOGIN-seviye1 auth-username-password-form REQUIRED 20

  add_flow $LOGIN-seviye1 $LOGIN-2fa CONDITIONAL 30
  add_step $LOGIN-2fa conditional-user-configured REQUIRED 10
  add_step $LOGIN-2fa conditional-credential REQUIRED 20
  add_step $LOGIN-2fa conditional-user-role REQUIRED 30 $LOGIN-yonetici-degil "$not_admin"
  add_step $LOGIN-2fa auth-otp-form ALTERNATIVE 40

  add_flow $LOGIN-seviye1 $LOGIN-yonetici CONDITIONAL 40
  add_step $LOGIN-yonetici conditional-user-role REQUIRED 10 $LOGIN-yonetici "$admin_role"
  add_step $LOGIN-yonetici auth-otp-form REQUIRED 20

  # 2. seviye: yalnızca ön yüz istediğinde (kritik işlem); kod 300 sn geçerli.
  add_flow $LOGIN-formlar $LOGIN-seviye2 CONDITIONAL 20
  add_step $LOGIN-seviye2 conditional-level-of-authentication REQUIRED 10 $LOGIN-seviye2 '{"loa-condition-level":"2","loa-max-age":"300"}'
  add_step $LOGIN-seviye2 auth-otp-form REQUIRED 20

  $kc update realms/gise --config $cfg -s browserFlow=$LOGIN

  # Eski akışla açılmış yönetici oturumları 2FA'sız; kapatılır.
  count=0
  for user in $(q get roles/admin/users --fields id --format csv --noquotes); do
    q create "users/$user/logout" >/dev/null
    count=$((count + 1))
  done
  echo "Giriş: yöneticilere 2FA zorunlu; $count yöneticinin açık oturumu kapatıldı."
fi

echo "Keycloak 2FA kurulumu tamam."
