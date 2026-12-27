import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { ApiError, toApiError } from '../api/http'
import { eventsApi } from '../api/events'
import { useTwoFactor } from '../auth/twoFactor'
import { venuesApi } from '../api/venues'
import { toDateTimeLocal } from '../lib/format'
import { LISTING_DELAY_NOTE } from '../lib/listing'
import type { EventDetail, VenueSummary } from '../types'
import { ErrorAlert } from './ErrorAlert'

interface Props {
  event: EventDetail
  venueName: string
  /** Yönetici yetkisiyle yapılan değişiklik: 2FA kodu sorulur. */
  needsTwoFactor: boolean
  onSaved: () => void
}

// Ad ve tarih her zaman değişir; mekân yalnızca taslakta, çünkü yayından sonra koltuk stoğu mekâna bağlıdır.
export function EventInfoForm({ event, venueName, needsTwoFactor, onSaved }: Props) {
  const { verify, withTwoFactor } = useTwoFactor()
  const isDraft = event.status === 'Draft'
  const [title, setTitle] = useState(event.title)
  const [venueId, setVenueId] = useState(event.venueId)
  const [startsAt, setStartsAt] = useState(() => toDateTimeLocal(event.startsAt))
  const savedSalesStart = event.salesStartsAt ? toDateTimeLocal(event.salesStartsAt) : ''
  const [salesStartsAt, setSalesStartsAt] = useState(savedSalesStart)
  // Yayındaki etkinlikte satış açıldıysa (saat verilmemiş ya da geçmişte) satış başlangıcı artık değiştirilemez.
  const [salesOpen] = useState(
    () => event.status === 'Published' && !(event.salesStartsAt && Date.parse(event.salesStartsAt) > Date.now()),
  )
  const [venues, setVenues] = useState<VenueSummary[]>([])
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError | null>(null)
  const [saved, setSaved] = useState(false)

  useEffect(() => {
    if (!isDraft) return
    let ignore = false
    venuesApi
      .list()
      .then((data) => {
        if (!ignore) setVenues(data)
      })
      .catch((err) => {
        if (!ignore) setError(toApiError(err))
      })
    return () => {
      ignore = true
    }
  }, [isDraft])

  const venueChanged = venueId !== event.venueId
  const salesStartChanged = salesStartsAt !== savedSalesStart
  const dirty = title.trim() !== event.title || venueChanged || startsAt !== toDateTimeLocal(event.startsAt) || salesStartChanged

  const change = (apply: () => void) => {
    apply()
    setSaved(false)
  }

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      // 2FA kodu onay kutularından önce sorulur: sonrasında tarayıcı açılır pencereyi engelleyebilir.
      if (needsTwoFactor) await verify()
      if (venueChanged && event.prices.length > 0 && !window.confirm('Mekân değişince girilen fiyatlar silinir. Devam edilsin mi?')) return
      if (
        event.status === 'Published' &&
        salesStartChanged &&
        !salesStartsAt &&
        !window.confirm('Satış başlangıcı silinirse biletler hemen satışa açılır. Devam edilsin mi?')
      )
        return
      // datetime-local saat dilimi taşımaz; tarayıcının yerel saati UTC'ye çevrilerek gönderilir.
      // Dokunulmayan satış başlangıcı olduğu gibi gönderilir; gönderilmezse kaldırılmış sayılır.
      const salesStart = !salesStartChanged
        ? event.salesStartsAt
        : salesStartsAt
          ? new Date(salesStartsAt).toISOString()
          : null
      await withTwoFactor(
        (token) => eventsApi.update(event.id, { title, venueId, startsAt: new Date(startsAt).toISOString(), salesStartsAt: salesStart }, token),
        needsTwoFactor,
      )
      setSaved(true)
      onSaved()
    } catch (err) {
      setError(toApiError(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="form" onSubmit={submit}>
      <h3>Bilgiler</h3>

      {error && <ErrorAlert error={error} />}
      {saved && <div className="notice">Bilgiler kaydedildi.{event.status === 'Published' && ` ${LISTING_DELAY_NOTE}`}</div>}

      <div className="form__row">
        <label>
          Etkinlik adı
          <input value={title} onChange={(e) => change(() => setTitle(e.target.value))} maxLength={200} required />
        </label>
        <label>
          Mekân
          {isDraft ? (
            <select value={venueId} onChange={(e) => change(() => setVenueId(e.target.value))} required>
              {venues.length === 0 && <option value={event.venueId}>{venueName}</option>}
              {venues.map((venue) => (
                <option key={venue.id} value={venue.id}>
                  {venue.name} — {venue.city}
                </option>
              ))}
            </select>
          ) : (
            <input value={venueName} disabled />
          )}
        </label>
        <label>
          Tarih ve saat
          <input type="datetime-local" value={startsAt} onChange={(e) => change(() => setStartsAt(e.target.value))} required />
        </label>
        <label>
          Satış başlangıcı (isteğe bağlı)
          <input
            type="datetime-local"
            value={salesStartsAt}
            onChange={(e) => change(() => setSalesStartsAt(e.target.value))}
            disabled={salesOpen}
          />
        </label>

        <button className="button button--contrast" disabled={busy || !dirty}>
          {busy ? 'Kaydediliyor…' : 'Bilgileri kaydet'}
        </button>
      </div>

      {!isDraft && (
        <p className="form__hint">Yayındaki etkinliğin mekânı değiştirilemez; koltuk stoğu bu mekânın koltuklarıyla kuruldu.</p>
      )}
      {salesOpen && <p className="form__hint">Satış açıldığı için satış başlangıcı değiştirilemez.</p>}
      {isDraft && venueChanged && event.prices.length > 0 && (
        <p className="form__hint form__hint--warning">
          Mekân değişirse girilen fiyatlar silinir; yeni mekânın bölümleri için yeniden girilir.
        </p>
      )}
    </form>
  )
}
