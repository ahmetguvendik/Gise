import type { AccountActivity } from '../types'
import { request } from './http'

export const identityApi = {
  activity: (token: string) => request<AccountActivity[]>('/api/account/activity', { token }),
}
