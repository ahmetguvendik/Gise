import { lazy, Suspense, useEffect, useMemo, useRef, useState } from 'react'
import { levelLabel, venueTypeInfo } from '../lib/venueTypes'
import type { VenueSectionInput, VenueType } from '../types'
import { sectionColors } from '../venue3d/colors'
import type { SceneSectionInput } from '../venue3d/layout'
import type { VenueScene3DHandle } from '../venue3d/VenueScene3D'

// three.js yalnızca bu önizleme ya da koltuk haritası açılınca indirilir; diğer sayfaların paketi büyümez.
const VenueScene3D = lazy(() => import('../venue3d/VenueScene3D').then((module) => ({ default: module.VenueScene3D })))

const clampSeats = (count: number) => Math.max(0, Math.min(100, Number.isFinite(count) ? Math.trunc(count) : 0))

function toScene(sections: VenueSectionInput[]): SceneSectionInput[] {
  return sections.map((section, si) => ({
    id: `s${si}`,
    name: section.name.trim() || `${si + 1}. bölüm`,
    zone: section.zone,
    level: section.level,
    rows: section.rows.map((row, ri) => ({
      label: row.row.trim() || String(ri + 1),
      seats: Array.from({ length: clampSeats(row.seatCount) }, (_, i) => ({ id: `s${si}:${ri}:${i + 1}`, number: i + 1 })),
    })),
  }))
}

// Alanlar her tuşta değişir; sahne yazma durunca bir kez yeniden kurulur.
function useSettled<T>(value: T, delay = 280) {
  const [settled, setSettled] = useState(value)
  useEffect(() => {
    const timer = setTimeout(() => setSettled(value), delay)
    return () => clearTimeout(timer)
  }, [value, delay])
  return settled
}

interface Props {
  type: VenueType
  sections: VenueSectionInput[]
}

// Yöneticinin girdiği düzenin 3D önizlemesi: mekân tipine göre sahne, katlar ve bölümler anında şekillenir.
export function VenuePreview3D({ type, sections }: Props) {
  const settled = useSettled(sections)
  const scene = useMemo(() => toScene(settled), [settled])
  const colors = useMemo(() => sectionColors(scene.length), [scene.length])
  const handle = useRef<VenueScene3DHandle>(null)
  const total = sections.reduce((sum, s) => sum + s.rows.reduce((rowSum, r) => rowSum + clampSeats(r.seatCount), 0), 0)
  const info = venueTypeInfo(type)

  const labels = useMemo(
    () =>
      scene.map((section, index) => (
        <>
          <span className="venue3d__swatch" style={{ background: colors[index] }} />
          {section.name}
          {info.levels.length > 1 && <small>{levelLabel(type, section.level)}</small>}
        </>
      )),
    [scene, colors, info, type],
  )

  return (
    <figure className="venue-preview" aria-label={`3D önizleme: ${info.label}, toplam ${total} koltuk`}>
      <div className="venue-preview__stage">
        <Suspense fallback={<div className="venue-preview__loading skeleton" />}>
          <VenueScene3D ref={handle} type={type} sections={scene} colors={colors} labels={labels} interactive={false} autoRotate>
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
            </div>
          </VenueScene3D>
        </Suspense>
      </div>
      <figcaption className="muted">
        {info.label} · {scene.length} bölüm · toplam {total} koltuk. Döndürmek için sürükleyin, yakınlaşmak için kaydırın.
      </figcaption>
    </figure>
  )
}
