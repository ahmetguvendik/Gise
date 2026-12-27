import { createContext, useContext, useEffect, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { ErrorResponse } from 'oidc-client-ts'
import { useAuth } from 'react-oidc-context'

const SessionReadyContext = createContext(false)

/** Token bellekte: açılışta gizli çerçeveyle sessiz giriş (prompt=none) denenir. */
export function SilentSignin({ children }: { children: ReactNode }) {
  const auth = useAuth()
  const { events, removeUser } = auth
  const started = useRef(false)
  const [ready, setReady] = useState(false)

  // Reddedilen yenileme kullanıcıyı silmiyor, burada silinir; geçici hatada kullanıcı atılmaz.
  useEffect(
    () =>
      events.addSilentRenewError((error) => {
        if (error instanceof ErrorResponse && (error.error === 'invalid_grant' || error.error === 'login_required')) {
          void removeUser()
        }
      }),
    [events, removeUser],
  )

  useEffect(() => {
    if (auth.isLoading || started.current) return
    started.current = true

    if (auth.isAuthenticated) {
      setReady(true)
      return
    }

    auth
      .signinSilent()
      // Açık oturum yok ya da Keycloak'a ulaşılamadı: misafir olarak devam.
      .catch(() => undefined)
      .finally(() => setReady(true))
  }, [auth])

  return <SessionReadyContext.Provider value={ready}>{children}</SessionReadyContext.Provider>
}

/** Deneme bitmeden "giriş yapılmamış" kararı verilmez. */
export const useSessionReady = () => useContext(SessionReadyContext)
