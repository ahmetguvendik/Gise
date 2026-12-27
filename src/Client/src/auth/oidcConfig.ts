import { InMemoryWebStorage, WebStorageStateStore } from 'oidc-client-ts'
import type { UserManagerSettings } from 'oidc-client-ts'
import type { AuthProviderProps } from 'react-oidc-context'

const authority = import.meta.env.VITE_KEYCLOAK_AUTHORITY ?? `${window.location.origin}/auth/realms/gise`

export const accountUrl = `${authority}/account`

export const userManagerSettings: UserManagerSettings = {
  authority,
  client_id: 'gise-web',
  redirect_uri: `${window.location.origin}/`,
  post_logout_redirect_uri: `${window.location.origin}/`,
  silent_redirect_uri: `${window.location.origin}/silent-renew.html`,
  popup_redirect_uri: `${window.location.origin}/silent-renew.html`,
  // Kütüphane "acr" ve "auth_time"ı varsayılanda profile koymaz.
  filterProtocolClaims: ['nbf', 'jti', 'nonce', 'amr', 'azp', 'at_hash'],
  // Keycloak'a ulaşılamazsa sayfa bundan uzun beklemesin.
  silentRequestTimeoutInSeconds: 5,
  scope: 'openid profile email',
  // Token yalnızca bellekte: sayfadaki bir script localStorage'dan okuyamaz.
  userStore: new WebStorageStateStore({ store: new InMemoryWebStorage() }),
}

export const oidcConfig: AuthProviderProps = {
  ...userManagerSettings,
  onSigninCallback: () => window.history.replaceState({}, document.title, window.location.pathname),
}
