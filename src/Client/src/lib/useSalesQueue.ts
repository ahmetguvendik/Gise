import { useEffect, useState } from 'react'
import { ApiError, toApiError } from '../api/http'
import { reservationApi } from '../api/reservation'
import type { SalesQueueStatus } from '../types'

export interface SalesQueue {
  status: SalesQueueStatus | null
  error: ApiError | null
  /** Sunucu saati eksi tarayıcı saati (ms): geri sayım tarayıcının saatine güvenmesin. */
  clockOffset: number
  waited: boolean
}

const EMPTY: SalesQueue = { status: null, error: null, clockOffset: 0, waited: false }
const RETRY_MS = 15_000

// Satış açılışında herkes aynı saniyede sormasın diye rastgele pay eklenir.
function nextPollMs(status: SalesQueueStatus): number {
  const beforeStart = !!status.salesStartsAt && Date.parse(status.salesStartsAt) > Date.parse(status.serverTime)
  const seconds = beforeStart ? Math.min(status.waitSeconds, 30) : Math.min(Math.max(status.waitSeconds / 2, 5), 30)
  return (seconds + Math.random() * 3) * 1000
}

export function useSalesQueue(eventId: string, token: string | undefined, enabled: boolean): SalesQueue {
  const [queue, setQueue] = useState<SalesQueue>(EMPTY)

  useEffect(() => {
    if (!enabled || !token) return
    let stopped = false
    let timer: number | undefined
    const poll = async () => {
      try {
        let status = await reservationApi.queueStatus(eventId, token)
        // Sıraya giriş bir komuttur (denetime yazılır): yalnızca sırada değilken gönderilir.
        if (status.salesStartsAt && !status.joined) status = await reservationApi.joinQueue(eventId, token)
        if (stopped) return
        setQueue((current) => ({
          status,
          error: null,
          clockOffset: Date.parse(status.serverTime) - Date.now(),
          waited: current.waited || !status.admitted,
        }))
        if (!status.admitted) timer = window.setTimeout(poll, nextPollMs(status))
      } catch (err) {
        if (stopped) return
        setQueue((current) => ({ ...current, error: toApiError(err) }))
        timer = window.setTimeout(poll, RETRY_MS)
      }
    }
    void poll()
    return () => {
      stopped = true
      window.clearTimeout(timer)
    }
  }, [eventId, token, enabled])

  return enabled && token ? queue : EMPTY
}
