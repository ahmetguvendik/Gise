import { useState } from 'react'
import type { FormEvent } from 'react'
import { ApiError, toApiError } from '../api/http'
import { eventsApi } from '../api/events'
import type { VenueSummary } from '../types'
import { ErrorAlert } from './ErrorAlert'

interface Props {
  token: string
  venues: VenueSummary[]
  /** Etkinlik taslak olarak açılır; çağıran, fiyat ve onaya gönderme için detay sayfasına götürür. */
  onCreated: (id: string) => void
}

export function CreateEventForm({ token, venues, onCreated }: Props) {
  const [title, setTitle] = useState('')
  const [venueId, setVenueId] = useState('')
  const [startsAt, setStartsAt] = useState('')
  const [salesStartsAt, setSalesStartsAt] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError | null>(null)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    setBusy(true)
    setError(null)
    try {
      // datetime-local saat dilimi taşımaz; tarayıcının yerel saati UTC'ye çevrilerek gönderilir.
      const result = await eventsApi.create(
        {
          title,
          venueId,
          startsAt: new Date(startsAt).toISOString(),
          salesStartsAt: salesStartsAt ? new Date(salesStartsAt).toISOString() : null,
        },
        token,
      )
      onCreated(result.id)
    } catch (err) {
      setError(toApiError(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <form className="card card--quiet form" onSubmit={submit}>
      <h2 className="form__title">Yeni etkinlik</h2>

      {error && <ErrorAlert error={error} />}

      <div className="form__row">
        <label>
          Etkinlik adı
          <input value={title} onChange={(e) => setTitle(e.target.value)} maxLength={200} required />
        </label>
        <label>
          Mekân
          <select value={venueId} onChange={(e) => setVenueId(e.target.value)} required disabled={venues.length === 0}>
            <option value="" disabled>
              {venues.length === 0 ? 'Henüz mekân yok; mekânları admin ekler' : 'Mekân seçin'}
            </option>
            {venues.map((venue) => (
              <option key={venue.id} value={venue.id}>
                {venue.name} — {venue.city}
              </option>
            ))}
          </select>
        </label>
        <label>
          Tarih ve saat
          <input type="datetime-local" value={startsAt} onChange={(e) => setStartsAt(e.target.value)} required />
        </label>
        <label>
          Satış başlangıcı (isteğe bağlı)
          <input type="datetime-local" value={salesStartsAt} onChange={(e) => setSalesStartsAt(e.target.value)} />
        </label>

        <button className="button" disabled={busy || venues.length === 0}>
          {busy ? 'Kaydediliyor…' : 'Oluştur'}
        </button>
      </div>
      <p className="form__hint">
        Satış başlangıcı girerseniz biletler o saatte satışa açılır ve alıcılar bekleme sırasıyla içeri alınır. Boş
        bırakırsanız satış yayınlanınca başlar.
      </p>
    </form>
  )
}
