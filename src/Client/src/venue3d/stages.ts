import * as THREE from 'three'
import type { VenueLayout } from './layout'

// Sahnenin kendisi ve salonun kabuğu: her mekân tipinin kendine göre bir görünümü var. Hepsi koddan üretilir (doku ya da
// model dosyası yok). Işık huzmeleri ve LED duvarlar `tick` ile canlanır.

export type Tick = (seconds: number) => void

export interface Built {
  group: THREE.Group
  ticks: Tick[]
}

const ACCENT = 0xff5a1f

const standard = (color: number, params: THREE.MeshStandardMaterialParameters = {}) =>
  new THREE.MeshStandardMaterial({ color, roughness: 0.7, metalness: 0.05, ...params })

const basic = (color: number, opacity = 1) =>
  new THREE.MeshBasicMaterial({ color, transparent: opacity < 1, opacity, depthWrite: opacity >= 1 })

function box(parent: THREE.Object3D, size: [number, number, number], position: [number, number, number], material: THREE.Material) {
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(...size), material)
  mesh.position.set(...position)
  parent.add(mesh)
  return mesh
}

function cylinder(parent: THREE.Object3D, radius: number, height: number, position: [number, number, number], material: THREE.Material, segments = 16) {
  const mesh = new THREE.Mesh(new THREE.CylinderGeometry(radius, radius, height, segments), material)
  mesh.position.set(...position)
  parent.add(mesh)
  return mesh
}

/** Tepeden aşağı inen ışık huzmesi: tepe noktası `from`, tabanı `to` çevresinde; yavaşça sallanır. */
function beam(built: Built, from: THREE.Vector3, to: THREE.Vector3, color: number, radius: number, phase: number) {
  const length = from.distanceTo(to)
  const geometry = new THREE.ConeGeometry(radius, length, 24, 1, true)
  geometry.translate(0, -length / 2, 0)
  const material = new THREE.MeshBasicMaterial({
    color,
    transparent: true,
    opacity: 0.1,
    blending: THREE.AdditiveBlending,
    depthWrite: false,
    side: THREE.DoubleSide,
  })
  const pivot = new THREE.Group()
  pivot.position.copy(from)
  pivot.add(new THREE.Mesh(geometry, material))
  const base = new THREE.Quaternion().setFromUnitVectors(new THREE.Vector3(0, -1, 0), to.clone().sub(from).normalize())
  const sway = new THREE.Quaternion()
  const euler = new THREE.Euler()
  built.group.add(pivot)
  built.ticks.push((t) => {
    euler.set(Math.sin(t * 0.7 + phase) * 0.09, 0, Math.cos(t * 0.9 + phase * 1.3) * 0.12)
    pivot.quaternion.copy(base).multiply(sway.setFromEuler(euler))
  })
}

/** Sahnenin üstündeki projektör gövdesi (huzmenin çıktığı yer). */
function lamp(parent: THREE.Object3D, position: THREE.Vector3, color: number) {
  const body = new THREE.Mesh(new THREE.CylinderGeometry(0.28, 0.4, 0.7, 12), standard(0x15110e, { metalness: 0.6 }))
  body.position.copy(position)
  parent.add(body)
  const lens = new THREE.Mesh(new THREE.CircleGeometry(0.32, 16), basic(color))
  lens.rotation.x = Math.PI / 2
  lens.position.copy(position).add(new THREE.Vector3(0, -0.36, 0))
  parent.add(lens)
}

/** Yan yana dikey kıvrımlardan oluşan perde; `y0` alt kenarın yüksekliği. */
function curtain(parent: THREE.Object3D, x0: number, x1: number, y0: number, height: number, z: number, color: number) {
  const folds = Math.max(3, Math.round(Math.abs(x1 - x0) / 0.45))
  const width = Math.abs(x1 - x0) / folds
  for (let i = 0; i < folds; i++) {
    const shade = i % 2 === 0 ? color : new THREE.Color(color).multiplyScalar(0.72).getHex()
    box(parent, [width * 0.98, height, 0.22], [Math.min(x0, x1) + width * (i + 0.5), y0 + height / 2, z + (i % 2 === 0 ? 0.08 : -0.08)], standard(shade, { roughness: 0.95 }))
  }
}

/** LED duvar için degrade doku: canlı, yavaş kayan renkler. */
function ledTexture(stops: string[]) {
  const canvas = document.createElement('canvas')
  canvas.width = 256
  canvas.height = 128
  const context = canvas.getContext('2d')!
  const gradient = context.createLinearGradient(0, 0, 256, 128)
  stops.forEach((color, i) => gradient.addColorStop(i / (stops.length - 1), color))
  context.fillStyle = gradient
  context.fillRect(0, 0, 256, 128)
  context.globalAlpha = 0.12
  context.fillStyle = '#000'
  for (let x = 0; x < 256; x += 4) context.fillRect(x, 0, 1, 128)
  for (let y = 0; y < 128; y += 4) context.fillRect(0, y, 256, 1)
  const texture = new THREE.CanvasTexture(canvas)
  texture.colorSpace = THREE.SRGBColorSpace
  texture.wrapS = THREE.RepeatWrapping
  return texture
}

// --- Sahneler ----------------------------------------------------------------------------------------------------------------

function theaterStage(built: Built, width: number, depth: number, height: number) {
  const { group } = built
  const gold = standard(0xc8923a, { metalness: 0.65, roughness: 0.35 })
  // Sahne çerçevesi: iki sütun, üstte kemer kirişi ve valans.
  for (const side of [-1, 1]) {
    box(group, [1.1, 10.5, 1.1], [side * (width / 2 + 0.9), 5.25, 0.2], standard(0x2d201a))
    box(group, [0.3, 10.5, 1.3], [side * (width / 2 + 0.25), 5.25, 0.2], gold)
  }
  box(group, [width + 3.6, 1.7, 1.2], [0, 10.5, 0.2], standard(0x2d201a))
  box(group, [width + 2, 0.28, 1.4], [0, 9.55, 0.25], gold)
  curtain(group, -width / 2 - 0.2, width / 2 + 0.2, 8, 1.7, -0.1, 0x7a1424)
  // Yanlara toplanmış perdeler ve arka fon.
  curtain(group, -width / 2, -width / 2 + 3.4, 0, 8.6, -0.7, 0x8b1a2c)
  curtain(group, width / 2 - 3.4, width / 2, 0, 8.6, -0.7, 0x8b1a2c)
  box(group, [width, 9, 0.3], [0, height + 4.5, -depth + 0.2], standard(0x151a33, { roughness: 1 }))
  // Önlük ve orkestra çukuru.
  box(group, [width + 4, 0.3, 4.6], [0, 0.1, 3.6], standard(0x120d0a))
  box(group, [width + 4, 0.7, 0.12], [0, 0.55, 1.2], gold)
}

function concertStage(built: Built, width: number, depth: number, height: number) {
  const { group } = built
  const wood = standard(0x8a6240, { roughness: 0.55 })
  // Akustik kabuk: sahneyi saran yay biçimli ahşap çıtalar.
  const slats = 17
  for (let i = 0; i < slats; i++) {
    const a = ((i / (slats - 1)) - 0.5) * 2.1
    const x = Math.sin(a) * (width / 2 + 2)
    const z = -depth + 1 + (1 - Math.cos(a)) * 5
    const slat = box(group, [1.5, 10 + (1 - Math.abs(a) / 1.05) * 2, 0.35], [x, height + 5.5, z], wood)
    slat.rotation.y = -a * 0.9
  }
  // Org borusu: farklı boylarda parlak silindirler.
  const pipes = 23
  for (let i = 0; i < pipes; i++) {
    const h = 4 + Math.abs(Math.sin(i * 0.75)) * 5.5 + (i % 5 === 0 ? 1.5 : 0)
    cylinder(group, 0.27, h, [(i - (pipes - 1) / 2) * 0.62, height + h / 2 + 1, -depth + 2.2], standard(0xd6b36a, { metalness: 0.85, roughness: 0.25 }), 12)
  }
  box(group, [pipes * 0.62 + 1.2, 1, 1.2], [0, height + 0.5, -depth + 2.2], standard(0x2d201a))
  // Tavandan sarkan yansıtıcı paneller.
  for (let i = 0; i < 5; i++) {
    const panel = box(group, [6.5, 0.22, 5], [(i - 2) * 6.2, 13.2 + (i % 2) * 0.8, -depth / 2 + 1.5], standard(0xe9dcc9, { roughness: 0.4 }))
    panel.rotation.x = 0.28
    panel.rotation.z = (i - 2) * 0.04
  }
}

function amphitheaterStage(built: Built, width: number, depth: number, height: number) {
  const { group } = built
  // Yarım küre biçimli kabuk (orkestra kabuğu): sahnenin arkasını ve üstünü sarar, seyirciye açıktır.
  const radius = width / 2 + 1
  const dome = new THREE.Group()
  dome.position.set(0, height, -depth / 2 - 0.5)
  dome.scale.set(1, 0.85, 0.95)
  group.add(dome)
  dome.add(
    new THREE.Mesh(
      new THREE.SphereGeometry(radius, 56, 28, Math.PI, Math.PI, 0, Math.PI / 2),
      standard(0xcdbba3, { roughness: 0.85, side: THREE.DoubleSide }),
    ),
  )
  // Nervürler: yerden tepeye çıkan çeyrek daireler, kabuğun arka yarısına yayılır.
  for (let i = 0; i <= 6; i++) {
    const rib = new THREE.Mesh(new THREE.TorusGeometry(radius * 1.004, 0.16, 8, 48, Math.PI / 2), standard(0x8b7a66))
    rib.rotation.y = (i / 6) * Math.PI
    dome.add(rib)
  }
  // İç aydınlatma: kabuğun içi sıcak bir ışıkla parlar.
  const inner = new THREE.PointLight(0xffb36b, 900, 60, 2)
  inner.position.set(0, height + 6, -depth / 2 + 2)
  group.add(inner)
  // Yanlarda ışık ve hoparlör kuleleri.
  for (const side of [-1, 1]) {
    box(group, [1.2, 14, 1.2], [side * (width / 2 + 4.5), 7, -1], standard(0x211915, { metalness: 0.5 }))
    box(group, [2.6, 1.6, 0.8], [side * (width / 2 + 4.5), 12.5, 0], standard(0x0e0b09))
  }
}

function arenaStage(built: Built, width: number, depth: number, height: number) {
  const { group, ticks } = built
  const wall = new THREE.Mesh(
    new THREE.PlaneGeometry(width - 1.5, 10.5),
    new THREE.MeshBasicMaterial({ map: ledTexture(['#ff3d81', '#7c3aed', '#22d3ee', '#ff5a1f']), toneMapped: false }),
  )
  wall.position.set(0, height + 6.2, -depth + 0.5)
  group.add(wall)
  const texture = (wall.material as THREE.MeshBasicMaterial).map!
  ticks.push((t) => {
    texture.offset.x = (t * 0.03) % 1
  })
  // Yan ekranlar.
  for (const side of [-1, 1]) {
    const screen = new THREE.Mesh(
      new THREE.PlaneGeometry(6, 9),
      new THREE.MeshBasicMaterial({ map: ledTexture(['#22d3ee', '#7c3aed', '#ff3d81']), toneMapped: false }),
    )
    screen.position.set(side * (width / 2 + 5), height + 6, -depth / 2)
    screen.rotation.y = -side * 0.5
    group.add(screen)
  }
  // Truss: iki dikme ve üst kiriş; üstünde projektörler.
  const metal = standard(0x25201d, { metalness: 0.75, roughness: 0.4 })
  for (const side of [-1, 1]) box(group, [0.7, 15, 0.7], [side * (width / 2 + 0.2), height + 7.5, -1], metal)
  box(group, [width + 1.6, 0.7, 0.7], [0, height + 15, -1], metal)
  box(group, [width + 1.6, 0.7, 0.7], [0, height + 12.8, -3], metal)
  // Yürüyüş yolu: sahneden sahaya uzanan çıkıntı.
  box(group, [3.2, height - 0.15, 15], [0, (height - 0.15) / 2, 7.5], standard(0x15110e))
  box(group, [9, height - 0.15, 3.2], [0, (height - 0.15) / 2, 15.2], standard(0x15110e))
  box(group, [3.2, 0.06, 15], [0, height - 0.1, 7.5], basic(ACCENT, 0.9))
}

function hallStage(built: Built, width: number, depth: number, height: number) {
  const { group } = built
  box(group, [width, 6, 0.25], [0, height + 3, -depth + 0.4], standard(0x2c2a4a, { roughness: 1 }))
  box(group, [width * 0.55, 1.1, 0.28], [0, height + 4.4, -depth + 0.6], basic(ACCENT))
}

/** Sahnenin üstündeki projektörler ve huzmeler. */
function rig(built: Built, layout: VenueLayout) {
  const { stage, type } = layout
  const rigHeight = type === 'Arena' ? stage.height + 15 : type === 'Theater' ? 11 : type === 'Hall' ? 8 : stage.height + 13
  const colors = type === 'Arena' ? [0xff3d81, 0x22d3ee, 0xa78bfa, 0xff5a1f] : type === 'Amphitheater' ? [0xffd9a0, 0xffb36b, 0xffd9a0] : [0xffd9a0, 0xff9f5a, 0xffe7c2]
  const count = type === 'Hall' ? 3 : type === 'Arena' ? 8 : 5
  for (let i = 0; i < count; i++) {
    const x = (i / (count - 1) - 0.5) * (stage.width - 3)
    const from = new THREE.Vector3(x, rigHeight, -stage.depth * 0.35)
    const to = new THREE.Vector3(x * 0.55, stage.height, -stage.depth * 0.45 + (i % 2) * 2.2)
    const color = colors[i % colors.length]
    lamp(built.group, from, color)
    beam(built, from, to, color, stage.width * 0.07 + 0.9, i * 1.7)
  }
}

/** Sahne platformu, tipine özgü dekor ve ışıklar. */
export function buildStage(layout: VenueLayout): Built {
  const built: Built = { group: new THREE.Group(), ticks: [] }
  const { width, depth, height } = layout.stage
  const woody = layout.type === 'Theater' || layout.type === 'ConcertHall'
  box(built.group, [width, height, depth], [0, height / 2, -depth / 2], standard(layout.type === 'Arena' ? 0x14110f : woody ? 0x6b4a32 : layout.type === 'Amphitheater' ? 0x9c8b78 : 0x4a3a30, { roughness: 0.6 }))
  box(built.group, [width, 0.08, 0.12], [0, height + 0.02, 0.04], basic(ACCENT))
  switch (layout.type) {
    case 'Theater':
      theaterStage(built, width, depth, height)
      break
    case 'ConcertHall':
      concertStage(built, width, depth, height)
      break
    case 'Amphitheater':
      amphitheaterStage(built, width, depth, height)
      break
    case 'Arena':
      arenaStage(built, width, depth, height)
      break
    default:
      hallStage(built, width, depth, height)
  }
  rig(built, layout)
  return built
}

// --- Kabuk: zemin, duvarlar, çevre ---------------------------------------------------------------------------------------

const GLASS = { transparent: true, opacity: 0.16, side: THREE.DoubleSide, depthWrite: false } as const

function glowRing(parent: THREE.Object3D, radius: number, center: [number, number, number], width = 0.35) {
  const ring = new THREE.Mesh(new THREE.RingGeometry(radius - width, radius, 160), basic(ACCENT, 0.85))
  ring.rotation.x = -Math.PI / 2
  ring.position.set(...center)
  parent.add(ring)
}

function outline(parent: THREE.Object3D, halfWidth: number, front: number, back: number) {
  const points = [
    [-halfWidth, front],
    [halfWidth, front],
    [halfWidth, back],
    [-halfWidth, back],
    [-halfWidth, front],
  ].map(([x, z]) => new THREE.Vector3(x, 0.03, z))
  parent.add(new THREE.Line(new THREE.BufferGeometry().setFromPoints(points), new THREE.LineBasicMaterial({ color: ACCENT })))
}

function trees(parent: THREE.Object3D, radius: number, centerZ: number) {
  const count = 90
  const trunk = new THREE.InstancedMesh(new THREE.CylinderGeometry(0.25, 0.35, 2.4, 6), standard(0x2a1c14), count)
  const crown = new THREE.InstancedMesh(new THREE.ConeGeometry(2.1, 6.5, 8), standard(0x123524, { roughness: 1 }), count)
  const matrix = new THREE.Matrix4()
  for (let i = 0; i < count; i++) {
    const angle = (i / count) * Math.PI * 2 + Math.sin(i * 12.9898) * 0.05
    const distance = radius + 6 + ((Math.sin(i * 78.233) + 1) / 2) * 16
    const scale = 0.8 + ((Math.sin(i * 39.346) + 1) / 2) * 0.9
    const x = Math.sin(angle) * distance
    const z = centerZ + Math.cos(angle) * distance
    matrix.compose(new THREE.Vector3(x, 1.2 * scale, z), new THREE.Quaternion(), new THREE.Vector3(scale, scale, scale))
    trunk.setMatrixAt(i, matrix)
    matrix.compose(new THREE.Vector3(x, (2.4 + 3.2) * scale, z), new THREE.Quaternion(), new THREE.Vector3(scale, scale, scale))
    crown.setMatrixAt(i, matrix)
  }
  parent.add(trunk, crown)
}

function stars(parent: THREE.Object3D) {
  const count = 700
  const positions = new Float32Array(count * 3)
  for (let i = 0; i < count; i++) {
    const a = Math.random() * Math.PI * 2
    const b = Math.acos(0.15 + Math.random() * 0.85)
    positions.set([Math.sin(b) * Math.cos(a) * 520, Math.cos(b) * 520, Math.sin(b) * Math.sin(a) * 520], i * 3)
  }
  const geometry = new THREE.BufferGeometry()
  geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3))
  parent.add(new THREE.Points(geometry, new THREE.PointsMaterial({ color: 0xfff3dd, size: 1.8, sizeAttenuation: false, transparent: true, opacity: 0.75, fog: false })))
  const moon = new THREE.Mesh(new THREE.SphereGeometry(14, 24, 24), new THREE.MeshBasicMaterial({ color: 0xfff1d6, fog: false }))
  moon.position.set(-260, 300, -380)
  parent.add(moon)
}

/** Zemin, duvarlar ve çevre. Cam gibi saydam duvarlar salonu bir maket gibi gösterir; üstten ve dışarıdan görünür. */
export function buildShell(layout: VenueLayout): Built {
  const built: Built = { group: new THREE.Group(), ticks: [] }
  const { group } = built
  const { shell, stage, type } = layout
  const maxY = Math.max(stage.height + 12, ...layout.seats.map((seat) => seat.y + 4))

  if (shell.kind === 'box') {
    const halfWidth = shell.halfWidth
    const length = shell.zBack + stage.depth + 6
    const centerZ = (shell.zBack - stage.depth) / 2
    box(group, [halfWidth * 2 + 6, 0.5, length + 6], [0, -0.26, centerZ], standard(type === 'Hall' ? 0x1b1411 : 0x24170f, { roughness: 0.9 }))
    outline(group, halfWidth, -stage.depth - 2, shell.zBack)
    const glass = new THREE.MeshStandardMaterial({ color: 0x3a2a20, ...GLASS })
    for (const side of [-1, 1]) box(group, [0.4, maxY, length - 2], [side * (halfWidth + 0.4), maxY / 2, centerZ], glass)
    box(group, [halfWidth * 2 + 1.2, maxY, 0.4], [0, maxY / 2, shell.zBack + 0.5], glass)
    if (type !== 'Hall') {
      // Parter koridorunun halısı.
      box(group, [2.2, 0.04, shell.zBack - 6], [0, 0.02, (shell.zBack + 6) / 2], basic(0x4a0f1c, 0.55))
    }
  } else {
    const radius = shell.ringRadius
    const centerZ = shell.ringZ
    const floorColor = type === 'Arena' ? 0x2a2420 : 0x14281c
    const floor = new THREE.Mesh(new THREE.CircleGeometry(radius + (type === 'Arena' ? 4 : 30), 96), standard(floorColor, { roughness: 1 }))
    floor.rotation.x = -Math.PI / 2
    floor.position.set(0, -0.02, centerZ)
    group.add(floor)
    glowRing(group, radius + 0.6, [0, 0.03, centerZ])
    if (type === 'Arena') {
      const wallHeight = maxY + 2
      const wall = new THREE.Mesh(new THREE.CylinderGeometry(radius + 2, radius + 2, wallHeight, 96, 1, true), new THREE.MeshStandardMaterial({ color: 0x2c1f18, ...GLASS }))
      wall.position.set(0, wallHeight / 2, centerZ)
      group.add(wall)
      // Çatı halkası: ince bir kiriş ve üzerinde ışık noktaları.
      const roof = new THREE.Mesh(new THREE.TorusGeometry(radius + 1.5, 0.45, 8, 120), standard(0x25201d, { metalness: 0.7, roughness: 0.4 }))
      roof.rotation.x = Math.PI / 2
      roof.position.set(0, wallHeight, centerZ)
      group.add(roof)
      // Sahanın zemin çizgileri.
      const grid = new THREE.GridHelper(radius * 2, Math.round(radius / 2), 0x5a4a3d, 0x3a2e26)
      grid.position.set(0, 0.015, centerZ)
      ;(grid.material as THREE.Material).transparent = true
      ;(grid.material as THREE.Material).opacity = 0.35
      group.add(grid)
    } else {
      // Açık hava: ağaçlar, yıldızlı gök, dolunay.
      trees(group, radius, centerZ)
      stars(group)
    }
  }
  return built
}
