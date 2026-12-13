import { createContext, useContext, useEffect, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { ErrorResponse } from 'oidc-client-ts'
import { useAuth } from 'react-oidc-context'

const SessionReadyContext = createContext(false)

/**
 * Sayfa yenilenince bellekteki token gider. Açılışta bir kez, gizli bir çerçevede Keycloak'a
 * "açık oturum var mı?" diye sorulur (prompt=none); varsa kullanıcı parolasız içeri alınır, yoksa
 * misafir olarak devam eder. Bu kontrol bitene kadar oturuma bakan yerler bekler (useSessionReady).
 *
 * Giriş yapıldıktan sonra da aynı bileşen oturumu izler: access token (5 dk) bitmeden kendiliğinden
 * yenilenir; Keycloak yenilemeyi "oturum yok" diye reddederse (hesap devre dışı bırakıldı, oturum
 * sonlandırıldı, 30 dk boşta kalındı) kullanıcı misafire çevrilir.
 */
export function SilentSignin({ children }: { children: ReactNode }) {
  const auth = useAuth()
  const { events, removeUser } = auth
  const started = useRef(false)
  const [ready, setReady] = useState(false)

  // Yenileme reddedilince kütüphane yalnızca bir hata olayı yayar; kullanıcı bellekte kalır ve ekran, süresi dolmuş
  // token'la istek atıp 401 alana kadar girişli görünür. O yüzden oturum burada silinir. Ağ hatası, zaman aşımı gibi
  // geçici hatalara dokunulmaz: oturum aslında açıktır, kullanıcı atılmamalı.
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

/** Sessiz giriş denemesi bitti mi: bitmeden "giriş yapılmamış" kararı verilmez. */
export const useSessionReady = () => useContext(SessionReadyContext)
