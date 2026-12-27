import type { SystemHealth } from '../types'
import { request } from './http'

export const systemApi = {
  health: (token: string) => request<SystemHealth>('/api/system/health', { token }),
}
