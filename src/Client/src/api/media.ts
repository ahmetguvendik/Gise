import type { CommitUpload, MediaPolicy, PresignedUpload } from '../types'
import { ApiError, request } from './http'

/** Dosya API'den geçmez: izin al, depoya (MinIO) yükle, doğrulat. */
export const mediaApi = {
  policy: () => request<MediaPolicy>('/api/media/policy'),

  upload: async (file: File, token: string): Promise<CommitUpload> => {
    const ticket = await request<PresignedUpload>('/api/media/upload-url', {
      method: 'POST',
      body: { contentType: file.type, sizeBytes: file.size },
      token,
    })

    // Content-Type imzaya dahil: aynısı gönderilmezse depo reddeder.
    let response: Response
    try {
      response = await fetch(ticket.uploadUrl, {
        method: 'PUT',
        headers: { 'Content-Type': ticket.contentType },
        body: file,
      })
    } catch {
      throw new ApiError(0, 'Dosya depoya yüklenemedi. Bağlantınızı kontrol edip tekrar deneyin.')
    }
    if (!response.ok) {
      throw new ApiError(response.status, `Dosya depoya yüklenemedi (HTTP ${response.status}).`)
    }

    return request<CommitUpload>('/api/media/commit', { method: 'POST', body: { key: ticket.key }, token })
  },
}
