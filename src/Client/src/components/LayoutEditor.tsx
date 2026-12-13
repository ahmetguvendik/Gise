import { venueTypeInfo, zoneLabel } from '../lib/venueTypes'
import type { SectionZone, VenueSectionInput, VenueType } from '../types'

interface Props {
  type: VenueType
  sections: VenueSectionInput[]
  onChange: (sections: VenueSectionInput[]) => void
  disabled?: boolean
}

type Rows = VenueSectionInput['rows']

// Sunucudaki sınırlarla aynı (VenueSectionInputValidator: sırada 1-100 koltuk); asıl kontrol backend'de.
const MAX_SEATS_PER_ROW = 100
const MAX_ROWS = 60

const clamp = (value: number, min: number, max: number) => Math.min(max, Math.max(min, Math.trunc(Number.isFinite(value) ? value : min)))

// Sıra adları: 26 sıraya kadar A, B, C…; daha fazlasında 1, 2, 3…
const rowName = (index: number, total: number) => (total <= 26 ? String.fromCharCode(65 + index) : String(index + 1))

// Düzenli bir ızgaradan sıralar üretir: ilk sıra `first` koltuk, her sıra bir öncekinden `step` fazla.
function buildRows(count: number, first: number, step: number): Rows {
  return Array.from({ length: count }, (_, i) => ({ row: rowName(i, count), seatCount: clamp(first + step * i, 1, MAX_SEATS_PER_ROW) }))
}

// Sıralar tam olarak buildRows'un ürettiği biçimdeyse sayıları döner; elle adlandırılmış ya da düzensizse null.
function gridOf(rows: Rows) {
  if (rows.length === 0) return null
  const first = rows[0].seatCount
  const step = rows.length > 1 ? rows[1].seatCount - first : 0
  const same = buildRows(rows.length, first, step).every((r, i) => r.row === rows[i].row && r.seatCount === rows[i].seatCount)
  return same ? { count: rows.length, first, step } : null
}

const seatTotal = (rows: Rows) => rows.reduce((sum, row) => sum + (row.seatCount > 0 ? row.seatCount : 0), 0)

export function LayoutEditor({ type, sections, onChange, disabled = false }: Props) {
  const info = venueTypeInfo(type)
  const updateSection = (index: number, next: VenueSectionInput) =>
    onChange(sections.map((section, i) => (i === index ? next : section)))

  return (
    <div className="layout-editor">
      {sections.map((section, sectionIndex) => {
        const grid = gridOf(section.rows)
        const setGrid = (patch: Partial<{ count: number; first: number; step: number }>) => {
          const next = { count: section.rows.length, first: section.rows[0]?.seatCount ?? 10, step: 0, ...grid, ...patch }
          updateSection(sectionIndex, { ...section, rows: buildRows(clamp(next.count, 1, MAX_ROWS), clamp(next.first, 1, MAX_SEATS_PER_ROW), clamp(next.step, -20, 20)) })
        }
        return (
          <fieldset key={sectionIndex} className="section-editor" disabled={disabled}>
            <legend className="visually-hidden">{section.name || `${sectionIndex + 1}. bölüm`}</legend>
            <div className="section-editor__head">
              <label>
                Bölüm adı
                <input
                  value={section.name}
                  placeholder="ör. Parter Orta, Balkon"
                  onChange={(e) => updateSection(sectionIndex, { ...section, name: e.target.value })}
                  required
                />
              </label>
              <button
                type="button"
                className="button button--ghost"
                onClick={() => onChange(sections.filter((_, i) => i !== sectionIndex))}
                disabled={sections.length === 1}
              >
                Bölümü kaldır
              </button>
            </div>

            {info.zones.length > 0 && (
              <div className="section-editor__place">
                <label>
                  {type === 'Hall' ? 'Sütun (seyircinin bakışından)' : 'Yön (seyircinin bakışından)'}
                  <select value={section.zone} onChange={(e) => updateSection(sectionIndex, { ...section, zone: e.target.value as SectionZone })}>
                    {info.zones.map((zone) => (
                      <option key={zone} value={zone}>
                        {zoneLabel(type, zone)}
                      </option>
                    ))}
                  </select>
                </label>
                {info.levels.length > 1 && (
                  <label>
                    Kat
                    <select value={section.level} onChange={(e) => updateSection(sectionIndex, { ...section, level: Number(e.target.value) })}>
                      {info.levels.map((name, level) => (
                        <option key={name} value={level}>
                          {name}
                        </option>
                      ))}
                    </select>
                  </label>
                )}
              </div>
            )}

            {grid ? (
              <div className="section-editor__grid">
                <label>
                  Sıra sayısı
                  <input type="number" min="1" max={MAX_ROWS} value={grid.count} onChange={(e) => setGrid({ count: Number(e.target.value) })} />
                </label>
                <label>
                  İlk sırada koltuk
                  <input type="number" min="1" max={MAX_SEATS_PER_ROW} value={grid.first} onChange={(e) => setGrid({ first: Number(e.target.value) })} />
                </label>
                <label>
                  Her sırada artış
                  <input type="number" min="-20" max="20" value={grid.step} onChange={(e) => setGrid({ step: Number(e.target.value) })} />
                </label>
              </div>
            ) : (
              <div className="section-editor__irregular">
                <span className="muted">Sıralar düzensiz; aşağıdan tek tek düzenleyebilirsiniz.</span>
                <button
                  type="button"
                  className="button button--outline"
                  onClick={() => updateSection(sectionIndex, { ...section, rows: buildRows(clamp(section.rows.length, 1, MAX_ROWS), clamp(section.rows[0]?.seatCount ?? 10, 1, MAX_SEATS_PER_ROW), 0) })}
                >
                  Düzenli sıralara çevir
                </button>
              </div>
            )}

            <p className="section-editor__total">
              <strong>{section.rows.length}</strong> sıra · <strong>{seatTotal(section.rows)}</strong> koltuk
            </p>

            <details className="row-details" open={!grid}>
              <summary>Sıraları tek tek düzenle</summary>
              <div className="row-editor">
                {section.rows.map((row, rowIndex) => (
                  <div key={rowIndex} className="row-editor__row">
                    <label>
                      <span className="visually-hidden">{rowIndex + 1}. sıranın adı</span>
                      <input
                        value={row.row}
                        placeholder="Sıra"
                        onChange={(e) =>
                          updateSection(sectionIndex, {
                            ...section,
                            rows: section.rows.map((r, i) => (i === rowIndex ? { ...r, row: e.target.value } : r)),
                          })
                        }
                        required
                      />
                    </label>
                    <label>
                      <span className="visually-hidden">{row.row || rowIndex + 1}. sıradaki koltuk sayısı</span>
                      <input
                        type="number"
                        min="1"
                        max={MAX_SEATS_PER_ROW}
                        value={row.seatCount}
                        placeholder="Koltuk"
                        onChange={(e) =>
                          updateSection(sectionIndex, {
                            ...section,
                            rows: section.rows.map((r, i) => (i === rowIndex ? { ...r, seatCount: Number(e.target.value) } : r)),
                          })
                        }
                        required
                      />
                    </label>
                    <button
                      type="button"
                      className="button button--ghost"
                      aria-label={`${row.row} sırasını kaldır`}
                      onClick={() => updateSection(sectionIndex, { ...section, rows: section.rows.filter((_, i) => i !== rowIndex) })}
                      disabled={section.rows.length === 1}
                    >
                      Kaldır
                    </button>
                  </div>
                ))}
                <button
                  type="button"
                  className="button button--outline"
                  onClick={() =>
                    updateSection(sectionIndex, {
                      ...section,
                      rows: [...section.rows, { row: String(section.rows.length + 1), seatCount: section.rows.at(-1)?.seatCount ?? 10 }],
                    })
                  }
                >
                  + Sıra ekle
                </button>
              </div>
            </details>
          </fieldset>
        )
      })}

      {!disabled && (
        <button
          type="button"
          className="button button--contrast"
          onClick={() => onChange([...sections, { name: '', zone: 'Center', level: 0, rows: buildRows(8, 12, 0) }])}
        >
          + Bölüm ekle
        </button>
      )}
    </div>
  )
}
