import type { ManagedUser, PagedResult } from '../types'
import { request } from './http'

// Rol değişikliği kullanıcının bir sonraki token'ında (en geç 5 dk) görünür.
export const usersApi = {
  list: (search: string, page: number, token: string) =>
    request<PagedResult<ManagedUser>>(`/api/users?${search ? `search=${encodeURIComponent(search)}&` : ''}page=${page}`, { token }),

  grantRole: (id: string, role: string, token: string) =>
    request<void>(`/api/users/${id}/roles/${encodeURIComponent(role)}`, { method: 'PUT', token }),

  revokeRole: (id: string, role: string, token: string) =>
    request<void>(`/api/users/${id}/roles/${encodeURIComponent(role)}`, { method: 'DELETE', token }),

  disable: (id: string, reason: string, token: string) =>
    request<void>(`/api/users/${id}/disable`, { method: 'POST', body: { reason }, token }),

  enable: (id: string, token: string) => request<void>(`/api/users/${id}/enable`, { method: 'POST', token }),
}
