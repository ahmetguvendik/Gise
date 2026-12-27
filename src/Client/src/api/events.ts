import type { CreatedEvent, CreateEventInput, EventDetail, MyEvent, PendingEvent, PriceInput } from '../types'
import { request } from './http'

export const eventsApi = {
  // Taslak, token olmadan 404 döner.
  get: (id: string, token?: string) => request<EventDetail>(`/api/events/${id}`, { token }),

  mine: (token: string) => request<MyEvent[]>('/api/events/mine', { token }),

  pending: (token: string) => request<PendingEvent[]>('/api/events/pending', { token }),

  create: (input: CreateEventInput, token: string) =>
    request<CreatedEvent>('/api/events', { method: 'POST', body: input, token }),

  // Mekân değişirse fiyatlar silinir.
  update: (id: string, input: CreateEventInput, token: string) =>
    request<unknown>(`/api/events/${id}`, { method: 'PUT', body: input, token }),

  remove: (id: string, token: string) => request<unknown>(`/api/events/${id}`, { method: 'DELETE', token }),

  cancel: (id: string, reason: string, token: string) =>
    request<unknown>(`/api/events/${id}/cancel`, { method: 'POST', body: { reason }, token }),

  // null afişi kaldırır.
  setPoster: (id: string, posterKey: string | null, token: string) =>
    request<unknown>(`/api/events/${id}/poster`, { method: 'PUT', body: { posterKey }, token }),

  // Listede olmayan bölümün fiyatı kalkar.
  setPrices: (id: string, prices: PriceInput[], token: string) =>
    request<unknown>(`/api/events/${id}/prices`, { method: 'PUT', body: { prices }, token }),

  submit: (id: string, token: string) => request<unknown>(`/api/events/${id}/submit`, { method: 'POST', token }),

  withdraw: (id: string, token: string) => request<unknown>(`/api/events/${id}/withdraw`, { method: 'POST', token }),

  returnToDraft: (id: string, reason: string, token: string) =>
    request<unknown>(`/api/events/${id}/return`, { method: 'POST', body: { reason }, token }),

  publish: (id: string, token: string) => request<unknown>(`/api/events/${id}/publish`, { method: 'POST', token }),
}
