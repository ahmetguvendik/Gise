import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { ApiError, toApiError } from '../api/http'
import { venuesApi } from '../api/venues'
import { useTwoFactor } from '../auth/twoFactor'
import { ErrorAlert } from '../components/ErrorAlert'
import { LayoutEditor } from '../components/LayoutEditor'
import { VenuePreview3D } from '../components/VenuePreview3D'
import { VenueTypePicker } from '../components/VenueTypePicker'
import { CITIES } from '../lib/cities'
import { venueTemplate } from '../lib/venueTemplates'
import { venueTypeInfo } from '../lib/venueTypes'
import type { SectionZone, VenueSectionInput, VenueType } from '../types'

// Yeni mekân bir örnek yerleşimle açılır: tip seçilir seçilmez 3D önizleme dolu görünür, yönetici üzerinde oynar.
const DEFAULT_TYPE: VenueType = 'Theater'

// API alan hatalarını "sections[0].rows[1].seatCount" diye döner; kullanıcıya hangi bölüm ve sıra olduğu söylenir.
function withLayoutNames(error: ApiError, sections: VenueSectionInput[]) {
  const fieldErrors = Object.fromEntries(
    Object.entries(error.fieldErrors).map(([key, messages]) => {
      const match = /^sections\[(\d+)\](?:\.rows\[(\d+)\])?/.exec(key)
      if (!match) return [key, messages]
      const section = sections[Number(match[1])]
      const sectionName = section?.name || `${Number(match[1]) + 1}. bölüm`
      const rowName = match[2] !== undefined ? section?.rows[Number(match[2])]?.row : undefined
      const where = rowName !== undefined ? `${sectionName} · ${rowName}. sıra` : sectionName
      return [key, messages.map((message) => `${where}: ${message}`)]
    }),
  )
  return new ApiError(error.status, error.message, fieldErrors, error.detail, error.code)
}

// Tip değişince yeni tipte olmayan yön ve katlar en yakın geçerli değere çekilir (ör. "sahne arkası" yalnızca arenada;
// düz salonda çapraz sol sola, sağ sağa gider).
function fitToType(sections: VenueSectionInput[], type: VenueType): VenueSectionInput[] {
  const info = venueTypeInfo(type)
  const nearest = (zone: SectionZone): SectionZone => {
    if (info.zones.includes(zone)) return zone
    if (zone.endsWith('Left') && info.zones.includes('Left')) return 'Left'
    if (zone.endsWith('Right') && info.zones.includes('Right')) return 'Right'
    return 'Center'
  }
  return sections.map((section) => ({ ...section, zone: nearest(section.zone), level: Math.min(section.level, info.levels.length - 1) }))
}

// Guard'ın arkasında: yalnızca admin. /mekan/yeni ve /mekan/:id/duzenle aynı sayfa.
export function VenueEditorPage() {
  const { id } = useParams()
  const isNew = id === undefined
  const { verify, withTwoFactor } = useTwoFactor()
  const navigate = useNavigate()

  const [name, setName] = useState('')
  const [city, setCity] = useState('')
  const [type, setType] = useState<VenueType>(DEFAULT_TYPE)
  const [sections, setSections] = useState<VenueSectionInput[]>(() => venueTemplate(DEFAULT_TYPE))
  const [savedLayout, setSavedLayout] = useState('')
  const [hasEvents, setHasEvents] = useState(false)
  const [loaded, setLoaded] = useState(isNew)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError | null>(null)
  const [saved, setSaved] = useState(false)

  useEffect(() => {
    if (isNew) return
    let ignore = false
    venuesApi.get(id).then(
      (venue) => {
        if (ignore) return
        const layout = venue.sections.map((s) => ({
          name: s.name,
          zone: s.zone,
          level: s.level,
          rows: s.rows.map((r) => ({ row: r.row, seatCount: r.seatCount })),
        }))
        setName(venue.name)
        setCity(venue.city)
        setType(venue.type)
        setSections(layout)
        setSavedLayout(JSON.stringify({ type: venue.type, sections: layout }))
        setHasEvents(venue.hasEvents)
        setLoaded(true)
      },
      (err) => {
        if (!ignore) setError(toApiError(err))
      },
    )
    return () => {
      ignore = true
    }
  }, [id, isNew])

  const changeType = (next: VenueType) => {
    // Örnek yerleşime dokunulmadıysa yeni tipin örneğiyle değişir; yönetici düzenlediyse düzeni korunur.
    const untouched = JSON.stringify(sections) === JSON.stringify(venueTemplate(type))
    setSections(untouched ? venueTemplate(next) : fitToType(sections, next))
    setType(next)
  }

  const loadTemplate = () => {
    if (window.confirm('Mevcut bölümler, bu mekân tipinin örnek yerleşimiyle değiştirilsin mi?')) setSections(venueTemplate(type))
  }

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    setBusy(true)
    setError(null)
    setSaved(false)
    try {
      if (isNew) {
        await withTwoFactor((token) => venuesApi.create({ name, city, type, sections }, token))
        navigate('/mekanlar')
        return
      }
      await withTwoFactor(async (token) => {
        await venuesApi.update(id, { name, city }, token)
        // Tip ve düzen yalnızca değiştiyse ve mekânda etkinlik yoksa gönderilir.
        const layout = JSON.stringify({ type, sections })
        if (!hasEvents && layout !== savedLayout) {
          await venuesApi.updateLayout(id, type, sections, token)
          setSavedLayout(layout)
        }
      })
      setSaved(true)
    } catch (err) {
      setError(withLayoutNames(toApiError(err), sections))
    } finally {
      setBusy(false)
    }
  }

  const remove = async () => {
    if (isNew) return
    setError(null)
    try {
      await verify()
    } catch (err) {
      setError(toApiError(err))
      return
    }
    if (!window.confirm(`"${name}" mekânı bölümleri ve koltuklarıyla silinsin mi? Bu geri alınamaz.`)) return
    setBusy(true)
    try {
      await withTwoFactor((token) => venuesApi.remove(id, token))
      navigate('/mekanlar')
    } catch (err) {
      setError(toApiError(err))
      setBusy(false)
    }
  }

  if (!loaded) {
    return <div className="container page">{error ? <ErrorAlert error={error} /> : <div className="skeleton" />}</div>
  }

  return (
    <div className="container page">
      <Link className="back-link" to="/mekanlar">
        ← Mekânlar
      </Link>
      <h1 className="page-title">{isNew ? 'Yeni mekân' : name || 'Mekân'}</h1>

      <form className="editor-grid" onSubmit={submit}>
        <div className="form">
          {error && <ErrorAlert error={error} />}
          {saved && <div className="notice">Mekân kaydedildi.</div>}

          <div className="card form">
            <h2 className="form__title">Bilgiler</h2>
            <div className="form__row">
              <label>
                Mekân adı
                <input value={name} onChange={(e) => setName(e.target.value)} maxLength={200} required />
              </label>
              <label>
                Şehir
                <select value={city} onChange={(e) => setCity(e.target.value)} required>
                  <option value="" disabled>
                    Şehir seçin
                  </option>
                  {/* Eski bir kayıt listede olmayan bir şehir taşıyorsa görünsün; kaydederken listeden seçilir. */}
                  {city && !CITIES.includes(city) && <option value={city}>{city} (listede yok)</option>}
                  {CITIES.map((name) => (
                    <option key={name} value={name}>
                      {name}
                    </option>
                  ))}
                </select>
              </label>
            </div>
          </div>

          <div className="card form">
            <h2 className="form__title">Mekân tipi</h2>
            <p className="muted">Salonun biçimini belirler: sahne, katlar ve bölümlerin yerleşimi 3D önizlemede buna göre kurulur.</p>
            <VenueTypePicker value={type} onChange={changeType} disabled={hasEvents} />
          </div>

          <div className="card form">
            <div className="form__head">
              <h2 className="form__title">Bölümler ve sıralar</h2>
              {!hasEvents && (
                <button type="button" className="button button--outline" onClick={loadTemplate}>
                  Örnek yerleşimi yükle
                </button>
              )}
            </div>
            {hasEvents && (
              <p className="muted">
                Bu mekânda etkinlik olduğu için tip ve bölüm düzeni değiştirilemez; yalnızca ad ve şehir güncellenebilir.
              </p>
            )}
            <LayoutEditor type={type} sections={sections} onChange={setSections} disabled={hasEvents} />
          </div>

          <div className="editor-actions">
            <button className="button button--lg" disabled={busy}>
              {busy ? 'Kaydediliyor…' : isNew ? 'Mekânı oluştur' : 'Kaydet'}
            </button>
            {!isNew && !hasEvents && (
              <button type="button" className="button button--ghost" onClick={() => void remove()} disabled={busy}>
                Mekânı sil
              </button>
            )}
          </div>
        </div>

        <aside className="editor-grid__aside">
          <VenuePreview3D type={type} sections={sections} />
        </aside>
      </form>
    </div>
  )
}
