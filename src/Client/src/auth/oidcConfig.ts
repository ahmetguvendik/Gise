import { InMemoryWebStorage, WebStorageStateStore } from 'oidc-client-ts'
import type { UserManagerSettings } from 'oidc-client-ts'
import type { AuthProviderProps } from 'react-oidc-context'

// Keycloak gateway'in arkasında, uygulamayla aynı adreste (/auth). Keycloak'ın dışarıya verdiği adres sabit
// (KC_HOSTNAME); geliştirme sunucusu (npm run dev, :5180) onu .env.development'tan alır.
const authority = import.meta.env.VITE_KEYCLOAK_AUTHORITY ?? `${window.location.origin}/auth/realms/gise`

// Keycloak hesap API'si: profil sayfası ad, soyad ve iki aşamalı doğrulama bilgisini buradan okur (bkz. api/account).
export const accountUrl = `${authority}/account`

// Giriş ve kayıt Keycloak'ın kendi sayfalarında yapılır (authorization code + PKCE); uygulama parolayı görmez.
export const userManagerSettings: UserManagerSettings = {
  authority,
  client_id: 'gise-web',
  redirect_uri: `${window.location.origin}/`,
  post_logout_redirect_uri: `${window.location.origin}/`,
  // Sessiz girişin gizli çerçevede döndüğü küçük sayfa (silent-renew.html).
  silent_redirect_uri: `${window.location.origin}/silent-renew.html`,
  // Kritik yönetici işlemi öncesi 2FA kodu küçük bir pencerede sorulur (bkz. twoFactor.ts); dönüş aynı sayfaya.
  popup_redirect_uri: `${window.location.origin}/silent-renew.html`,
  // Kütüphane varsayılanda "acr" ve "auth_time"ı profile koymaz; 2FA'nın güncel olup olmadığı bunlardan anlaşılır.
  filterProtocolClaims: ['nbf', 'jti', 'nonce', 'amr', 'azp', 'at_hash'],
  // Keycloak'a ulaşılamazsa sayfa bundan uzun beklemesin; kullanıcı misafir olarak devam eder.
  silentRequestTimeoutInSeconds: 5,
  scope: 'openid profile email',
  // Token yalnızca bellekte: sayfadaki bir script localStorage'dan okuyamaz. Sayfa yenilenince bellek
  // sıfırlanır; açık Keycloak oturumu sessiz girişle geri alınır (bkz. SilentSignin).
  userStore: new WebStorageStateStore({ store: new InMemoryWebStorage() }),
}

export const oidcConfig: AuthProviderProps = {
  ...userManagerSettings,
  onSigninCallback: () => window.history.replaceState({}, document.title, window.location.pathname),
}
