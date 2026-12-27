import type { CampaignList } from '../types'
import { request } from './http'

export const campaignsApi = {
  list: (page: number, token: string) => request<CampaignList>(`/api/campaigns?page=${page}`, { token }),

  create: (title: string, description: string, token: string) =>
    request<{ id: string }>('/api/campaigns', { method: 'POST', body: { title, description }, token }),

  subscription: (token: string) => request<{ subscribed: boolean }>('/api/campaigns/subscription', { token }),

  setSubscription: (subscribed: boolean, token: string) =>
    request<void>('/api/campaigns/subscription', { method: 'PUT', body: { subscribed }, token }),

  // Girişsiz: e-postadaki bağlantının anahtarı yeter.
  unsubscribe: (key: string) => request<void>('/api/campaigns/unsubscribe', { method: 'POST', body: { token: key } }),
}
