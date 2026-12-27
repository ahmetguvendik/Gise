import type { AuthContextProps } from 'react-oidc-context'

// Keycloak'ın kendi ekranlarında yapılır (kc_action); sonuç kc_action_status olarak döner.
export type AccountAction = 'UPDATE_PASSWORD' | 'UPDATE_EMAIL' | 'CONFIGURE_TOTP' | 'delete_account' | `delete_credential:${string}`

export type AccountActionStatus = 'success' | 'cancelled' | 'error'

export interface AccountActionResult {
  action: string
  status: AccountActionStatus
}

const PENDING_KEY = 'gise.accountAction'
let lastResult: AccountActionResult | null = null

export function startAccountAction(auth: AuthContextProps, action: AccountAction) {
  // Keycloak dönüşte işlemin adını her zaman eklemiyor: yönlendirmeden önce saklanır.
  try {
    sessionStorage.setItem(PENDING_KEY, action)
  } catch {
    // Depolama kapalıysa sonuç mesajı genel olur.
  }
  return auth.signinRedirect({ redirect_uri: `${window.location.origin}/profil`, extraQueryParams: { kc_action: action } })
}

// React çizmeden ve giriş dönüşü adres çubuğu temizlenmeden önce çağrılmalı (main.tsx).
export function captureAccountActionResult() {
  const params = new URLSearchParams(window.location.search)
  const status = params.get('kc_action_status')
  if (status !== 'success' && status !== 'cancelled' && status !== 'error') return

  let pending: string | null = null
  try {
    pending = sessionStorage.getItem(PENDING_KEY)
    sessionStorage.removeItem(PENDING_KEY)
  } catch {
    // Depolama kapalı.
  }
  lastResult = { action: params.get('kc_action') ?? pending ?? '', status }
}

export const accountActionResult = () => lastResult

// Okuma ve silme ayrı: StrictMode iki kez çizince mesaj kaybolmasın.
export function clearAccountActionResult() {
  lastResult = null
}
