import { useEffect, useMemo, useRef, useState } from 'react'
import type { ReactNode } from 'react'
import type { ApiError } from '../api/http'
import { formatPrice } from '../lib/format'
import { levelLabel, venueTypeInfo, zoneLabel } from '../lib/venueTypes'
import type { SeatMap, SeatMapSeat, SeatMapSection, SeatState, VenueDetail } from '../types'
import { priceColors } from '../venue3d/colors'
import type { PlacedSeat, SceneSeatInput, SceneSectionInput } from '../venue3d/layout'
import { VenueScene3D } from '../venue3d/VenueScene3D'
import type { VenueScene3DHandle } from '../venue3d/VenueScene3D'
import { ErrorAlert } from './ErrorAlert'
import { SeatGrid } from './SeatGrid'

interface Props {
  venue: VenueDetail
  map: SeatMap
  /** Panelin üstünde yazan etkinlik bilgisi: ad, tarih, mekân, fiyat. */
  info: ReactNode
  selected: string[]
  maxSeats: number
  /** Anlık güncelleme bağlı. */
  live: boolean
  busy: boolean
  authenticated: boolean
  /** Doluysa satın alma kapalıdır ve düğmede bu yazar (bekleme sırası). */
  waitLabel: string | null
  error: ApiError | null
  notice: string | null
  onToggle: (seatId: string) => void
  onClear: () => void
  onBuy: () => void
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

// Etkinlik sayfasının asıl görünümü: solda mekânın tipine göre kurulmuş 3D salon, sağda etkinlik bilgisi, bölümler,
// seçim ve satın alma. Seçim ve satın alma durumu SeatPicker'da kalır; burası aynı durumu 3D yüzle gösterir.
export function SeatMap3D({ venue, map, info, selected, maxSeats, live, busy, authenticated, waitLabel, error, notice, onToggle, onClear, onBuy }: Props) {
  const handle = useRef<VenueScene3DHandle>(null)
  const [seatView, setSeatView] = useState(false)
  const [hint, setHint] = useState<string | null>(null)
  // WebGL açılamazsa salon yerine sıra sıra koltuk listesi gösterilir; kamera düğmeleri anlamsızlaşır.
  const [unsupported, setUnsupported] = useState(false)
  const typeInfo = venueTypeInfo(venue.type)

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
    const parts = [typeInfo.levels.length > 1 ? levelLabel(venue.type, section.level) : null, zoneLabel(venue.type, section.zone)]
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
  const total = selected.reduce((sum, id) => sum + (seats.get(id)?.section.price ?? 0), 0)

  return (
    <section className="stage" aria-label="Koltuk seçimi">
      <div className={unsupported ? 'stage__main stage__main--grid' : 'stage__main'}>
        {unsupported ? (
          <SeatGrid map={map} selected={selected} maxSeats={maxSeats} onToggle={onToggle} />
        ) : (
          <VenueScene3D
            ref={handle}
            className="stage__scene"
            type={venue.type}
            sections={sections}
            colors={colors}
            states={states}
            selected={selected}
            labels={labels}
            hoverInfo={hoverInfo}
            onSeatClick={clickSeat}
            onSeatView={setSeatView}
            onUnsupported={() => setUnsupported(true)}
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
            <p className="stage__help">Döndürmek için sürükleyin · yakınlaşmak için kaydırın · koltuğa tıklayarak seçin</p>
            {seatView && (
              <button type="button" className="stage__exit" onClick={() => handle.current?.view('overview')}>
                ← Salona dön
              </button>
            )}
            {hint && (
              <div className="stage__hint" role="status">
                {hint}
              </div>
            )}
          </VenueScene3D>
        )}
      </div>

      <aside className="stage__panel">
        <div className="stage__scroll">
          {info}

          <ul className="stage__legend" aria-label="Koltuk durumları">
            <li>
              <span className="stage__dot stage__dot--free" /> Boş
            </li>
            <li>
              <span className="stage__dot stage__dot--chosen" /> Seçili
            </li>
            <li>
              <span className="stage__dot stage__dot--held" /> Sepette
            </li>
            <li>
              <span className="stage__dot stage__dot--sold" /> Dolu
            </li>
            {live && <li className="stage__live">Anlık güncelleniyor</li>}
          </ul>

          {notice && <div className="notice notice--warning">{notice}</div>}
          {map.soldOut ? (
            <div className="notice notice--soldout">Bu etkinliğin biletleri tükendi.</div>
          ) : (
            !map.isOnSale && <p className="muted">Bu etkinliğin satışı kapalı.</p>
          )}

          <h2 className="stage__heading">Bölümler</h2>
          <ul className="stage__sections">
            {map.sections.map((section, index) => (
              <li key={section.sectionId}>
                <button type="button" className="stage__section" disabled={unsupported} onClick={() => handle.current?.focusSection(index)}>
                  <span className="venue3d__swatch" style={{ background: colors[index] }} />
                  <span className="stage__section-name">
                    {section.sectionName}
                    {placeOf(index) && <small>{placeOf(index)}</small>}
                  </span>
                  <span className="stage__section-price">{formatPrice(section.price)}</span>
                  <small className="muted">{section.availableCount} boş</small>
                </button>
              </li>
            ))}
          </ul>

          <h2 className="stage__heading">Seçiminiz</h2>
          {selected.length === 0 ? (
            <p className="muted">
              {unsupported ? 'Listeden' : 'Salondan'} bir koltuk seçin; en fazla {maxSeats} koltuk seçebilirsiniz.
            </p>
          ) : (
            <ul className="stage__picked">
              {selected.map((id) => {
                const entry = seats.get(id)
                if (!entry) return null
                return (
                  <li key={id}>
                    <span>
                      {entry.section.sectionName} · {entry.seat.row}-{entry.seat.number}
                    </span>
                    <strong>{formatPrice(entry.section.price)}</strong>
                    {!unsupported && (
                      <button type="button" className="stage__link" onClick={() => handle.current?.focusSeat(id)}>
                        Koltuktan bak
                      </button>
                    )}
                    <button type="button" className="stage__link" aria-label="Koltuğu seçimden çıkar" onClick={() => onToggle(id)}>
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
          <div className="stage__buy" role="status">
            <div className="stage__buy-info">
              <span>{selected.length} koltuk</span>
              <strong className="stage__buy-total">{formatPrice(total)}</strong>
            </div>
            <div className="stage__buy-actions">
              <button type="button" className="button button--ghost" onClick={onClear} disabled={busy}>
                Temizle
              </button>
              <button type="button" className="button button--lg" onClick={onBuy} disabled={busy || waitLabel !== null}>
                {busy ? 'Sipariş açılıyor…' : (waitLabel ?? (authenticated ? 'Satın al' : 'Giriş yap ve satın al'))}
              </button>
            </div>
          </div>
        )}
      </aside>
    </section>
  )
}
