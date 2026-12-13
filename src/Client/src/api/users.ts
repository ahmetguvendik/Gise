import type { ManagedUser, PagedResult } from '../types'
import { request } from './http'

// Admin: kullanıcı listesi, rol verme/alma ve hesabı devre dışı bırakma/açma (identity-api). Rol, kullanıcının bir sonraki
// token'ında (en geç 5 dk) görünür; devre dışı hesap giriş yapamaz, açık oturumları kapanır, hiçbir veri silinmez.
export const usersApi = {
  // search boşsa bütün kullanıcılar; sayfada 10 kullanıcı (identity-api varsayılanı), page 1'den başlar.
  list: (search: string, page: number, token: string) =>
    request<PagedResult<ManagedUser>>(`/api/users?${search ? `search=${encodeURIComponent(search)}&` : ''}page=${page}`, { token }),

  grantRole: (id: string, role: string, token: string) =>
    request<void>(`/api/users/${id}/roles/${encodeURIComponent(role)}`, { method: 'PUT', token }),

  revokeRole: (id: string, role: string, token: string) =>
    request<void>(`/api/users/${id}/roles/${encodeURIComponent(role)}`, { method: 'DELETE', token }),

  // Sebep zorunlu: boşlukları atılınca 10-100 karakter (değilse 400), denetim kaydına yazılır. Admin kendi hesabını devre
  // dışı bırakamaz (422).
  disable: (id: string, reason: string, token: string) =>
    request<void>(`/api/users/${id}/disable`, { method: 'POST', body: { reason }, token }),

  enable: (id: string, token: string) => request<void>(`/api/users/${id}/enable`, { method: 'POST', token }),
}
