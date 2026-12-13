import { compareRows } from '../lib/rows'
import type { SectionZone, VenueType } from '../types'

// 3D salonun yerleşim hesabı: koltukların, basamakların (teraslar) ve katların yeri. Saf matematik; three.js'e dokunmaz.
//
// Eksenler (metre): sahnenin ön kenarının ortası (0, 0, 0). Sahne -z yönünde uzanır; seyirci +z tarafında oturur ve -z'ye
// bakar. x seyircinin sağı, y yukarı. Açı 0 sahnenin tam karşısıdır (+z); artan açı seyircinin sağına döner.
//
// Bölümler "yay" üzerinde dizilir: her sıra bir odak noktasının çevresinde, sıra arttıkça büyüyen yarıçapta durur. Odak çok
// uzakta olursa sıralar düz (konser salonu), yakınsa kavisli (amfi) olur; arenada üst katlar sahanın etrafını tam saran
// bir halkadır. Aynı kattaki bölümler yön sırasına göre (sol dış → sol çapraz → orta → sağ çapraz → sağ dış) yan yana
// dizilir, aralarına koridor kalır; yay sığmazsa yarıçap büyür.

export type RGB = readonly [number, number, number]
type V3 = [number, number, number]

export interface SceneSeatInput {
  id: string
  number: number
}

export interface SceneRowInput {
  label: string
  seats: SceneSeatInput[]
}

export interface SceneSectionInput {
  id: string
  name: string
  zone: SectionZone
  level: number
  rows: SceneRowInput[]
}

export interface PlacedSeat {
  id: string
  /** Girdideki bölüm dizisinin sırası. */
  section: number
  row: string
  number: number
  x: number
  y: number
  z: number
  /** Koltuğun baktığı yön (y ekseni etrafında; 0 = +z). */
  yaw: number
}

export interface SectionSpot {
  /** Etiketin duracağı yer: bölümün üstü. */
  anchor: V3
  /** Kameranın bakacağı yer: bölümün ortası. */
  center: V3
  /** Bölümü ekrana sığdırmak için gereken açıklığın yarıçapı. */
  radius: number
}

export interface TerraceMesh {
  positions: number[]
  normals: number[]
  colors: number[]
}

/** Salonun dış kabuğu: duvarlar ya da tribün halkasının sınırı. */
export interface Shell {
  kind: 'box' | 'ring'
  halfWidth: number
  zBack: number
  ringZ: number
  ringRadius: number
}

export interface VenueLayout {
  type: VenueType
  seats: PlacedSeat[]
  terrace: TerraceMesh
  spots: SectionSpot[]
  stage: { width: number; depth: number; height: number }
  shell: Shell
  bounds: { center: V3; radius: number }
}

export const STAGES: Record<VenueType, { width: number; depth: number; height: number }> = {
  Hall: { width: 16, depth: 6, height: 0.8 },
  Theater: { width: 17, depth: 11, height: 1.1 },
  ConcertHall: { width: 24, depth: 12, height: 1.4 },
  Amphitheater: { width: 30, depth: 13, height: 1.5 },
  Arena: { width: 26, depth: 12, height: 2.2 },
}

interface Style {
  /** Aynı sıradaki iki koltuğun arası. */
  seatPitch: number
  /** İki sıranın arası. */
  rowPitch: number
  /** Yan yana bloklar arasındaki koridor. */
  aisle: number
  /** Koltukların baktığı noktanın sahnenin arkasındaki uzaklığı: büyüdükçe sıralar daha düz bakar. */
  faceDepth: number
  /** Sahnenin önünden ilk sıraya uzaklık (orkestra çukuru, önlük). */
  firstRow: number
}

const STYLES: Record<VenueType, Style> = {
  Hall: { seatPitch: 0.6, rowPitch: 1, aisle: 2.4, faceDepth: 30, firstRow: 9 },
  Theater: { seatPitch: 0.56, rowPitch: 0.95, aisle: 1.8, faceDepth: 16, firstRow: 8.5 },
  ConcertHall: { seatPitch: 0.58, rowPitch: 1, aisle: 2, faceDepth: 50, firstRow: 9 },
  Amphitheater: { seatPitch: 0.52, rowPitch: 0.85, aisle: 2.2, faceDepth: 0, firstRow: 9 },
  Arena: { seatPitch: 0.5, rowPitch: 0.8, aisle: 2.4, faceDepth: 0, firstRow: 9 },
}

const SEAT_WIDTH = 0.5
const EDGE_PAD = 0.18
const MAX_LEVEL = 2

// Doğrusal renk uzayında: koyu, sıcak betonlar. Bölüm rengi yalnızca sahneye bakan yüze karışır.
const COLOR_TOP: RGB = [0.06, 0.045, 0.035]
const COLOR_SIDE: RGB = [0.025, 0.019, 0.015]
const COLOR_COLUMN: RGB = [0.05, 0.04, 0.034]

const mix = (a: RGB, b: RGB, t: number): RGB => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t]

/** Üçgen ağı biriktirici; yüzler verilen dışa bakış yönüne göre sarılır. */
class MeshBuilder {
  readonly positions: number[] = []
  readonly normals: number[] = []
  readonly colors: number[] = []

  private triangle(a: V3, b: V3, c: V3, n: V3, color: RGB) {
    for (const p of [a, b, c]) {
      this.positions.push(p[0], p[1], p[2])
      this.normals.push(n[0], n[1], n[2])
      this.colors.push(color[0], color[1], color[2])
    }
  }

  quad(a: V3, b: V3, c: V3, d: V3, outward: V3, color: RGB) {
    const u: V3 = [b[0] - a[0], b[1] - a[1], b[2] - a[2]]
    const v: V3 = [c[0] - a[0], c[1] - a[1], c[2] - a[2]]
    let nx = u[1] * v[2] - u[2] * v[1]
    let ny = u[2] * v[0] - u[0] * v[2]
    let nz = u[0] * v[1] - u[1] * v[0]
    const length = Math.hypot(nx, ny, nz) || 1
    nx /= length
    ny /= length
    nz /= length
    if (nx * outward[0] + ny * outward[1] + nz * outward[2] >= 0) {
      this.triangle(a, b, c, [nx, ny, nz], color)
      this.triangle(a, c, d, [nx, ny, nz], color)
    } else {
      this.triangle(a, c, b, [-nx, -ny, -nz], color)
      this.triangle(a, d, c, [-nx, -ny, -nz], color)
    }
  }

  /** Bir odağın çevresindeki yay biçimli basamak: üst yüzey, sahneye bakan yüz, arka yüz ve iki uç. */
  arcStep(fz: number, r0: number, r1: number, a0: number, a1: number, yBottom: number, yTop: number, front: RGB) {
    const segments = Math.max(1, Math.ceil(((a1 - a0) * (r0 + r1)) / 2 / 2.2))
    const at = (r: number, a: number, y: number): V3 => [r * Math.sin(a), y, fz + r * Math.cos(a)]
    for (let i = 0; i < segments; i++) {
      const s = a0 + ((a1 - a0) * i) / segments
      const e = a0 + ((a1 - a0) * (i + 1)) / segments
      const m = (s + e) / 2
      const radial: V3 = [Math.sin(m), 0, Math.cos(m)]
      this.quad(at(r0, s, yTop), at(r1, s, yTop), at(r1, e, yTop), at(r0, e, yTop), [0, 1, 0], COLOR_TOP)
      this.quad(at(r0, s, yBottom), at(r0, e, yBottom), at(r0, e, yTop), at(r0, s, yTop), [-radial[0], 0, -radial[2]], front)
      this.quad(at(r1, s, yBottom), at(r1, e, yBottom), at(r1, e, yTop), at(r1, s, yTop), radial, COLOR_SIDE)
      if (yBottom > 0.05) this.quad(at(r0, s, yBottom), at(r1, s, yBottom), at(r1, e, yBottom), at(r0, e, yBottom), [0, -1, 0], COLOR_SIDE)
    }
    const tangent = (a: number): V3 => [Math.cos(a), 0, -Math.sin(a)]
    const t0 = tangent(a0)
    this.quad(at(r0, a0, yBottom), at(r1, a0, yBottom), at(r1, a0, yTop), at(r0, a0, yTop), [-t0[0], 0, -t0[2]], COLOR_SIDE)
    this.quad(at(r0, a1, yBottom), at(r1, a1, yBottom), at(r1, a1, yTop), at(r0, a1, yTop), tangent(a1), COLOR_SIDE)
  }

  /** Yükseltilmiş plakayı taşıyan kare kolon (yerden `yTop`a). */
  column(x: number, z: number, yTop: number) {
    const h = 0.28
    const p = (dx: number, dz: number, y: number): V3 => [x + dx, y, z + dz]
    this.quad(p(-h, -h, 0), p(h, -h, 0), p(h, -h, yTop), p(-h, -h, yTop), [0, 0, -1], COLOR_COLUMN)
    this.quad(p(-h, h, 0), p(h, h, 0), p(h, h, yTop), p(-h, h, yTop), [0, 0, 1], COLOR_COLUMN)
    this.quad(p(-h, -h, 0), p(-h, h, 0), p(-h, h, yTop), p(-h, -h, yTop), [-1, 0, 0], COLOR_COLUMN)
    this.quad(p(h, -h, 0), p(h, h, 0), p(h, h, yTop), p(h, -h, yTop), [1, 0, 0], COLOR_COLUMN)
  }

  /** Eksenlere hizalı basamak: düz salon sırası (wallSide 0, ön yüz sahneye) ya da yan loca (±1: duvarın yönü, ön yüz odaya). */
  boxStep(cx: number, cz: number, sx: number, sz: number, yBottom: number, yTop: number, front: RGB, wallSide: number) {
    const hx = sx / 2
    const hz = sz / 2
    const p = (x: number, z: number, y: number): V3 => [cx + x, y, cz + z]
    this.quad(p(-hx, -hz, yTop), p(hx, -hz, yTop), p(hx, hz, yTop), p(-hx, hz, yTop), [0, 1, 0], COLOR_TOP)
    if (yBottom > 0.05) this.quad(p(-hx, -hz, yBottom), p(hx, -hz, yBottom), p(hx, hz, yBottom), p(-hx, hz, yBottom), [0, -1, 0], COLOR_SIDE)
    if (wallSide === 0) {
      this.quad(p(-hx, -hz, yBottom), p(hx, -hz, yBottom), p(hx, -hz, yTop), p(-hx, -hz, yTop), [0, 0, -1], front)
      this.quad(p(-hx, hz, yBottom), p(hx, hz, yBottom), p(hx, hz, yTop), p(-hx, hz, yTop), [0, 0, 1], COLOR_SIDE)
      this.quad(p(-hx, -hz, yBottom), p(-hx, hz, yBottom), p(-hx, hz, yTop), p(-hx, -hz, yTop), [-1, 0, 0], COLOR_SIDE)
      this.quad(p(hx, -hz, yBottom), p(hx, hz, yBottom), p(hx, hz, yTop), p(hx, -hz, yTop), [1, 0, 0], COLOR_SIDE)
    } else {
      const inner = -wallSide
      this.quad(p(inner * hx, -hz, yBottom), p(inner * hx, hz, yBottom), p(inner * hx, hz, yTop), p(inner * hx, -hz, yTop), [inner, 0, 0], front)
      this.quad(p(wallSide * hx, -hz, yBottom), p(wallSide * hx, hz, yBottom), p(wallSide * hx, hz, yTop), p(wallSide * hx, -hz, yTop), [wallSide, 0, 0], COLOR_SIDE)
      this.quad(p(-hx, -hz, yBottom), p(hx, -hz, yBottom), p(hx, -hz, yTop), p(-hx, -hz, yTop), [0, 0, -1], COLOR_SIDE)
      this.quad(p(-hx, hz, yBottom), p(hx, hz, yBottom), p(hx, hz, yTop), p(-hx, hz, yTop), [0, 0, 1], COLOR_SIDE)
    }
  }
}

interface Context {
  type: VenueType
  style: Style
  sections: SceneSectionInput[]
  tints: RGB[]
  seats: PlacedSeat[]
  mesh: MeshBuilder
  /** Amfi ve arenada tribün halkasının merkezinin z'si (kabuk için). */
  ringZ: number
}

interface LevelPlan {
  level: number
  /** Yayların odağının z'si. */
  focusZ: number
  /** İlk sıranın yarıçapı. */
  r0: number
  /** İlk sıranın yüksekliği. */
  baseY: number
  /** Her sıranın bir öncekinden ne kadar yüksekte durduğu. */
  rise: number
  /** Bu kattaki bölümlerin kaplayabileceği en geniş açı. */
  maxSpan: number
  rows: number
  depth: number
  /** Basamaklar yere kadar dolu mu (tribün, amfi), yoksa kolonlar üstünde mi duruyor (balkon). */
  solid: boolean
  /** Bölgelerin olması gereken açıları: üst katlar alt katlarla hizalı kalsın. Yoksa bloklar yan yana dizilir. */
  anchors?: Partial<Record<SectionZone, number>>
}

const AMPHITHEATER_ANCHORS: Partial<Record<SectionZone, number>> = { CenterLeft: 0.6, CenterRight: 0.6, Left: 1.2, Right: 1.2 }
const ARENA_ANCHORS: Partial<Record<SectionZone, number>> = {
  CenterLeft: 0.65,
  CenterRight: 0.65,
  Left: 1.3,
  Right: 1.3,
  BehindLeft: 2.1,
  BehindRight: 2.1,
}

const rowWidth = (count: number, style: Style) => (count - 1) * style.seatPitch + SEAT_WIDTH

const heightAt = (plan: LevelPlan, radius: number, style: Style) =>
  plan.baseY + plan.rise * Math.max(0, Math.min((radius - plan.r0) / style.rowPitch, plan.rows - 1))

/** Tiyatro ve konser salonunda yan bölümler yan duvar boyunca localara, kat üstüne konur. */
const hasBoxes = (type: VenueType) => type === 'Theater' || type === 'ConcertHall'

/** Arka bölgeler yalnızca arenada vardır; diğer tiplerde en yakın yana, ortaya katılır. */
function normalizeZone(type: VenueType, zone: SectionZone): SectionZone {
  if (type === 'Arena') return zone
  if (type === 'Hall') return zone === 'CenterLeft' || zone === 'BehindLeft' ? 'Left' : zone === 'CenterRight' || zone === 'BehindRight' ? 'Right' : zone
  if (zone === 'BehindLeft') return 'Left'
  if (zone === 'BehindRight') return 'Right'
  if (zone === 'Behind') return 'Center'
  return zone
}

function prepare(type: VenueType, section: SceneSectionInput): SceneSectionInput {
  return {
    ...section,
    zone: normalizeZone(type, section.zone),
    level: type === 'Hall' ? 0 : Math.max(0, Math.min(MAX_LEVEL, Math.trunc(section.level) || 0)),
    rows: section.rows
      .filter((row) => row.seats.length > 0)
      .map((row) => ({ ...row, seats: [...row.seats].sort((a, b) => a.number - b.number) }))
      .sort((a, b) => compareRows(a.label, b.label)),
  }
}

function addSeat(ctx: Context, section: number, row: string, seat: SceneSeatInput, x: number, y: number, z: number) {
  ctx.seats.push({
    id: seat.id,
    section,
    row,
    number: seat.number,
    x,
    y,
    z,
    yaw: Math.atan2(-x, -(z + ctx.style.faceDepth)),
  })
}

const tintOf = (ctx: Context, section: number): RGB => ctx.tints[section % Math.max(1, ctx.tints.length)] ?? [0.5, 0.5, 0.5]
const frontColor = (ctx: Context, section: number) => mix(COLOR_SIDE, tintOf(ctx, section), 0.4)

// --- Düz salon ---------------------------------------------------------------------------------------------------------

type Column = 'Left' | 'Center' | 'Right'
const COLUMNS: Column[] = ['Left', 'Center', 'Right']

// Bölümler sol, orta ve sağ sütunlara girer; her sütunda sahneden arkaya sıralanır, sütunlar arasında koridor kalır.
function layoutHall(ctx: Context) {
  const { style, mesh } = ctx
  const columns: Record<Column, number[]> = { Left: [], Center: [], Right: [] }
  ctx.sections.forEach((section, si) => columns[section.zone === 'Left' || section.zone === 'Right' ? section.zone : 'Center'].push(si))
  const widthOf = (indices: number[]) =>
    Math.max(0, ...indices.flatMap((si) => ctx.sections[si].rows.map((row) => rowWidth(row.seats.length, style) + 0.4)))
  const width = { Left: widthOf(columns.Left), Center: widthOf(columns.Center), Right: widthOf(columns.Right) }
  const used = COLUMNS.filter((column) => columns[column].length > 0)
  // Orta sütun yoksa sol ve sağ, tek bir koridorun iki yanına oturur; tek sütun varsa ortada durur.
  const middle = width.Center > 0 ? width.Center / 2 + style.aisle : style.aisle / 2
  const centers: Record<Column, number> =
    used.length === 1 ? { Left: 0, Center: 0, Right: 0 } : { Left: -(middle + width.Left / 2), Center: 0, Right: middle + width.Right / 2 }

  for (const column of used) {
    const cx = centers[column]
    let z = style.firstRow
    let y = 0
    for (const si of columns[column]) {
      const front = frontColor(ctx, si)
      for (const row of ctx.sections[si].rows) {
        const count = row.seats.length
        row.seats.forEach((seat, s) => addSeat(ctx, si, row.label, seat, cx + (s - (count - 1) / 2) * style.seatPitch, y, z))
        mesh.boxStep(cx, z, rowWidth(count, style) + 0.4, style.rowPitch, 0, y, front, 0)
        z += style.rowPitch
        y += 0.1
      }
      z += style.aisle
      y += 0.2
    }
  }
}

// --- Katlı salonlar -------------------------------------------------------------------------------------------------------

interface Floor {
  zEnd: number
  halfWidth: number
}

function makePlan(ctx: Context, level: number, rows: number, prev: LevelPlan | undefined, floor: Floor): LevelPlan {
  const { type, style } = ctx
  const depth = rows * style.rowPitch
  if (type === 'Theater' || type === 'ConcertHall') {
    const concert = type === 'ConcertHall'
    if (!prev) {
      const focus = concert ? 120 : 22
      return { level, focusZ: -focus, r0: focus + style.firstRow, baseY: 0, rise: concert ? 0.09 : 0.16, maxSpan: concert ? 0.9 : 2.5, rows, depth, solid: true }
    }
    // Balkon, altındaki katın arka yarısının üstüne biner.
    const r0 = prev.r0 + Math.max(3, (concert ? 0.6 : 0.5) * prev.depth)
    const baseY = Math.max(prev.baseY + 3.2, heightAt(prev, r0, style) + 2.9)
    return { level, focusZ: prev.focusZ, r0, baseY, rise: concert ? 0.4 : 0.42, maxSpan: prev.maxSpan, rows, depth, solid: false }
  }
  if (type === 'Amphitheater') {
    if (!prev) return { level, focusZ: -3, r0: 3 + style.firstRow, baseY: 0.3, rise: 0.32, maxSpan: 3.5, rows, depth, solid: true, anchors: AMPHITHEATER_ANCHORS }
    // Üst sıralar alttakilerin devamıdır; arada dolaşma yolu kalır.
    return {
      level,
      focusZ: prev.focusZ,
      r0: prev.r0 + prev.depth + 4,
      baseY: prev.baseY + prev.rise * prev.rows + 0.5,
      rise: 0.36 + 0.04 * level,
      maxSpan: 3.8,
      rows,
      depth,
      solid: true,
      anchors: AMPHITHEATER_ANCHORS,
    }
  }
  // Arena: 0. kat saha (sahnenin önünde düz), üst katlar sahayı ve sahneyi saran halka.
  if (!prev) return { level, focusZ: -30, r0: 30 + style.firstRow, baseY: 0.05, rise: 0, maxSpan: 1.9, rows, depth, solid: true }
  if (prev.level === 0) {
    const stageDepth = STAGES.Arena.depth
    const centerZ = (floor.zEnd - stageDepth) / 2
    const reach = Math.max(
      22,
      Math.hypot(STAGES.Arena.width / 2, centerZ + stageDepth),
      Math.hypot(floor.halfWidth, floor.zEnd - centerZ),
    )
    return { level, focusZ: centerZ, r0: reach + 3, baseY: 1, rise: 0.5, maxSpan: 2 * Math.PI - 0.35, rows, depth, solid: true, anchors: ARENA_ANCHORS }
  }
  const r0 = prev.r0 + Math.max(3, 0.55 * prev.depth)
  return {
    level,
    focusZ: prev.focusZ,
    r0,
    baseY: Math.max(prev.baseY + 3.5, heightAt(prev, r0, style) + 3),
    rise: 0.52,
    maxSpan: 2 * Math.PI - 0.35,
    rows,
    depth,
    solid: false,
    anchors: ARENA_ANCHORS,
  }
}

interface Item {
  index: number
  zone: SectionZone
  half: number
}

const LEFT_ORDER: SectionZone[] = ['CenterLeft', 'Left', 'BehindLeft']
const RIGHT_ORDER: SectionZone[] = ['CenterRight', 'Right', 'BehindRight']

/**
 * Blokları orta etrafında dizer: orta ortada, sol ve sağ kollar dışa doğru, arka bölge tam karşıda. `anchors` verilirse
 * her bölge o açıya yerleşir (üst katlar alttakilerin hizasında durur), sığmayan bölge dışa itilir; verilmezse bloklar
 * aralarında yalnızca koridor bırakarak yan yana dizilir.
 */
function pack(items: Item[], gap: number, anchors?: Partial<Record<SectionZone, number>>) {
  const angles = new Map<number, number>()
  const inZone = (zone: SectionZone) => items.filter((item) => item.zone === zone)
  const widthOf = (list: Item[]) => list.reduce((sum, item) => sum + 2 * item.half, 0) + gap * Math.max(0, list.length - 1)

  const middle = inZone('Center')
  const middleWidth = widthOf(middle)
  let cursor = -middleWidth / 2
  for (const item of middle) {
    angles.set(item.index, cursor + item.half)
    cursor += 2 * item.half + gap
  }

  // sign -1: sol kol, +1: sağ kol. Gruplar içten dışa dizilir; edge en dış kenarın açısıdır (işaretli).
  const sweep = (order: SectionZone[], sign: -1 | 1) => {
    let edge = sign * (middle.length > 0 ? middleWidth / 2 : 0)
    let first = middle.length === 0
    for (const zone of order) {
      const group = inZone(zone)
      if (group.length === 0) continue
      const width = widthOf(group)
      const nearest = Math.abs(edge) + (first ? gap / 2 : gap) + width / 2
      const center = Math.max(Math.abs(anchors?.[zone] ?? 0), nearest)
      let start = sign * (center - width / 2)
      for (const item of group) {
        angles.set(item.index, start + sign * item.half)
        start += sign * (2 * item.half + gap)
      }
      edge = sign * (center + width / 2)
      first = false
    }
    return edge
  }
  const leftEdge = sweep(LEFT_ORDER, -1)
  const rightEdge = sweep(RIGHT_ORDER, 1)

  const behind = inZone('Behind')
  const behindWidth = widthOf(behind)
  let behindCursor = Math.PI - behindWidth / 2
  for (const item of behind) {
    angles.set(item.index, behindCursor + item.half)
    behindCursor += 2 * item.half + gap
  }

  return { angles, required: rightEdge - leftEdge + (behind.length > 0 ? behindWidth + 2 * gap : 0) }
}

function placeFan(ctx: Context, plan: LevelPlan, indices: number[]) {
  const { style, sections, mesh } = ctx
  const halfOf = (index: number, r0: number) =>
    sections[index].rows.reduce(
      (half, row, r) => Math.max(half, (rowWidth(row.seats.length, style) / 2 + EDGE_PAD) / (r0 + r * style.rowPitch)),
      0,
    )

  // Bloklar sığmıyorsa yarıçap büyütülür; açılar yarıçapla ters orantılı olduğundan birkaç adımda oturur.
  let packed = pack([], 0)
  for (let attempt = 0; ; attempt++) {
    const gap = style.aisle / (plan.r0 + plan.depth / 2)
    packed = pack(
      indices.map((index) => ({ index, zone: sections[index].zone, half: halfOf(index, plan.r0) })),
      gap,
      plan.anchors,
    )
    if (packed.required <= plan.maxSpan || attempt >= 7) break
    plan.r0 *= Math.min(1.5, (packed.required / plan.maxSpan) * 1.02)
  }

  for (const index of indices) {
    const section = sections[index]
    const center = packed.angles.get(index) ?? 0
    const front = frontColor(ctx, index)
    section.rows.forEach((row, r) => {
      const radius = plan.r0 + r * style.rowPitch
      const y = plan.baseY + r * plan.rise
      const count = row.seats.length
      row.seats.forEach((seat, s) => {
        const angle = center + ((s - (count - 1) / 2) * style.seatPitch) / radius
        addSeat(ctx, index, row.label, seat, radius * Math.sin(angle), y, plan.focusZ + radius * Math.cos(angle))
      })
      const half = (rowWidth(count, style) / 2 + EDGE_PAD) / radius
      const bottom = plan.solid ? 0 : y - 0.6
      mesh.arcStep(plan.focusZ, radius - style.rowPitch / 2, radius + style.rowPitch / 2, center - half, center + half, bottom, y, front)
      // Balkonu taşıyan kolonlar: ilk ve son sıranın kenarında, yaklaşık 5 m arayla.
      if (!plan.solid && (r === 0 || r === section.rows.length - 1)) {
        const edge = r === 0 ? radius - style.rowPitch / 2 - 0.35 : radius + style.rowPitch / 2 + 0.35
        const columns = Math.max(2, Math.ceil((2 * half * edge) / 5))
        for (let c = 0; c < columns; c++) {
          const angle = center - half + (2 * half * c) / (columns - 1)
          mesh.column(edge * Math.sin(angle), plan.focusZ + edge * Math.cos(angle), bottom)
        }
      }
    })
  }
}

/** Yan localar: yan duvar boyunca, sahneye yakın uçtan başlayıp geriye doğru dizilir; sıralar duvara doğru yükselir. */
function placeBoxes(ctx: Context, plan: LevelPlan, indices: number[], wallX: number) {
  const { sections, mesh } = ctx
  const boxPitch = 0.62
  for (const side of [-1, 1]) {
    let z = 4
    for (const index of indices.filter((i) => (sections[i].zone === 'Left' ? -1 : 1) === side)) {
      const section = sections[index]
      const length = Math.max(...section.rows.map((row) => row.seats.length)) * boxPitch
      const front = frontColor(ctx, index)
      const rows = section.rows.length
      section.rows.forEach((row, r) => {
        const x = side * (wallX - 1 - (rows - 1 - r) * 0.95)
        const y = plan.baseY + r * 0.34
        const count = row.seats.length
        row.seats.forEach((seat, s) => addSeat(ctx, index, row.label, seat, x, y, z + length / 2 + (s - (count - 1) / 2) * boxPitch))
        mesh.boxStep(x, z + length / 2, 0.95, length + 0.3, y - 0.55, y, front, side)
      })
      z += length + 1.4
    }
  }
}

function layoutTiered(ctx: Context) {
  const { type, sections } = ctx
  const fan: number[][] = [[], [], []]
  const boxes: number[][] = [[], [], []]
  sections.forEach((section, index) => {
    const wall = hasBoxes(type) && section.level > 0 && (section.zone === 'Left' || section.zone === 'Right')
    ;(wall ? boxes : fan)[section.level].push(index)
  })
  const top = Math.max(0, ...sections.map((section) => section.level))

  const plans: LevelPlan[] = []
  let floor: Floor = { zEnd: 24, halfWidth: 12 }
  for (let level = 0; level <= top; level++) {
    const rows = fan[level].length > 0 ? Math.max(...fan[level].map((index) => sections[index].rows.length)) : 8
    const plan = makePlan(ctx, level, rows, plans[level - 1], floor)
    if (fan[level].length > 0) placeFan(ctx, plan, fan[level])
    plans.push(plan)
    if (level === 0 && ctx.seats.length > 0) {
      floor = {
        zEnd: Math.max(...ctx.seats.map((seat) => seat.z)) + 1.5,
        halfWidth: Math.max(...ctx.seats.map((seat) => Math.abs(seat.x))) + 1.5,
      }
    }
  }

  ctx.ringZ = type === 'Arena' ? (plans[1]?.focusZ ?? 12) : plans[0].focusZ
  if (hasBoxes(type)) {
    const wallX = Math.max(11, Math.max(0, ...ctx.seats.map((seat) => Math.abs(seat.x))) + 2.5)
    for (let level = 1; level <= top; level++) if (boxes[level].length > 0) placeBoxes(ctx, plans[level], boxes[level], wallX)
  }
}

// --- Sonuç ---------------------------------------------------------------------------------------------------------------------

function shellOf(ctx: Context): Shell {
  const { type, seats } = ctx
  const reach = (list: PlacedSeat[], center: number) => Math.max(0, ...list.map((seat) => Math.hypot(seat.x, seat.z - center)))
  const zBack = Math.max(0, ...seats.map((seat) => seat.z)) + 3
  const halfWidth = Math.max(11, Math.max(0, ...seats.map((seat) => Math.abs(seat.x))) + 2.5)
  if (type === 'Amphitheater') return { kind: 'ring', halfWidth, zBack, ringZ: ctx.ringZ, ringRadius: reach(seats, ctx.ringZ) + 3 }
  if (type === 'Arena') {
    // Halka üst katların odağında; yarıçap, o katlardaki en uzak koltuğa göre (kat yoksa tüm koltuklara göre).
    const upper = seats.filter((seat) => ctx.sections[seat.section].level > 0)
    return { kind: 'ring', halfWidth, zBack, ringZ: ctx.ringZ, ringRadius: reach(upper.length > 0 ? upper : seats, ctx.ringZ) + 2.5 }
  }
  return { kind: 'box', halfWidth, zBack, ringZ: 0, ringRadius: 0 }
}

function spotsOf(ctx: Context): SectionSpot[] {
  const grouped = ctx.sections.map(() => [] as PlacedSeat[])
  for (const seat of ctx.seats) grouped[seat.section].push(seat)
  return grouped.map((list) => {
    if (list.length === 0) return { anchor: [0, 3, 12], center: [0, 0, 12], radius: 10 }
    const cx = list.reduce((sum, seat) => sum + seat.x, 0) / list.length
    const cy = list.reduce((sum, seat) => sum + seat.y, 0) / list.length
    const cz = list.reduce((sum, seat) => sum + seat.z, 0) / list.length
    const top = Math.max(...list.map((seat) => seat.y))
    const radius = Math.max(...list.map((seat) => Math.hypot(seat.x - cx, seat.z - cz))) + 4
    return { anchor: [cx, top + 2.6, cz], center: [cx, cy, cz], radius: Math.max(8, radius) }
  })
}

/** `tints` bölümlerin renkleri (sırayla); basamakların ön yüzü bu renge boyanır. */
export function layoutVenue(type: VenueType, input: SceneSectionInput[], tints: RGB[]): VenueLayout {
  const ctx: Context = {
    type,
    style: STYLES[type],
    sections: input.map((section) => prepare(type, section)),
    tints,
    seats: [],
    mesh: new MeshBuilder(),
    ringZ: 0,
  }
  if (type === 'Hall') layoutHall(ctx)
  else layoutTiered(ctx)

  const stage = STAGES[type]
  const xs = ctx.seats.map((seat) => seat.x)
  const zs = ctx.seats.map((seat) => seat.z)
  const minX = Math.min(-stage.width / 2, ...xs)
  const maxX = Math.max(stage.width / 2, ...xs)
  const minZ = Math.min(-stage.depth, ...zs)
  const maxZ = Math.max(0, ...zs)
  const maxY = Math.max(stage.height + 6, ...ctx.seats.map((seat) => seat.y + 2))
  const center: V3 = [(minX + maxX) / 2, maxY / 3, (minZ + maxZ) / 2]

  return {
    type,
    seats: ctx.seats,
    terrace: { positions: ctx.mesh.positions, normals: ctx.mesh.normals, colors: ctx.mesh.colors },
    spots: spotsOf(ctx),
    stage,
    shell: shellOf(ctx),
    bounds: { center, radius: Math.hypot(maxX - minX, maxZ - minZ, maxY) / 2 },
  }
}
