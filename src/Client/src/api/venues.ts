import type { VenueDetail, VenueSectionInput, VenueSummary, VenueType } from '../types'
import { request } from './http'

// Redis'teki eski mekân yanıtlarında bu alanlar yok: düz salon sayılır.
const withDefaults = (venue: VenueDetail): VenueDetail => ({
  ...venue,
  type: venue.type || 'Hall',
  sections: venue.sections.map((section) => ({ ...section, zone: section.zone || 'Center', level: section.level ?? 0 })),
})

export const venuesApi = {
  list: () => request<VenueSummary[]>('/api/venues').then((venues) => venues.map((venue) => ({ ...venue, type: venue.type || 'Hall' }))),

  get: (id: string) => request<VenueDetail>(`/api/venues/${id}`).then(withDefaults),

  create: (input: { name: string; city: string; type: VenueType; sections: VenueSectionInput[] }, token: string) =>
    request<{ id: string }>('/api/venues', { method: 'POST', body: input, token }),

  update: (id: string, input: { name: string; city: string }, token: string) =>
    request<unknown>(`/api/venues/${id}`, { method: 'PUT', body: input, token }),

  updateLayout: (id: string, type: VenueType, sections: VenueSectionInput[], token: string) =>
    request<unknown>(`/api/venues/${id}/layout`, { method: 'PUT', body: { type, sections }, token }),

  remove: (id: string, token: string) => request<unknown>(`/api/venues/${id}`, { method: 'DELETE', token }),
}
