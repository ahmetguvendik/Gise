import * as THREE from 'three'
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js'
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js'
import type { SeatState } from '../types'
import type { VenueLayout } from './layout'
import { buildShell, buildStage } from './stages'
import type { Tick } from './stages'

const BACKGROUND = 0x0c0806
const HELD = new THREE.Color('#f59e0b')
const SOLD = new THREE.Color('#4b3f38')
const SELECTED = new THREE.Color('#ffffff')
const PIN = 0xff5a1f
// Kamera zeminin altına inemez.
/** Kamera en fazla mekânın yarıçapının bu kadar katı uzaklaşabilir. */
const MAX_ZOOM_OUT = 7
const ORBIT_MAX_POLAR = Math.PI * 0.495

export type ViewName = 'overview' | 'stage' | 'top'

export interface SceneCallbacks {
  /** Fare bir koltuğun üstünde: ekran konumuyla; koltuktan çıkınca null. */
  onHover(hover: { index: number; x: number; y: number } | null): void
  onSelect(index: number): void
  /** Koltuktan bakış açıldı ya da kapandı. */
  onSeatView(active: boolean): void
}

export interface SceneOptions {
  /** Koltuklar vurgulanır ve tıklanır; kapalıysa yalnızca gezilir (düzenleyicideki önizleme). */
  interactive: boolean
  /** Kullanıcı dokunana kadar salon yavaşça döner. */
  autoRotate: boolean
}

interface Pose {
  position: THREE.Vector3
  target: THREE.Vector3
}

interface Tween {
  from: Pose
  to: Pose
  start: number
  duration: number
}

/** Oturak, arkalık ve ayaktan oluşan tek bir koltuk; renk tonu köşe renklerinde, bölüm rengi örnek başına verilir. */
function seatGeometry() {
  const parts: THREE.BufferGeometry[] = []
  const add = (w: number, h: number, d: number, x: number, y: number, z: number, shade: number) => {
    const geometry = new THREE.BoxGeometry(w, h, d)
    geometry.translate(x, y, z)
    geometry.setAttribute('color', new THREE.BufferAttribute(new Float32Array(geometry.attributes.position.count * 3).fill(shade), 3))
    parts.push(geometry)
  }
  add(0.5, 0.12, 0.46, 0, 0.45, 0.04, 1)
  add(0.5, 0.52, 0.1, 0, 0.78, -0.2, 0.8)
  add(0.12, 0.42, 0.26, 0, 0.21, -0.02, 0.3)
  const merged = mergeGeometries(parts)
  for (const part of parts) part.dispose()
  if (!merged) throw new Error('Koltuk geometrisi birleştirilemedi')
  return merged
}

const easeInOut = (t: number) => (t < 0.5 ? 4 * t * t * t : 1 - Math.pow(-2 * t + 2, 3) / 2)

export class VenueScene {
  private readonly container: HTMLElement
  private readonly callbacks: SceneCallbacks
  private readonly renderer: THREE.WebGLRenderer
  private readonly scene = new THREE.Scene()
  private readonly camera = new THREE.PerspectiveCamera(45, 1, 0.1, 1800)
  private readonly controls: OrbitControls
  private readonly raycaster = new THREE.Raycaster()
  private readonly resizeObserver: ResizeObserver
  private readonly visibility: IntersectionObserver
  private readonly interactive: boolean

  private world: THREE.Group | null = null
  private ticks: Tick[] = []
  private pins = new THREE.Group()
  private layout: VenueLayout | null = null
  private seatMesh: THREE.InstancedMesh | null = null
  private seatIndex = new Map<string, number>()
  private tints: THREE.Color[] = []
  private states: ReadonlyMap<string, SeatState> | null = null
  private selected = new Set<string>()
  private hovered = -1
  private labels: (HTMLElement | null)[] = []
  private readonly labelWidths = new WeakMap<HTMLElement, number>()
  private tween: Tween | null = null
  private seatView = false
  private visible = true
  private pointer = { x: 0, y: 0, dirty: false, inside: false }
  private press = { x: 0, y: 0, time: 0 }
  private readonly scratch = new THREE.Vector3()

  constructor(container: HTMLElement, callbacks: SceneCallbacks, options: SceneOptions) {
    this.container = container
    this.callbacks = callbacks
    this.interactive = options.interactive

    this.renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' })
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2))
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping
    this.renderer.toneMappingExposure = 1.15
    this.renderer.domElement.className = 'venue3d__canvas'
    container.prepend(this.renderer.domElement)

    this.scene.background = new THREE.Color(BACKGROUND)
    this.scene.fog = new THREE.FogExp2(BACKGROUND, 0.0034)
    this.scene.add(new THREE.HemisphereLight(0xd6dcff, 0x4a3426, 1.05))
    const key = new THREE.DirectionalLight(0xffe2c0, 1.5)
    key.position.set(-40, 80, 60)
    this.scene.add(key)
    this.scene.add(this.pins)

    this.controls = new OrbitControls(this.camera, this.renderer.domElement)
    this.controls.enableDamping = true
    this.controls.dampingFactor = 0.08
    this.controls.maxPolarAngle = ORBIT_MAX_POLAR
    this.controls.screenSpacePanning = true
    this.controls.autoRotate = options.autoRotate
    this.controls.autoRotateSpeed = 0.6
    this.controls.addEventListener('start', () => {
      this.tween = null
      this.controls.autoRotate = false
    })

    const element = this.renderer.domElement
    element.addEventListener('pointerdown', this.onPointerDown)
    element.addEventListener('pointerup', this.onPointerUp)
    element.addEventListener('pointermove', this.onPointerMove)
    element.addEventListener('pointerleave', this.onPointerLeave)

    this.resizeObserver = new ResizeObserver(() => this.resize())
    this.resizeObserver.observe(container)
    this.visibility = new IntersectionObserver(([entry]) => {
      this.visible = entry.isIntersecting
    })
    this.visibility.observe(container)
    this.resize()
    this.renderer.setAnimationLoop(this.frame)
  }

  /** Salonu kurar; `tints` bölüm renkleri. Kamera ilk kurulumda ve mekân tipi değişince genel bakışa döner, düzenleme sırasında yerinde kalır. */
  setLayout(layout: VenueLayout, tints: THREE.Color[]) {
    const resetCamera = !this.layout || this.layout.type !== layout.type
    this.disposeWorld()
    this.layout = layout
    this.tints = tints
    const world = new THREE.Group()
    this.world = world
    this.ticks = []

    for (const built of [buildShell(layout), buildStage(layout)]) {
      world.add(built.group)
      this.ticks.push(...built.ticks)
    }

    if (layout.terrace.positions.length > 0) {
      const geometry = new THREE.BufferGeometry()
      geometry.setAttribute('position', new THREE.Float32BufferAttribute(layout.terrace.positions, 3))
      geometry.setAttribute('normal', new THREE.Float32BufferAttribute(layout.terrace.normals, 3))
      geometry.setAttribute('color', new THREE.Float32BufferAttribute(layout.terrace.colors, 3))
      world.add(new THREE.Mesh(geometry, new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.92, metalness: 0 })))
    }

    this.seatMesh = null
    this.seatIndex = new Map(layout.seats.map((seat, index) => [seat.id, index]))
    if (layout.seats.length > 0) {
      const mesh = new THREE.InstancedMesh(seatGeometry(), new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.55, metalness: 0.08 }), layout.seats.length)
      const matrix = new THREE.Matrix4()
      const rotation = new THREE.Quaternion()
      const up = new THREE.Vector3(0, 1, 0)
      const one = new THREE.Vector3(1, 1, 1)
      layout.seats.forEach((seat, index) => {
        rotation.setFromAxisAngle(up, seat.yaw)
        matrix.compose(this.scratch.set(seat.x, seat.y, seat.z), rotation, one)
        mesh.setMatrixAt(index, matrix)
      })
      mesh.instanceMatrix.needsUpdate = true
      mesh.frustumCulled = false
      this.seatMesh = mesh
      world.add(mesh)
    }

    // Sahne önü ışığı: sahne platformu ve ilk sıralar sıcak bir tonla aydınlanır.
    const glow = new THREE.PointLight(0xff7a3d, 700, 90, 2)
    glow.position.set(0, layout.stage.height + 5, 6)
    world.add(glow)

    this.scene.add(world)
    this.hovered = -1
    this.applyColors()
    this.updatePins()

    this.controls.maxDistance = layout.bounds.radius * MAX_ZOOM_OUT
    this.controls.minDistance = 4
    if (resetCamera) this.place(this.overviewPose())
  }

  setStates(states: ReadonlyMap<string, SeatState> | null, selected: readonly string[]) {
    this.states = states
    this.selected = new Set(selected)
    this.applyColors()
    this.updatePins()
  }

  /** Bölüm etiketlerinin DOM düğümleri: her kare, bölümün üstündeki noktaya taşınır. */
  setLabels(elements: (HTMLElement | null)[]) {
    this.labels = elements
  }

  view(name: ViewName) {
    if (!this.layout) return
    this.leaveSeatView()
    const { center, radius } = this.layout.bounds
    const middle = new THREE.Vector3(...center)
    if (name === 'overview') this.flyTo(this.overviewPose())
    else if (name === 'top') this.flyTo({ position: middle.clone().add(new THREE.Vector3(0, radius * 2.6, 0.5)), target: middle })
    else {
      const { stage } = this.layout
      this.flyTo({
        position: new THREE.Vector3(0, stage.height + 2.6, -stage.depth * 0.3),
        target: new THREE.Vector3(middle.x, middle.y * 0.8, middle.z + radius * 0.4),
      })
    }
  }

  focusSection(index: number) {
    const spot = this.layout?.spots[index]
    if (!spot) return
    this.leaveSeatView()
    const center = new THREE.Vector3(...spot.center)
    // Bölüme sahne tarafından, yukarıdan bakılır; koltukların yüzü ve sıra numaraları görünür.
    const towardStage = new THREE.Vector3(-center.x, 0, -center.z).normalize()
    this.flyTo({ position: center.clone().addScaledVector(towardStage, spot.radius * 1.5).add(new THREE.Vector3(0, spot.radius * 1.15, 0)), target: center })
  }

  /** Kamerayı koltuğa oturtur: oradan sahne nasıl görünüyor. */
  focusSeat(id: string) {
    const index = this.seatIndex.get(id)
    const layout = this.layout
    if (index === undefined || !layout) return false
    const seat = layout.seats[index]
    const forward = new THREE.Vector3(Math.sin(seat.yaw), 0, Math.cos(seat.yaw))
    const eye = new THREE.Vector3(seat.x, seat.y + 1.2, seat.z).addScaledVector(forward, -0.1)
    const lookAt = new THREE.Vector3(0, layout.stage.height + 2.4, -layout.stage.depth * 0.45)
    const direction = lookAt.clone().sub(eye).normalize()
    this.enterSeatView()
    this.flyTo({ position: eye, target: eye.clone().addScaledVector(direction, 0.01) })
    return true
  }

  dispose() {
    this.renderer.setAnimationLoop(null)
    this.resizeObserver.disconnect()
    this.visibility.disconnect()
    const element = this.renderer.domElement
    element.removeEventListener('pointerdown', this.onPointerDown)
    element.removeEventListener('pointerup', this.onPointerUp)
    element.removeEventListener('pointermove', this.onPointerMove)
    element.removeEventListener('pointerleave', this.onPointerLeave)
    this.controls.dispose()
    this.disposeWorld()
    this.renderer.dispose()
    element.remove()
  }

  // --- Kamera ------------------------------------------------------------------------------------------------------------

  private overviewPose(): Pose {
    const layout = this.layout!
    const { center, radius } = layout.bounds
    const arena = layout.type === 'Arena'
    // Çerçeve darsa (düzenleyici önizlemesi, telefon) yatay görüş alanı daralır; yanlar kesilmesin diye aynı oranda uzaklaşılır.
    const narrow = Math.max(1, 1.33 / this.camera.aspect)
    const distance = radius * (arena ? 1.7 : 2) * narrow
    const target = new THREE.Vector3(...center)
    return { position: target.clone().add(new THREE.Vector3(0, distance * (arena ? 0.8 : 0.55), distance * (arena ? 0.7 : 0.85))), target }
  }

  private place(pose: Pose) {
    this.camera.position.copy(pose.position)
    this.controls.target.copy(pose.target)
    this.controls.update()
  }

  private flyTo(pose: Pose) {
    this.controls.autoRotate = false
    this.tween = {
      from: { position: this.camera.position.clone(), target: this.controls.target.clone() },
      to: pose,
      start: performance.now(),
      duration: 1000,
    }
  }

  private enterSeatView() {
    if (this.seatView) return
    this.seatView = true
    this.camera.fov = 62
    this.camera.updateProjectionMatrix()
    this.callbacks.onSeatView(true)
  }

  // Koltukta kamera yerinde döner: hedef gözün hemen önündedir. Sınırlar uçuş bitince konur; uçuş sürerken kamerayı
  // hedefe yapıştırıp yolunu bozarlardı.
  private lockSeatView() {
    this.controls.enableZoom = false
    this.controls.enablePan = false
    this.controls.minDistance = 0.001
    this.controls.maxDistance = 0.05
    this.controls.minPolarAngle = 0.4
    this.controls.maxPolarAngle = 2.5
    this.controls.rotateSpeed = -0.45
  }

  private leaveSeatView() {
    if (!this.seatView) return
    this.seatView = false
    this.camera.fov = 45
    this.camera.updateProjectionMatrix()
    this.controls.enableZoom = true
    this.controls.enablePan = true
    this.controls.minDistance = 4
    this.controls.maxDistance = (this.layout?.bounds.radius ?? 100) * MAX_ZOOM_OUT
    this.controls.minPolarAngle = 0
    this.controls.maxPolarAngle = ORBIT_MAX_POLAR
    this.controls.rotateSpeed = 1
    this.callbacks.onSeatView(false)
  }

  // --- Koltuklar ---------------------------------------------------------------------------------------------------------

  private applyColors() {
    const mesh = this.seatMesh
    if (!mesh || !this.layout) return
    const color = new THREE.Color()
    this.layout.seats.forEach((seat, index) => {
      const state = this.states?.get(seat.id) ?? 'Available'
      if (this.selected.has(seat.id)) color.copy(SELECTED)
      else if (state === 'Sold') color.copy(SOLD)
      else if (state === 'Held') color.copy(HELD)
      else color.copy(this.tints[seat.section % this.tints.length] ?? SELECTED)
      if (index === this.hovered) color.lerp(SELECTED, 0.5)
      mesh.setColorAt(index, color)
    })
    if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true
  }

  /** Seçili koltuğun üstünde süzülen turuncu ok: kalabalık salonda koltuğunuzu uzaktan bulursunuz. */
  private updatePins() {
    for (const child of [...this.pins.children]) {
      this.pins.remove(child)
      const mesh = child as THREE.Mesh
      mesh.geometry.dispose()
      ;(mesh.material as THREE.Material).dispose()
    }
    if (!this.layout) return
    for (const id of this.selected) {
      const index = this.seatIndex.get(id)
      if (index === undefined) continue
      const seat = this.layout.seats[index]
      const geometry = new THREE.ConeGeometry(0.42, 1.1, 14)
      geometry.rotateX(Math.PI)
      const pin = new THREE.Mesh(geometry, new THREE.MeshBasicMaterial({ color: PIN, toneMapped: false }))
      pin.position.set(seat.x, seat.y + 2.3, seat.z)
      pin.userData.baseY = seat.y + 2.3
      this.pins.add(pin)
    }
  }

  private pick(clientX: number, clientY: number) {
    const mesh = this.seatMesh
    if (!mesh) return -1
    const rect = this.renderer.domElement.getBoundingClientRect()
    this.raycaster.setFromCamera(new THREE.Vector2(((clientX - rect.left) / rect.width) * 2 - 1, -((clientY - rect.top) / rect.height) * 2 + 1), this.camera)
    return this.raycaster.intersectObject(mesh, false)[0]?.instanceId ?? -1
  }

  private readonly onPointerDown = (event: PointerEvent) => {
    this.press = { x: event.clientX, y: event.clientY, time: performance.now() }
  }

  // Sürükleme kamerayı döndürür; yalnızca kısa ve kıpırdamayan basış tıklamadır.
  private readonly onPointerUp = (event: PointerEvent) => {
    if (!this.interactive || event.button !== 0) return
    const moved = Math.hypot(event.clientX - this.press.x, event.clientY - this.press.y)
    if (moved > 6 || performance.now() - this.press.time > 600) return
    const index = this.pick(event.clientX, event.clientY)
    if (index >= 0) this.callbacks.onSelect(index)
  }

  private readonly onPointerMove = (event: PointerEvent) => {
    if (!this.interactive || event.pointerType === 'touch') return
    this.pointer = { x: event.clientX, y: event.clientY, dirty: true, inside: true }
  }

  private readonly onPointerLeave = () => {
    this.pointer.inside = false
    this.pointer.dirty = false
    this.setHovered(-1, 0, 0)
  }

  private setHovered(index: number, x: number, y: number) {
    if (index !== this.hovered) {
      this.hovered = index
      this.applyColors()
      this.renderer.domElement.style.cursor = index >= 0 ? 'pointer' : ''
    }
    this.callbacks.onHover(index >= 0 ? { index, x, y } : null)
  }

  // --- Döngü -------------------------------------------------------------------------------------------------------------

  private resize() {
    const { clientWidth: width, clientHeight: height } = this.container
    if (width === 0 || height === 0) return
    this.renderer.setSize(width, height, false)
    this.camera.aspect = width / height
    this.camera.updateProjectionMatrix()
  }

  private readonly frame = (now: number) => {
    if (!this.visible) return
    if (this.tween) {
      // Uçuşta kamera doğrudan yerleştirilir; OrbitControls'ün mesafe sınırları yolu bozmasın diye update çağrılmaz.
      const progress = Math.min(1, (now - this.tween.start) / this.tween.duration)
      const eased = easeInOut(progress)
      this.camera.position.lerpVectors(this.tween.from.position, this.tween.to.position, eased)
      this.controls.target.lerpVectors(this.tween.from.target, this.tween.to.target, eased)
      this.camera.lookAt(this.controls.target)
      if (progress >= 1) {
        this.tween = null
        if (this.seatView) this.lockSeatView()
        this.controls.update()
      }
    } else {
      this.controls.update()
    }
    this.camera.updateMatrixWorld()

    const seconds = now / 1000
    for (const tick of this.ticks) tick(seconds)
    for (const pin of this.pins.children) pin.position.y = (pin.userData.baseY as number) + Math.sin(seconds * 3) * 0.18

    if (this.pointer.dirty && this.pointer.inside) {
      this.pointer.dirty = false
      this.setHovered(this.pick(this.pointer.x, this.pointer.y), this.pointer.x, this.pointer.y)
    }
    this.moveLabels()
    this.renderer.render(this.scene, this.camera)
  }

  private moveLabels() {
    const layout = this.layout
    if (!layout) return
    const { clientWidth: width, clientHeight: height } = this.container
    // Önce ekrana yansıtılır; sonra kameraya yakın etiketten başlayarak yer verilir, öncekinin üstüne binenler gizlenir.
    const candidates: { index: number; x: number; y: number; depth: number }[] = []
    this.labels.forEach((element, index) => {
      const spot = layout.spots[index]
      if (!element || !spot) return
      const point = this.scratch.set(...spot.anchor).project(this.camera)
      const inView = !this.seatView && point.z < 1 && Math.abs(point.x) < 1.1 && Math.abs(point.y) < 1.1
      if (inView) candidates.push({ index, x: (point.x * 0.5 + 0.5) * width, y: (-point.y * 0.5 + 0.5) * height, depth: point.z })
      else element.style.visibility = 'hidden'
    })
    candidates.sort((a, b) => a.depth - b.depth)
    const taken: { left: number; right: number; top: number; bottom: number }[] = []
    for (const { index, x, y } of candidates) {
      const element = this.labels[index]!
      // Etiket x ortada, y altta hizalı; ölçü bir kez okunur (her kare yerleşim zorlamasın diye önbellekten).
      const halfWidth = (this.labelWidths.get(element) ?? (element.offsetWidth || 90)) / 2
      this.labelWidths.set(element, halfWidth * 2)
      const box = { left: x - halfWidth - 4, right: x + halfWidth + 4, top: y - 30, bottom: y + 2 }
      const clear = !taken.some((other) => box.left < other.right && box.right > other.left && box.top < other.bottom && box.bottom > other.top)
      element.style.visibility = clear ? 'visible' : 'hidden'
      if (!clear) continue
      taken.push(box)
      element.style.transform = `translate(${x}px, ${y}px) translate(-50%, -100%)`
    }
  }

  private disposeWorld() {
    if (!this.world) return
    this.world.traverse((object) => {
      const mesh = object as THREE.Mesh
      mesh.geometry?.dispose()
      const material = mesh.material as THREE.Material | THREE.Material[] | undefined
      for (const item of Array.isArray(material) ? material : [material]) {
        ;(item as THREE.MeshBasicMaterial | undefined)?.map?.dispose()
        item?.dispose()
      }
    })
    this.scene.remove(this.world)
    this.world = null
  }
}
