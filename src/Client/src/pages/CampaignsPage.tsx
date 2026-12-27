import { useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from 'react-oidc-context'
import { campaignsApi } from '../api/campaigns'
import { ApiError, toApiError } from '../api/http'
import { useTwoFactor } from '../auth/twoFactor'
import { ErrorAlert } from '../components/ErrorAlert'
import { Pagination } from '../components/Pagination'
import { formatDate } from '../lib/format'
import type { CampaignList, CampaignSummary } from '../types'

const REFRESH_MS = 10_000

const inProgress = (campaign: CampaignSummary) =>
  campaign.preparing || campaign.sentCount + campaign.skippedCount + campaign.failedCount < campaign.recipientCount

function statusOf(campaign: CampaignSummary) {
  if (campaign.preparing) return { label: 'Hazırlanıyor', tone: 'preparing' }
  if (inProgress(campaign)) return { label: 'Gönderiliyor', tone: 'sending' }
  return { label: 'Tamamlandı', tone: 'done' }
}

export function CampaignsPage() {
  const auth = useAuth()
  const token = auth.user?.access_token ?? ''
  const { verify, withTwoFactor } = useTwoFactor()
  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const [page, setPage] = useState(1)
  const [data, setData] = useState<CampaignList | null>(null)
  const [loadError, setLoadError] = useState<ApiError | null>(null)
  const [sendError, setSendError] = useState<ApiError | null>(null)
  const [notice, setNotice] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  // Açılıştaki token'la ilk sayfa: sessiz yenilemede liste ilk sayfaya dönmesin.
  const [initialToken] = useState(token)

  const load = useCallback(
    (target: number, bearer: string) =>
      campaignsApi.list(target, bearer).then(
        (result) => {
          setData(result)
          setPage(target)
          setLoadError(null)
        },
        (err) => setLoadError(toApiError(err)),
      ),
    [],
  )

  useEffect(() => {
    void load(1, initialToken)
  }, [load, initialToken])

  // Yalnızca gönderimi süren kampanya varken kendiliğinden yenilenir.
  const pending = data?.campaigns.items.some(inProgress) ?? false
  useEffect(() => {
    if (!pending) return
    const timer = window.setInterval(() => void load(page, token), REFRESH_MS)
    return () => window.clearInterval(timer)
  }, [pending, page, token, load])

  const subscriberCount = data?.subscriberCount ?? 0

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setSendError(null)
    setNotice(null)
    try {
      await verify()
      if (!window.confirm(`"${title.trim()}" kampanyası ${subscriberCount} kişiye e-posta olarak gönderilecek. Gönderim geri alınamaz. Devam edilsin mi?`))
        return

      let bearer = token
      await withTwoFactor((fresh) => {
        bearer = fresh
        return campaignsApi.create(title, description, fresh)
      })
      setTitle('')
      setDescription('')
      setNotice('Kampanya alındı; e-postalar sırayla gönderiliyor.')
      await load(1, bearer)
    } catch (err) {
      setSendError(toApiError(err))
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className="container page">
      <div className="stack">
        <p className="eyebrow">Yönetici</p>
        <h1 className="page-title">Kampanyalar</h1>
        <p className="muted">
          Yazdığınız başlık ve açıklama, kampanya e-postalarına izin veren kullanıcılara e-posta olarak gider. İzni kullanıcı Profilim
          sayfasından verir.
        </p>
      </div>

      <form className="card form campaign-form" onSubmit={submit}>
        <h2 className="form__title">Yeni kampanya</h2>
        {sendError && <ErrorAlert error={sendError} />}
        {notice && <div className="notice">{notice}</div>}
        {/* CreateCampaignCommandValidator ile aynı sınırlar (150, 5000). */}
        <label>
          Başlık
          <input value={title} onChange={(e) => setTitle(e.target.value)} maxLength={150} placeholder="E-postanın konusu olur" required />
        </label>
        <label>
          Açıklama
          <textarea value={description} onChange={(e) => setDescription(e.target.value)} maxLength={5000} rows={8} required />
          <span className="form__hint">{description.length}/5000 karakter</span>
        </label>
        {data && (
          <p className="form__hint">
            {subscriberCount > 0
              ? `Şu anda ${subscriberCount} kişi kampanya e-postasına izin veriyor. Günlük gönderim sınırı dolarsa kalanlar ertesi gün gider.`
              : 'Henüz kampanya e-postasına izin veren kimse yok.'}
          </p>
        )}
        <button className="button" disabled={busy || subscriberCount === 0 || !title.trim() || !description.trim()}>
          {busy ? 'Gönderiliyor…' : 'E-posta gönder'}
        </button>
      </form>

      <section className="stack" aria-labelledby="gonderilenler">
        <h2 id="gonderilenler" className="form__title">
          Gönderilen kampanyalar
        </h2>
        {loadError && <ErrorAlert error={loadError} />}
        {data === null && !loadError && <div className="skeleton skeleton--sm" />}
        {data && data.campaigns.items.length === 0 && <p className="muted">Henüz kampanya yok.</p>}
        {data && data.campaigns.items.length > 0 && (
          <ul className="order-list">
            {data.campaigns.items.map((campaign) => {
              const status = statusOf(campaign)
              return (
                <li key={campaign.id} className="order-row">
                  <div className="order-row__main">
                    <span className={`badge badge--campaign-${status.tone}`}>{status.label}</span>
                    <h3 className="order-row__title">{campaign.title}</h3>
                    <details className="campaign-text">
                      <summary>Metni göster</summary>
                      <p>{campaign.description}</p>
                    </details>
                  </div>
                  <div className="order-row__side">
                    <span className="order-row__total">
                      {campaign.sentCount}/{campaign.recipientCount}
                    </span>
                    <span className="muted">gönderildi</span>
                    {campaign.failedCount > 0 && <span className="muted">{campaign.failedCount} gönderilemedi</span>}
                    {campaign.skippedCount > 0 && <span className="muted">{campaign.skippedCount} abonelikten çıktı</span>}
                    <span className="muted order-row__date">{formatDate(campaign.createdAt)}</span>
                  </div>
                </li>
              )
            })}
          </ul>
        )}
        {data && (
          <Pagination
            page={data.campaigns.page}
            pageSize={data.campaigns.pageSize}
            totalCount={data.campaigns.totalCount}
            onPageChange={(target) => void load(target, token)}
          />
        )}
      </section>
    </div>
  )
}
