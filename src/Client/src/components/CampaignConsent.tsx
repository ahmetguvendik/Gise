import { useEffect, useState } from 'react'
import { campaignsApi } from '../api/campaigns'
import { ApiError, toApiError } from '../api/http'
import { ErrorAlert } from './ErrorAlert'

export function CampaignConsent({ token }: { token: string }) {
  const [subscribed, setSubscribed] = useState<boolean | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [initialToken] = useState(token)

  useEffect(() => {
    let ignore = false
    campaignsApi.subscription(initialToken).then(
      (data) => {
        if (!ignore) setSubscribed(data.subscribed)
      },
      (err) => {
        if (!ignore) setError(toApiError(err))
      },
    )
    return () => {
      ignore = true
    }
  }, [initialToken])

  const change = async (next: boolean) => {
    setBusy(true)
    setError(null)
    setNotice(null)
    try {
      await campaignsApi.setSubscription(next, token)
      setSubscribed(next)
      setNotice(next ? 'Kampanya e-postaları açıldı.' : 'Kampanya e-postaları kapatıldı.')
    } catch (err) {
      setError(toApiError(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <section className="card profile__card" aria-labelledby="kampanya">
      <h2 id="kampanya">Kampanya e-postaları</h2>
      {error && <ErrorAlert error={error} />}
      {notice && <div className="notice">{notice}</div>}
      <label className="consent">
        <input
          type="checkbox"
          checked={subscribed === true}
          disabled={subscribed === null || busy}
          onChange={(e) => void change(e.target.checked)}
        />
        <span>Kampanya ve duyuru e-postaları almak istiyorum.</span>
      </label>
      <p className="form__hint">
        E-postalar doğrulanmış adresinize gönderilir. İstediğiniz zaman buradan ya da e-postadaki bağlantıdan kapatabilirsiniz.
      </p>
    </section>
  )
}
