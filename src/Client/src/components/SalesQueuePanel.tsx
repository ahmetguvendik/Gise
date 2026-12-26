import { useEffect, useState } from 'react'
import { formatDate } from '../lib/format'
import type { SalesQueue } from '../lib/useSalesQueue'
import { ErrorAlert } from './ErrorAlert'

interface Props {
  /** Etkinliğin satış başlangıcı (Catalog). */
  salesStartsAt: string
  queue: SalesQueue
  authenticated: boolean
  onLogin: () => void
}

/** "2 gün 3 saat" ya da "02:13:45". */
function formatCountdown(ms: number): string {
  const total = Math.max(0, Math.ceil(ms / 1000))
  const days = Math.floor(total / 86400)
  if (days > 0) return `${days} gün ${Math.floor((total % 86400) / 3600)} saat`
  const pad = (n: number) => String(n).padStart(2, '0')
  return `${pad(Math.floor(total / 3600))}:${pad(Math.floor((total % 3600) / 60))}:${pad(total % 60)}`
}

const formatWait = (seconds: number) => (seconds < 60 ? '1 dakikadan az' : `yaklaşık ${Math.ceil(seconds / 60)} dakika`)

// Satış saati olan etkinlikte panelin üstünde yazan durum: açılışa kalan süre, sıradaki yer ya da sıranın geldiği.
export function SalesQueuePanel({ salesStartsAt, queue, authenticated, onLogin }: Props) {
  const { status, error, clockOffset, waited } = queue
  const startsAt = status?.salesStartsAt ?? salesStartsAt
  const [now, setNow] = useState(() => Date.now())
  const remaining = Date.parse(startsAt) - (now + clockOffset)
  const beforeStart = remaining > 0

  useEffect(() => {
    if (!beforeStart) return
    const timer = window.setInterval(() => setNow(Date.now()), 1000)
    return () => window.clearInterval(timer)
  }, [beforeStart])

  const countdown = (
    <>
      <p>Satış {formatDate(startsAt)} tarihinde açılacak.</p>
      <strong className="queue__countdown">{formatCountdown(remaining)}</strong>
    </>
  )

  if (!authenticated) {
    return (
      <div className="notice notice--warning queue">
        {beforeStart ? (
          <>
            {countdown}
            <p>Sıraya girmek için giriş yapın.</p>
            <button type="button" className="button" onClick={onLogin}>
              Giriş yap
            </button>
          </>
        ) : (
          <p>Bu etkinlikte biletler sırayla satılıyor; sıranız giriş yaptığınızda alınır.</p>
        )}
      </div>
    )
  }

  if (!status) {
    return error ? <ErrorAlert error={error} /> : <div className="notice notice--warning queue">Sıra durumunuz alınıyor…</div>
  }

  if (status.admitted) {
    return waited ? <div className="notice queue" role="status">Sıranız geldi: koltuk seçip satın alabilirsiniz.</div> : null
  }

  return (
    <div className="notice notice--warning queue" role="status">
      {beforeStart ? (
        <>
          {countdown}
          <p>
            Sıraya girdiniz. Satış açılınca o ana kadar bekleyenler kurayla dizilir; sayfayı kapatıp daha sonra
            dönebilirsiniz.
          </p>
        </>
      ) : Date.parse(status.serverTime) < Date.parse(startsAt) ? (
        // Geri sayım bitti, sunucunun satış açıldıktan sonraki ilk yanıtı henüz gelmedi.
        <p>Satış açıldı, sıranız belirleniyor…</p>
      ) : (
        <>
          <strong>{status.ahead > 0 ? `Önünüzde ${status.ahead.toLocaleString('tr-TR')} kişi var` : 'Sıradaki sizsiniz'}</strong>
          <p>Tahmini bekleme {formatWait(status.waitSeconds)}. Sayfa kendiliğinden güncellenir.</p>
        </>
      )}
    </div>
  )
}
