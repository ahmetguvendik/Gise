import type { AcceptedTransfer, CheckInResult, GateEvent, IncomingTransfer, OfferedTransfer, TicketDownload, TicketItem } from '../types'
import { request } from './http'

export const ticketsApi = {
  mine: (token: string, orderId?: string) =>
    request<TicketItem[]>(`/api/tickets/mine${orderId ? `?orderId=${encodeURIComponent(orderId)}` : ''}`, { token }),

  downloadUrl: (id: string, token: string) => request<TicketDownload>(`/api/tickets/${id}/download`, { token }),

  gateEvents: (token: string) => request<GateEvent[]>('/api/tickets/gate/events', { token }),

  checkIn: (code: string, eventId: string, token: string) =>
    request<CheckInResult>('/api/tickets/check-in', { method: 'POST', body: { code, eventId }, token }),

  transfer: (id: string, email: string, token: string) =>
    request<OfferedTransfer>(`/api/tickets/${id}/transfer`, { method: 'POST', body: { email }, token }),

  cancelTransfer: (id: string, token: string) =>
    request<unknown>(`/api/tickets/${id}/transfer/cancel`, { method: 'POST', token }),

  incomingTransfers: (token: string) => request<IncomingTransfer[]>('/api/tickets/transfers/incoming', { token }),

  acceptTransfer: (transferId: string, token: string) =>
    request<AcceptedTransfer>(`/api/tickets/transfers/${transferId}/accept`, { method: 'POST', token }),

  declineTransfer: (transferId: string, token: string) =>
    request<unknown>(`/api/tickets/transfers/${transferId}/decline`, { method: 'POST', token }),
}
