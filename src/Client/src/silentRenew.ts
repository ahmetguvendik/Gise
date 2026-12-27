import { UserManager } from 'oidc-client-ts'
import { userManagerSettings } from './auth/oidcConfig'

// Gizli çerçevede ya da 2FA penceresinde açılır: Keycloak'ın sonucunu ana sayfaya iletir.
void new UserManager(userManagerSettings).signinCallback()
