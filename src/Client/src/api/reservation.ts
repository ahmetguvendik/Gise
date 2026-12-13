import type { SeatMap } from '../types'
import { request } from './http'

export const reservationApi = {
  // Herkese açık. Stok henüz kurulmadıysa (etkinlik yeni yayınlandı) 404 STOCK_NOT_FOUND döner. Sunucu haritayı kısa süre
  // (~1 sn) önbellekte tutar; fresh: bu istekten sonra kurulmuş harita istenir. Canlı kanala abone olduktan sonraki
  // yenileme bunu ister: abonelikten önceki değişiklikler kanaldan gelmez, haritada olmalıdır.
  seats: (eventId: string, { fresh = false } = {}) =>
    request<SeatMap>(`/api/reservation/events/${eventId}/seats`, { noCache: fresh }),
}
