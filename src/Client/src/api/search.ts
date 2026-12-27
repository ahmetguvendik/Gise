import type { SearchEventsResult, Suggestions } from '../types'
import { request } from './http'

export interface SearchCriteria {
  q?: string
  city?: string
  from?: Date
  to?: Date
  page: number
  pageSize: number
}

export const searchApi = {
  events: ({ q, city, from, to, page, pageSize }: SearchCriteria) => {
    const query = new URLSearchParams({ page: String(page), pageSize: String(pageSize) })
    if (q) query.set('q', q)
    if (city) query.set('city', city)
    if (from) query.set('from', from.toISOString())
    if (to) query.set('to', to.toISOString())
    return request<SearchEventsResult>(`/api/search/events?${query}`)
  },

  suggest: (q: string) => request<Suggestions>(`/api/search/suggest?${new URLSearchParams({ q })}`),
}
