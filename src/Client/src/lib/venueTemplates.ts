import type { SectionZone, VenueSectionInput, VenueType } from '../types'

const rowName = (index: number, total: number) => (total <= 26 ? String.fromCharCode(65 + index) : String(index + 1))

function section(name: string, zone: SectionZone, level: number, rows: number, seats: (row: number) => number): VenueSectionInput {
  return { name, zone, level, rows: Array.from({ length: rows }, (_, i) => ({ row: rowName(i, rows), seatCount: seats(i) })) }
}

const flat = (count: number) => () => count
const grow = (from: number, step: number) => (row: number) => from + step * row

/** Her mekân tipi için gerçekçi boyutlarda örnek yerleşim; yönetici üzerinden değiştirir. */
export function venueTemplate(type: VenueType): VenueSectionInput[] {
  switch (type) {
    case 'Theater':
      return [
        section('Parter Sol', 'CenterLeft', 0, 16, flat(8)),
        section('Parter Orta', 'Center', 0, 16, flat(12)),
        section('Parter Sağ', 'CenterRight', 0, 16, flat(8)),
        section('Balkon', 'Center', 1, 7, flat(22)),
        section('Sol Loca', 'Left', 1, 3, flat(5)),
        section('Sağ Loca', 'Right', 1, 3, flat(5)),
      ]
    case 'ConcertHall':
      return [
        section('Parter Orta', 'Center', 0, 20, flat(22)),
        section('Parter Sol', 'CenterLeft', 0, 20, flat(7)),
        section('Parter Sağ', 'CenterRight', 0, 20, flat(7)),
        section('Balkon', 'Center', 1, 9, flat(26)),
        section('Sol Galeri', 'Left', 1, 4, flat(10)),
        section('Sağ Galeri', 'Right', 1, 4, flat(10)),
      ]
    case 'Amphitheater':
      return [
        section('Orta Alt', 'Center', 0, 18, grow(24, 2)),
        section('Sol Alt', 'CenterLeft', 0, 18, grow(10, 1)),
        section('Sağ Alt', 'CenterRight', 0, 18, grow(10, 1)),
        section('Sol Yan', 'Left', 0, 14, grow(6, 1)),
        section('Sağ Yan', 'Right', 0, 14, grow(6, 1)),
        section('Üst Teras', 'Center', 1, 8, grow(50, 3)),
      ]
    case 'Arena':
      return [
        section('Saha', 'Center', 0, 14, flat(32)),
        section('Alt Orta', 'Center', 1, 10, flat(28)),
        section('Alt Sol Çapraz', 'CenterLeft', 1, 10, flat(22)),
        section('Alt Sağ Çapraz', 'CenterRight', 1, 10, flat(22)),
        section('Alt Sol', 'Left', 1, 10, flat(30)),
        section('Alt Sağ', 'Right', 1, 10, flat(30)),
        section('Sahne Yanı Sol', 'BehindLeft', 1, 6, flat(14)),
        section('Sahne Yanı Sağ', 'BehindRight', 1, 6, flat(14)),
        section('Üst Orta', 'Center', 2, 8, flat(44)),
        section('Üst Sol', 'Left', 2, 8, flat(40)),
        section('Üst Sağ', 'Right', 2, 8, flat(40)),
      ]
    default:
      return [section('Sol Blok', 'Left', 0, 14, flat(14)), section('Orta Blok', 'Center', 0, 14, flat(16)), section('Sağ Blok', 'Right', 0, 14, flat(14))]
  }
}
