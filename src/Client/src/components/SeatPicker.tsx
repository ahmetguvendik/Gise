import { lazy, Suspense, useEffect, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import { useNavigate } from 'react-router-dom'
import { useAuth } from 'react-oidc-context'
import { ApiError, toApiError } from '../api/http'
import { ordersApi } from '../api/orders'
import { reservationApi } from '../api/reservation'
import { useLiveSeats } from '../lib/useLiveSeats'
import { useSalesQueue } from '../lib/useSalesQueue'
import type { SeatMap, SeatsChanged, VenueDetail } from '../types'
import { ErrorAlert } from './ErrorAlert'
import { SalesQueuePanel } from './SalesQueuePanel'

// 3D salon (three.js) ayrı bir parça olarak iner; ana paket küçük kalır. Etkinlik sayfası açılırken indirme zaten başlamıştır.
const SeatMap3D = lazy(() => import('./SeatMap3D').then((module) => ({ default: module.SeatMap3D })))

// Order'ın kuralıyla aynı (CreateOrderCommandValidator); asıl kontrol backend'de.
const MAX_SEATS = 5

interface Props {
  eventId: string
  venue: VenueDetail
  /** Panelin üstünde yazan etkinlik bilgisi (ad, tarih, mekân, fiyat). */
  info: ReactNode
  /** Doluysa biletler bu saatte açılır ve alıcılar bekleme sırasıyla içeri alınır. */
  salesStartsAt: string | null
}

// Anlık değişikliği haritaya uygular; bölümlerin boş koltuk sayısı ve "tükendi" bilgisi yeniden hesaplanır.
function applyChange(map: SeatMap, change: SeatsChanged): SeatMap {
  const changed = new Set(change.seatIds)
  const sections = map.sections.map((section) => {
    if (!section.seats.some((seat) => changed.has(seat.seatId))) return section
    const seats = section.seats.map((seat) =>
      changed.has(seat.seatId) ? { ...seat, state: change.state, isAvailable: change.state === 'Available' } : seat,
    )
    return { ...section, seats, availableCount: seats.filter((seat) => seat.isAvailable).length }
  })
  return { ...map, sections, soldOut: sections.every((section) => section.seats.every((seat) => seat.state === 'Sold')) }
}

// Harita ya da 3D parça gelene kadar (ya da hiç gelemezse) aynı yerleşim: solda mesaj, sağda etkinlik bilgisi.
function StagePlaceholder({ info, children }: { info: ReactNode; children: ReactNode }) {
  return (
    <section className="stage" aria-label="Koltuk seçimi">
      <div className="stage__main stage__main--empty">{children}</div>
      <aside className="stage__panel">
        <div className="stage__scroll">{info}</div>
      </aside>
    </section>
  )
}

export function SeatPicker({ eventId, venue, info, salesStartsAt }: Props) {
  const auth = useAuth()
  const navigate = useNavigate()
  const [map, setMap] = useState<SeatMap | null>(null)
  const [loadError, setLoadError] = useState<ApiError | null>(null)
  const [selected, setSelected] = useState<string[]>([])
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  // Anlık güncelleme geri çağrısı en güncel seçimi ve sipariş durumunu görsün.
  const selectedRef = useRef(selected)
  const busyRef = useRef(busy)
  useEffect(() => {
    selectedRef.current = selected
    busyRef.current = busy
  })
  // Abonelikten sonraki yenileme geldiyse ilk yüklemenin (sunucuda önbellekten gelmiş olabilir) geç kalan yanıtı onu ezmesin.
  const resyncedRef = useRef(false)

  // Başkası seçtiğimiz bir koltuğu aldıysa seçimden çıkar. Sipariş açılırken kendi koltuklarımız da "sepette"ye döner;
  // o sırada dokunulmaz, sayfa sipariş ekranına geçer.
  const live = useLiveSeats(
    eventId,
    (change) => {
      setMap((current) => (current ? applyChange(current, change) : current))
      if (change.state === 'Available' || busyRef.current) return
      const lost = change.seatIds.filter((id) => selectedRef.current.includes(id))
      if (lost.length === 0) return
      setSelected((current) => current.filter((id) => !lost.includes(id)))
      setNotice('Seçtiğiniz koltuklardan biri az önce başkası tarafından alındı; seçiminizden çıkarıldı.')
    },
    () => {
      // Abonelik başladı: bundan önceki değişiklikler kanaldan gelmeyecek, harita onları içermeli (önbelleği atlatır).
      reservationApi.seats(eventId, { fresh: true }).then(
        (data) => {
          resyncedRef.current = true
          setMap(data)
        },
        () => undefined,
      )
    },
  )

  const queue = useSalesQueue(eventId, auth.user?.access_token, !!salesStartsAt && !!map?.isOnSale)

  useEffect(() => {
    let ignore = false
    resyncedRef.current = false
    reservationApi.seats(eventId).then(
      (data) => {
        if (!ignore && !resyncedRef.current) setMap(data)
      },
      (err) => {
        if (!ignore) setLoadError(toApiError(err))
      },
    )
    return () => {
      ignore = true
    }
  }, [eventId])

  // Girişten sonra bu sayfaya döner; seçim kaybolur, yeniden seçilir.
  const login = () => void auth.signinRedirect({ redirect_uri: window.location.origin + window.location.pathname })
  const panelInfo = salesStartsAt && map?.isOnSale ? (
    <>
      {info}
      <SalesQueuePanel salesStartsAt={salesStartsAt} queue={queue} authenticated={auth.isAuthenticated} onLogin={login} />
    </>
  ) : (
    info
  )
  // Sırası gelmemiş kişi satın alamaz (asıl kontrol backend'de). Durum alınamadıysa düğme açık kalır, kararı sunucu verir.
  const waitLabel =
    !salesStartsAt || !auth.isAuthenticated
      ? null
      : queue.status
        ? queue.status.admitted
          ? null
          : Date.parse(queue.status.salesStartsAt ?? salesStartsAt) > Date.parse(queue.status.serverTime)
            ? 'Satış henüz açılmadı'
            : 'Sıranızı bekleyin'
        : queue.error
          ? null
          : 'Sıra kontrol ediliyor…'

  if (loadError?.status === 404) {
    // Etkinlik yeni yayınlandıysa Reservation koltukları birkaç saniye içinde hazırlar.
    return <StagePlaceholder info={info}>Koltuklar hazırlanıyor; birazdan sayfayı yenileyin.</StagePlaceholder>
  }
  if (loadError) {
    return (
      <StagePlaceholder info={info}>
        <ErrorAlert error={loadError} />
      </StagePlaceholder>
    )
  }
  if (!map) return <StagePlaceholder info={info}>Koltuk haritası yükleniyor…</StagePlaceholder>

  const toggle = (seatId: string) => {
    setError(null)
    setNotice(null)
    setSelected((current) =>
      current.includes(seatId)
        ? current.filter((id) => id !== seatId)
        : current.length >= MAX_SEATS
          ? current
          : [...current, seatId],
    )
  }

  const buy = async () => {
    if (!auth.isAuthenticated) {
      login()
      return
    }
    setBusy(true)
    setError(null)
    try {
      const order = await ordersApi.create(eventId, selected, auth.user!.access_token)
      navigate(`/siparis/${order.orderId}`)
    } catch (err) {
      setError(toApiError(err))
      setBusy(false)
    }
  }

  return (
    <Suspense fallback={<StagePlaceholder info={panelInfo}>3D salon yükleniyor…</StagePlaceholder>}>
      <SeatMap3D
        venue={venue}
        map={map}
        info={panelInfo}
        waitLabel={waitLabel}
        selected={selected}
        maxSeats={MAX_SEATS}
        live={live}
        busy={busy}
        authenticated={auth.isAuthenticated}
        error={error}
        notice={notice}
        onToggle={toggle}
        onClear={() => setSelected([])}
        onBuy={() => void buy()}
      />
    </Suspense>
  )
}
