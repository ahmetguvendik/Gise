import { formatPrice } from '../lib/format'
import { compareRows } from '../lib/rows'
import type { SeatMap, SeatMapSeat } from '../types'

const SEAT_CLASS = { Available: 'seat', Held: 'seat seat--held', Sold: 'seat seat--taken' } as const
const SEAT_LABEL = { Available: '', Held: ', sepette', Sold: ', dolu' } as const

// API koltukları sıra adına göre metin olarak sıralar ("10" "2"den önce gelir); burada sıralara ayrılır ve doğal sıraya konur.
function groupByRow(seats: SeatMapSeat[]) {
  const rows = new Map<string, SeatMapSeat[]>()
  for (const seat of seats) rows.set(seat.row, [...(rows.get(seat.row) ?? []), seat])
  return [...rows.entries()].sort(([a], [b]) => compareRows(a, b))
}

interface Props {
  map: SeatMap
  selected: string[]
  maxSeats: number
  onToggle: (seatId: string) => void
}

// Yedek görünüm: 3D salon açılamayan (WebGL'siz) tarayıcılarda koltuklar sıra sıra düğmelerle seçilir.
// 3D salon açılabiliyorsa hiç gösterilmez.
export function SeatGrid({ map, selected, maxSeats, onToggle }: Props) {
  return (
    <div className="seat-grid">
      <p className="seat-grid__note" role="status">
        Bu tarayıcıda 3D salon açılamadı; koltuklar sıra sıra listeleniyor.
      </p>
      <div className="seat-grid__stage" aria-hidden="true">
        SAHNE
      </div>

      {map.sections.map((section) => (
        <section key={section.sectionId} className="seat-section" aria-label={section.sectionName}>
          <div className="seat-section__head">
            <h2 className="seat-section__name">{section.sectionName}</h2>
            <span className="seat-section__price">{formatPrice(section.price)}</span>
            <span className="muted">{section.availableCount} boş koltuk</span>
          </div>
          <div className="seat-rows">
            {groupByRow(section.seats).map(([row, seats]) => (
              <div key={row} className="seat-row">
                <span className="seat-row__label">{row}</span>
                <div className="seat-row__seats">
                  {seats.map((seat) => {
                    const isSelected = selected.includes(seat.seatId)
                    return (
                      <button
                        key={seat.seatId}
                        type="button"
                        className={SEAT_CLASS[seat.state]}
                        aria-pressed={isSelected}
                        aria-label={`${section.sectionName}, sıra ${row}, koltuk ${seat.number}, ${formatPrice(section.price)}${SEAT_LABEL[seat.state]}`}
                        disabled={!map.isOnSale || !seat.isAvailable || (!isSelected && selected.length >= maxSeats)}
                        onClick={() => onToggle(seat.seatId)}
                      >
                        {seat.number}
                      </button>
                    )
                  })}
                </div>
              </div>
            ))}
          </div>
        </section>
      ))}
    </div>
  )
}
