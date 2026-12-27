import { UserManager } from 'oidc-client-ts'
import { userManagerSettings } from './auth/oidcConfig'

// Gizli çerçevede (sessiz giriş) ya da küçük pencerede (2FA kodu) açılır: Keycloak'tan dönen sonucu ana sayfaya iletir.
void new UserManager(userManagerSettings).signinCallback()
