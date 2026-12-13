import type { SectionZone, VenueType } from '../types'

export interface VenueTypeInfo {
  value: VenueType
  label: string
  description: string
  /** Bölümün seçebileceği yönler. */
  zones: SectionZone[]
  /** Yön adları; yoksa `ZONE_LABELS`. */
  zoneLabels?: Partial<Record<SectionZone, string>>
  /** Kat adları, 0'dan başlar; tek kat varsa kat seçimi gösterilmez. */
  levels: string[]
}

const FRONT_ZONES: SectionZone[] = ['Center', 'CenterLeft', 'CenterRight', 'Left', 'Right']

export const VENUE_TYPES: VenueTypeInfo[] = [
  {
    value: 'Hall',
    label: 'Düz salon',
    description: 'Bloklar sahnenin önünde yan yana, arkaya doğru sıralanır.',
    zones: ['Left', 'Center', 'Right'],
    zoneLabels: { Left: 'Sol blok', Center: 'Orta blok', Right: 'Sağ blok' },
    levels: ['Zemin'],
  },
  {
    value: 'Theater',
    label: 'Tiyatro',
    description: 'Hafif kavisli parter, yükselen balkonlar ve yan localar.',
    zones: FRONT_ZONES,
    levels: ['Parter', '1. balkon', '2. balkon'],
  },
  {
    value: 'ConcertHall',
    label: 'Konser salonu',
    description: 'Dikdörtgen salon: parter, yan galeriler ve arka balkon.',
    zones: FRONT_ZONES,
    levels: ['Parter', 'Balkon', 'Üst balkon'],
  },
  {
    value: 'Amphitheater',
    label: 'Açık hava amfisi',
    description: 'Sahneyi yay biçiminde saran, yukarı çıkan basamaklar.',
    zones: FRONT_ZONES,
    levels: ['Alt sıralar', 'Orta sıralar', 'Üst sıralar'],
  },
  {
    value: 'Arena',
    label: 'Arena ve stadyum',
    description: 'Sahne önünde saha; etrafında alt ve üst tribünler.',
    zones: ['Center', 'CenterLeft', 'CenterRight', 'Left', 'Right', 'BehindLeft', 'BehindRight', 'Behind'],
    levels: ['Saha', 'Alt tribün', 'Üst tribün'],
  },
]

export const ZONE_LABELS: Record<SectionZone, string> = {
  Center: 'Sahne karşısı',
  CenterLeft: 'Sol çapraz',
  CenterRight: 'Sağ çapraz',
  Left: 'Sol yan',
  Right: 'Sağ yan',
  BehindLeft: 'Sahne arkası, sol',
  BehindRight: 'Sahne arkası, sağ',
  Behind: 'Sahne arkası',
}

export const venueTypeInfo = (type: VenueType) => VENUE_TYPES.find((info) => info.value === type) ?? VENUE_TYPES[0]

export const zoneLabel = (type: VenueType, zone: SectionZone) => venueTypeInfo(type).zoneLabels?.[zone] ?? ZONE_LABELS[zone]

/** Kat adı; bilinmeyen kat sayıyla anılır. */
export const levelLabel = (type: VenueType, level: number) => venueTypeInfo(type).levels[level] ?? `${level}. kat`
