import { useEffect, useImperativeHandle, useMemo, useRef, useState } from 'react'
import type { ReactNode, Ref } from 'react'
import * as THREE from 'three'
import type { SeatState, VenueType } from '../types'
import { layoutVenue } from './layout'
import type { PlacedSeat, SceneSectionInput } from './layout'
import { VenueScene } from './scene'
import type { ViewName } from './scene'

export interface VenueScene3DHandle {
  view(name: ViewName): void
  focusSection(index: number): void
  focusSeat(id: string): void
}

interface Props {
  type: VenueType
  sections: SceneSectionInput[]
  /** Bölüm renkleri (CSS rengi), `sections` ile aynı sırada. */
  colors: string[]
  /** Koltuk durumları (id'ye göre); verilmezse hepsi boş. */
  states?: ReadonlyMap<string, SeatState> | null
  selected?: readonly string[]
  /** Yalnızca açılışta okunur: koltuklar vurgulanır ve tıklanır. */
  interactive?: boolean
  /** Yalnızca açılışta okunur: kullanıcı dokunana kadar salon döner. */
  autoRotate?: boolean
  /** Her bölümün üstünde yüzen etiket, `sections` ile aynı sırada. */
  labels?: ReactNode[]
  /** Fare bir koltuğun üstündeyken gösterilen bilgi. */
  hoverInfo?: (seat: PlacedSeat) => ReactNode
  onSeatClick?: (seatId: string) => void
  onSeatView?: (active: boolean) => void
  /** WebGL açılamadı: üst bileşen yedek bir görünüm gösterebilir. */
  onUnsupported?: () => void
  ref?: Ref<VenueScene3DHandle>
  className?: string
  children?: ReactNode
}

const NO_SEATS: readonly string[] = []

// Salonu three.js ile çizer. Sahne bir kez kurulur; yerleşim, koltuk durumları ve seçim değişince yalnızca ilgili kısım
// güncellenir. WebGL açılamazsa kısa bir uyarı gösterir ve onUnsupported ile üst bileşene haber verir.
export function VenueScene3D({
  type,
  sections,
  colors,
  states = null,
  selected = NO_SEATS,
  interactive = true,
  autoRotate = false,
  labels,
  hoverInfo,
  onSeatClick,
  onSeatView,
  onUnsupported,
  ref,
  className,
  children,
}: Props) {
  const hostRef = useRef<HTMLDivElement>(null)
  const sceneRef = useRef<VenueScene | null>(null)
  const labelElements = useRef<(HTMLElement | null)[]>([])
  const [failed, setFailed] = useState(false)
  // Konum sahnenin kendi köşesine göre; fare kenara yaklaşınca ipucu imlecin öbür tarafına geçer.
  const [hover, setHover] = useState<{ index: number; x: number; y: number; flipX: boolean; flipY: boolean } | null>(null)

  const tints = useMemo(() => colors.map((color) => new THREE.Color(color)), [colors])
  const layout = useMemo(() => layoutVenue(type, sections, tints.map((color) => [color.r, color.g, color.b])), [type, sections, tints])

  // Sahne bir kez kurulur; geri çağrılar her seferinde en güncel hâllerini görsün.
  const layoutRef = useRef(layout)
  const handlers = useRef({ onSeatClick, onSeatView, onUnsupported })
  useEffect(() => {
    layoutRef.current = layout
    handlers.current = { onSeatClick, onSeatView, onUnsupported }
  })

  useEffect(() => {
    let scene: VenueScene
    try {
      scene = new VenueScene(
        hostRef.current!,
        {
          onHover: (point) => {
            const bounds = hostRef.current?.getBoundingClientRect()
            if (!point || !bounds) return setHover(null)
            const x = point.x - bounds.left
            const y = point.y - bounds.top
            setHover({ index: point.index, x, y, flipX: x > bounds.width - 240, flipY: y > bounds.height - 110 })
          },
          onSelect: (index) => {
            const seat = layoutRef.current.seats[index]
            if (seat) handlers.current.onSeatClick?.(seat.id)
          },
          onSeatView: (active) => handlers.current.onSeatView?.(active),
        },
        { interactive, autoRotate },
      )
    } catch {
      setFailed(true)
      handlers.current.onUnsupported?.()
      return
    }
    sceneRef.current = scene
    scene.setLayout(layoutRef.current, tints)
    return () => {
      scene.dispose()
      sceneRef.current = null
    }
    // Açılışta okunan ayarlar; değişirse sahne yeniden kurulmaz.
    // eslint-disable-next-line
  }, [])

  useEffect(() => {
    sceneRef.current?.setLayout(layout, tints)
  }, [layout, tints])

  useEffect(() => {
    sceneRef.current?.setStates(states, selected)
  }, [layout, states, selected])

  useEffect(() => {
    sceneRef.current?.setLabels(labelElements.current)
  }, [layout, labels?.length])

  useImperativeHandle(
    ref,
    () => ({
      view: (name) => sceneRef.current?.view(name),
      focusSection: (index) => sceneRef.current?.focusSection(index),
      focusSeat: (id) => {
        sceneRef.current?.focusSeat(id)
      },
    }),
    [],
  )

  const hovered = hover && hoverInfo ? layout.seats[hover.index] : undefined

  return (
    <div className={className ? `venue3d ${className}` : 'venue3d'}>
      <div ref={hostRef} className="venue3d__host" />
      {!failed && labels && (
        <div className="venue3d__labels" aria-hidden="true">
          {labels.map((label, index) => (
            <div
              key={sections[index]?.id ?? index}
              ref={(element) => {
                labelElements.current[index] = element
              }}
              className="venue3d__label"
            >
              {label}
            </div>
          ))}
        </div>
      )}
      {hovered && hover && (
        <div
          className="venue3d__tooltip"
          style={{
            left: hover.x,
            top: hover.y,
            transform: `translate(${hover.flipX ? 'calc(-100% - 14px)' : '14px'}, ${hover.flipY ? 'calc(-100% - 14px)' : '14px'})`,
          }}
        >
          {hoverInfo!(hovered)}
        </div>
      )}
      {failed && (
        <p className="venue3d__fallback" role="status">
          Bu tarayıcıda 3D görünüm açılamadı.
        </p>
      )}
      {children}
    </div>
  )
}
