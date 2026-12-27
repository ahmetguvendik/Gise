import { useEffect, useRef } from 'react'
import { useAuth } from 'react-oidc-context'
import type { User } from 'oidc-client-ts'
import { ApiError } from '../api/http'

// Yöneticinin değiştiren işlemleri son 5 dakikada girilmiş 2FA kodu ister; API'ler yoksa 403 AUTH_TWO_FACTOR_REQUIRED döner
// (src/Shared/Gise.Authentication/TwoFactor.cs). Kod gerekiyorsa Keycloak küçük bir pencerede açılır; sayfa ve yazılanlar
// kaybolmaz.
//
// Tarayıcı açılır pencereye yalnızca tıklamadan kısa süre sonra izin verir: verify(), onay penceresinden ve dosya
// seçiminden ÖNCE çağrılır.

// Keycloak kodu 300 sn sonra yeniden sorar; sınıra denk gelmemek için biraz önce dolmuş sayılır.
const FRESH_SECONDS = 270
const REQUIRED = 'AUTH_TWO_FACTOR_REQUIRED'
/** Kişi kod penceresinde "Vazgeç" dedi: hata değildir, ErrorAlert göstermez. */
export const CANCELLED = 'AUTH_TWO_FACTOR_CANCELLED'
// Gişe teması bu pencerede yalnızca kodu, "Doğrula" ve "Vazgeç"i gösterir; vazgeçilince bu iletiyi yollar
// (deploy/keycloak/themes/gise/login/resources/js/two-factor-window.js).
const CANCEL_MESSAGE = 'gise-2fa-vazgecildi'

export function useTwoFactor() {
  const auth = useAuth()
  // Formlar işlemi eski bir çizimden çağırabilir; güncel kullanıcı ref'ten okunur.
  const userRef = useRef(auth.user)
  useEffect(() => {
    userRef.current = auth.user
  }, [auth.user])
  // Sunucunun kabul etmediği token: süresi dolmamış görünse de kod yeniden sorulur.
  const rejected = useRef<string | undefined>(undefined)

  const isFresh = (user: User) =>
    user.access_token !== rejected.current &&
    user.profile.acr === '2' &&
    Date.now() / 1000 - (user.profile.auth_time ?? 0) < FRESH_SECONDS

  const isVerified = () => !!userRef.current && isFresh(userRef.current)

  /** Gerekiyorsa kodu sorar; güncel token'ı döner. */
  async function verify(): Promise<string> {
    const user = userRef.current
    if (!user) throw new ApiError(401, 'Oturumunuz kapanmış; yeniden giriş yapın.')
    if (isFresh(user)) return user.access_token

    // popupAbortOnClose: verilmezse kütüphane kapatılan pencereyi fark etmez, işlem sonsuza dek bekler.
    // Kütüphane hatayı fırlatmaz (pencere engellendi ya da kapatıldı); boş döner.
    let cancelled = false
    const onMessage = (event: MessageEvent) => {
      if (event.origin === window.location.origin && event.data === CANCEL_MESSAGE) cancelled = true
    }
    window.addEventListener('message', onMessage)
    const next = (await auth
      .signinPopup({
        acr_values: '2',
        popupAbortOnClose: true,
        popupWindowFeatures: { width: 480, height: 680 },
      })
      .finally(() => window.removeEventListener('message', onMessage))) as User | null
    if (!next && cancelled) throw new ApiError(403, 'İşlemden vazgeçildi.', {}, undefined, CANCELLED)
    if (!next)
      throw new ApiError(
        403,
        'İki aşamalı doğrulama tamamlanmadı; işlem yapılmadı.',
        {},
        'Açılan pencerede doğrulayıcı uygulamadaki kodu girin. Pencere açılmadıysa tarayıcının açılır pencere engelini kaldırın.',
        REQUIRED,
      )
    if (next.profile.sub !== user.profile.sub) throw new ApiError(403, 'Başka bir hesapla doğrulandı; işlem yapılmadı.')
    if (next.profile.acr !== '2')
      throw new ApiError(403, 'İki aşamalı doğrulama yapılamadı; işlem yapılmadı.', {}, 'Keycloak kod sormadı: yöneticiler için 2FA kurulmamış olabilir (keycloak-2fa.sh).', REQUIRED)
    userRef.current = next
    return next.access_token
  }

  /** İşlemi güncel token'la çalıştırır. needed: işlem yönetici yetkisine dayanıyorsa kod önceden sorulur. */
  async function withTwoFactor<T>(action: (token: string) => Promise<T>, needed = true): Promise<T> {
    const token = needed ? await verify() : (userRef.current?.access_token ?? '')
    try {
      return await action(token)
    } catch (err) {
      if (!(err instanceof ApiError) || err.code !== REQUIRED) throw err
      rejected.current = token
      return action(await verify())
    }
  }

  return { verify, isVerified, withTwoFactor }
}
