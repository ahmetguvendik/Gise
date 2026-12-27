import type { SalesQueueStatus, SeatMap } from '../types'
import { request } from './http'

export const reservationApi = {
  // fresh: canlı kanala abone olduktan sonra şart, önceki değişiklikler kanaldan gelmez.
  seats: (eventId: string, { fresh = false } = {}) =>
    request<SeatMap>(`/api/reservation/events/${eventId}/seats`, { noCache: fresh }),

  queueStatus: (eventId: string, token: string) =>
    request<SalesQueueStatus>(`/api/reservation/events/${eventId}/queue`, { token }),
  joinQueue: (eventId: string, token: string) =>
    request<SalesQueueStatus>(`/api/reservation/events/${eventId}/queue`, { method: 'POST', token }),
}
