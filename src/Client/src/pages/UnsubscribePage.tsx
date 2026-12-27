import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { campaignsApi } from '../api/campaigns'
import { ApiError, toApiError } from '../api/http'
import { ErrorAlert } from '../components/ErrorAlert'

export function UnsubscribePage() {
  const [params] = useSearchParams()
  const key = params.get('t') ?? ''
  const [busy, setBusy] = useState(false)
  const [done, setDone] = useState(false)
  const [error, setError] = useState<ApiError | null>(null)

  // Sayfa açılınca değil düğmeyle: e-posta tarayıcıları bağlantıyı kendiliğinden açar.
  const unsubscribe = async () => {
    setBusy(true)
    setError(null)
    try {
      await campaignsApi.unsubscribe(key)
      setDone(true)
    } catch (err) {
      setError(toApiError(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="container page">
      <div className="card empty">
        <h1>{done ? 'Abonelikten çıktınız' : 'Kampanya e-postalarından çıkış'}</h1>
        {error && <ErrorAlert error={error} />}
        {done ? (
          <>
            <p className="muted">
              Size artık kampanya e-postası gönderilmeyecek. Bilet ve hesap e-postaları gelmeye devam eder; yeniden açmak isterseniz
              Profilim sayfasını kullanın.
            </p>
            <Link className="button" to="/">
              Etkinliklere göz at
            </Link>
          </>
        ) : key ? (
          <>
            <p className="muted">Kampanya ve duyuru e-postalarını artık almak istemiyorsanız onaylayın.</p>
            <button type="button" className="button" disabled={busy} onClick={() => void unsubscribe()}>
              {busy ? 'Kapatılıyor…' : 'Abonelikten çık'}
            </button>
          </>
        ) : (
          <p className="muted">Bağlantı eksik. E-postadaki “Abonelikten çıkın” bağlantısına yeniden tıklayın.</p>
        )}
      </div>
    </div>
  )
}
