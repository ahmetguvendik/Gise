import { useEffect, useMemo, useRef, useState } from 'react'
import { createPortal } from 'react-dom'
import type { ApiError } from '../api/http'
import { formatPrice } from '../lib/format'
import { levelLabel, venueTypeInfo, zoneLabel } from '../lib/venueTypes'
import type { SeatMap, SeatMapSeat, SeatMapSection, SeatState, VenueDetail } from '../types'
import { priceColors } from '../venue3d/colors'
import type { PlacedSeat, SceneSeatInput, SceneSectionInput } from '../venue3d/layout'
import { VenueScene3D } from '../venue3d/VenueScene3D'
import type { VenueScene3DHandle } from '../venue3d/VenueScene3D'
import { ErrorAlert } from './ErrorAlert'

interface Props {
  venue: VenueDetail
  map: SeatMap
  selected: string[]
  maxSeats: number
  /** Anlık güncelleme bağlı. */
  live: boolean
  total: number
  busy: boolean
  authenticated: boolean
  error: ApiError | null
  notice: string | null
  onToggle: (seatId: string) => void
  onClear: () => void
  onBuy: () => void
  onClose: () => void
}

const STATE_TEXT: Record<SeatState, string> = { Available: 'Boş', Held: 'Başkasının sepetinde', Sold: 'Dolu' }

// Koltuk haritasını mekânın düzeniyle birleştirir: koltuklar ve numaraları haritadan, bölümün yönü ve katı mekândan gelir.
function toScene(venue: VenueDetail, map: SeatMap): SceneSectionInput[] {
  const places = new Map(venue.sections.map((section) => [section.id, section]))
  return map.sections.map((section) => {
    const rows = new Map<string, SceneSeatInput[]>()
    for (const seat of section.seats) {
      const entry = { id: seat.seatId, number: seat.number }
      const list = rows.get(seat.row)
      if (list) list.push(entry)
      else rows.set(seat.row, [entry])
    }
    const place = places.get(section.sectionId)
    return {
      id: section.sectionId,
      name: section.sectionName,
      zone: place?.zone ?? 'Center',
      level: place?.level ?? 0,
      rows: [...rows].map(([label, seats]) => ({ label, seats })),
    }
  })
}

// Etkinlik sayfasındaki koltuk seçiminin büyük ekran hâli: salon 3D, bölümler listede, seçim ve satın alma yanda.
// Seçim ve satın alma durumu SeatPicker'da kalır; burası aynı durumu başka bir yüzle gösterir.
export function SeatMap3D({ venue, map, selected, maxSeats, live, total, busy, authenticated, error, notice, onToggle, onClear, onBuy, onClose }: Props) {
  const handle = useRef<VenueScene3DHandle>(null)
  const closeButton = useRef<HTMLButtonElement>(null)
  const [seatView, setSeatView] = useState(false)
  const [hint, setHint] = useState<string | null>(null)
  const info = venueTypeInfo(venue.type)

  // Harita her anlık değişimde yenilenir; salonun yapısı (bölümler ve koltuk sayıları) ise nadiren değişir.
  const structure = map.sections.map((section) => `${section.sectionId}:${section.seats.length}`).join('|')
  // eslint-disable-next-line
  const sections = useMemo(() => toScene(venue, map), [venue, structure])
  // eslint-disable-next-line
  const colors = useMemo(() => priceColors(map.sections.map((section) => section.price)), [structure])
  const states = useMemo(() => new Map(map.sections.flatMap((section) => section.seats.map((seat) => [seat.seatId, seat.state] as const))), [map])
  const seats = useMemo(() => {
    const result = new Map<string, { section: SeatMapSection; seat: SeatMapSeat }>()
    for (const section of map.sections) for (const seat of section.seats) result.set(seat.seatId, { section, seat })
    return result
  }, [map])

  // SeatPicker her yenilemede yeni bir onClose verir; odak ve sayfa kilidi yalnızca açılışta kurulur, kapanışta bırakılır.
  const closeRef = useRef(onClose)
  useEffect(() => {
    closeRef.current = onClose
  })
  useEffect(() => {
    const previous = document.activeElement as HTMLElement | null
    const overflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'
    closeButton.current?.focus()
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') closeRef.current()
    }
    window.addEventListener('keydown', onKey)
    return () => {
      window.removeEventListener('keydown', onKey)
      document.body.style.overflow = overflow
      previous?.focus()
    }
  }, [])

  useEffect(() => {
    if (!hint) return
    const timer = setTimeout(() => setHint(null), 2600)
    return () => clearTimeout(timer)
  }, [hint])

  const clickSeat = (seatId: string) => {
    const entry = seats.get(seatId)
    if (!entry) return
    const chosen = selected.includes(seatId)
    if (!map.isOnSale) setHint('Bu etkinliğin satışı kapalı.')
    else if (!chosen && !entry.seat.isAvailable) setHint(entry.seat.state === 'Sold' ? 'Bu koltuk dolu.' : 'Bu koltuk başkasının sepetinde.')
    else if (!chosen && selected.length >= maxSeats) setHint(`En fazla ${maxSeats} koltuk seçebilirsiniz.`)
    else onToggle(seatId)
  }

  // Kat (tek katlıda yok) ve yön: "Üst tribün · Sol yan".
  const placeOf = (index: number) => {
    const section = sections[index]
    const parts = [info.levels.length > 1 ? levelLabel(venue.type, section.level) : null, zoneLabel(venue.type, section.zone)]
    return parts.filter(Boolean).join(' · ')
  }

  const labels = map.sections.map((section, index) => (
    <>
      <span className="venue3d__swatch" style={{ background: colors[index] }} />
      {section.sectionName}
      <small>{section.availableCount === 0 ? 'tükendi' : formatPrice(section.price)}</small>
    </>
  ))

  const hoverInfo = (seat: PlacedSeat) => {
    const section = map.sections[seat.section]
    return (
      <>
        <strong>{section.sectionName}</strong>
        <br />
        Sıra {seat.row} · Koltuk {seat.number} · {formatPrice(section.price)}
        <br />
        <span className="muted">{STATE_TEXT[states.get(seat.id) ?? 'Available']}</span>
      </>
    )
  }

  const lastSelected = selected.at(-1)

  return createPortal(
    <div className="seat3d" role="dialog" aria-modal="true" aria-label="3D koltuk haritası">
      <header className="seat3d__bar">
        <div className="seat3d__title">
          <strong>{venue.name}</strong>
          <span>
            {venue.city} · {info.label}
          </span>
        </div>
        {live && <span className="seat-legend__live">Anlık güncelleniyor</span>}
        <button ref={closeButton} type="button" className="button button--outline" onClick={onClose}>
          Kapat ✕
        </button>
      </header>

      <div className="seat3d__body">
        <VenueScene3D
          ref={handle}
          className="seat3d__scene"
          type={venue.type}
          sections={sections}
          colors={colors}
          states={states}
          selected={selected}
          labels={labels}
          hoverInfo={hoverInfo}
          onSeatClick={clickSeat}
          onSeatView={setSeatView}
          autoRotate
        >
          <div className="venue3d__toolbar" role="group" aria-label="Kamera">
            <button type="button" onClick={() => handle.current?.view('overview')}>
              Genel
            </button>
            <button type="button" onClick={() => handle.current?.view('top')}>
              Üstten
            </button>
            <button type="button" onClick={() => handle.current?.view('stage')}>
              Sahneden
            </button>
            <button type="button" onClick={() => lastSelected && handle.current?.focusSeat(lastSelected)} disabled={!lastSelected}>
              Koltuktan bak
            </button>
          </div>
          {seatView && (
            <button type="button" className="seat3d__exit" onClick={() => handle.current?.view('overview')}>
              ← Salona dön
            </button>
          )}
          {hint && (
            <div className="seat3d__hint" role="status">
              {hint}
            </div>
          )}
          <p className="seat3d__help">Döndürmek için sürükleyin · yakınlaşmak için kaydırın · koltuğa tıklayarak seçin</p>
        </VenueScene3D>

        <aside className="seat3d__panel">
          <div className="seat3d__scroll">
            <ul className="seat3d__legend" aria-label="Koltuk durumları">
              <li>
                <span className="seat3d__dot seat3d__dot--free" /> Boş
              </li>
              <li>
                <span className="seat3d__dot seat3d__dot--chosen" /> Seçili
              </li>
              <li>
                <span className="seat3d__dot seat3d__dot--held" /> Sepette
              </li>
              <li>
                <span className="seat3d__dot seat3d__dot--sold" /> Dolu
              </li>
            </ul>

            {notice && <div className="notice notice--warning">{notice}</div>}
            {map.soldOut && <div className="notice notice--soldout">Bu etkinliğin biletleri tükendi.</div>}

            <h3 className="seat3d__heading">Bölümler</h3>
            <ul className="seat3d__sections">
              {map.sections.map((section, index) => (
                <li key={section.sectionId}>
                  <button type="button" className="seat3d__section" onClick={() => handle.current?.focusSection(index)}>
                    <span className="venue3d__swatch" style={{ background: colors[index] }} />
                    <span className="seat3d__section-name">
                      {section.sectionName}
                      {placeOf(index) && <small>{placeOf(index)}</small>}
                    </span>
                    <span className="seat3d__section-price">{formatPrice(section.price)}</span>
                    <small className="muted">{section.availableCount} boş</small>
                  </button>
                </li>
              ))}
            </ul>

            <h3 className="seat3d__heading">Seçiminiz</h3>
            {selected.length === 0 ? (
              <p className="muted">Salondan bir koltuğa tıklayın; en fazla {maxSeats} koltuk seçebilirsiniz.</p>
            ) : (
              <ul className="seat3d__picked">
                {selected.map((id) => {
                  const entry = seats.get(id)
                  if (!entry) return null
                  return (
                    <li key={id}>
                      <span>
                        {entry.section.sectionName} · {entry.seat.row}-{entry.seat.number}
                      </span>
                      <strong>{formatPrice(entry.section.price)}</strong>
                      <button type="button" className="seat3d__link" onClick={() => handle.current?.focusSeat(id)}>
                        Koltuktan bak
                      </button>
                      <button type="button" className="seat3d__link" aria-label="Koltuğu seçimden çıkar" onClick={() => onToggle(id)}>
                        ✕
                      </button>
                    </li>
                  )
                })}
              </ul>
            )}

            {error && <ErrorAlert error={error} />}
          </div>

          {selected.length > 0 && (
            <div className="seat3d__buy">
              <div className="seat-summary__info">
                <span>{selected.length} koltuk</span>
                <strong className="seat-summary__total">{formatPrice(total)}</strong>
              </div>
              <div className="seat-summary__actions">
                <button type="button" className="button button--ghost" onClick={onClear} disabled={busy}>
                  Temizle
                </button>
                <button type="button" className="button button--lg" onClick={onBuy} disabled={busy}>
                  {busy ? 'Sipariş açılıyor…' : authenticated ? 'Satın al' : 'Giriş yap ve satın al'}
                </button>
              </div>
            </div>
          )}
        </aside>
      </div>
    </div>,
    document.body,
  )
}
