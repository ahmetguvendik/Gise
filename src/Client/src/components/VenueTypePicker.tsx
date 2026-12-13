import type { ReactNode } from 'react'
import { VENUE_TYPES } from '../lib/venueTypes'
import type { VenueType } from '../types'

// Mekân tiplerinin kuş bakışı küçük çizimleri: sahne üstte, koltuklar altta.
const PICTOGRAMS: Record<VenueType, ReactNode> = {
  Hall: (
    <>
      <rect x="22" y="4" width="20" height="6" rx="2" />
      <rect x="14" y="16" width="36" height="7" rx="2" />
      <rect x="14" y="26" width="36" height="7" rx="2" />
      <rect x="14" y="36" width="36" height="5" rx="2" />
    </>
  ),
  Theater: (
    <>
      <rect x="20" y="3" width="24" height="7" rx="2" />
      <path d="M16 22q16-6 32 0M14 28q18-7 36 0M12 34q20-8 40 0" fill="none" />
      <rect x="5" y="14" width="5" height="12" rx="2" />
      <rect x="54" y="14" width="5" height="12" rx="2" />
    </>
  ),
  ConcertHall: (
    <>
      <rect x="18" y="3" width="28" height="8" rx="2" />
      <rect x="9" y="17" width="12" height="16" rx="2" />
      <rect x="26" y="17" width="12" height="16" rx="2" />
      <rect x="43" y="17" width="12" height="16" rx="2" />
      <rect x="9" y="37" width="46" height="5" rx="2" />
    </>
  ),
  Amphitheater: (
    <>
      <path d="M22 12h20v4H22z" />
      <path d="M8 40a24 24 0 0 1 48 0M14 40a18 18 0 0 1 36 0M20 40a12 12 0 0 1 24 0" fill="none" />
    </>
  ),
  Arena: (
    <>
      <ellipse cx="32" cy="23" rx="28" ry="19" fill="none" />
      <ellipse cx="32" cy="23" rx="20" ry="12" fill="none" />
      <rect x="25" y="14" width="14" height="5" rx="2" />
    </>
  ),
}

interface Props {
  value: VenueType
  onChange: (type: VenueType) => void
  disabled?: boolean
}

export function VenueTypePicker({ value, onChange, disabled = false }: Props) {
  return (
    <div className="type-picker" role="radiogroup" aria-label="Mekân tipi">
      {VENUE_TYPES.map((info) => (
        <label key={info.value} className={`type-card${value === info.value ? ' type-card--on' : ''}${disabled ? ' type-card--disabled' : ''}`}>
          <input
            type="radio"
            name="venue-type"
            className="visually-hidden"
            checked={value === info.value}
            disabled={disabled}
            onChange={() => onChange(info.value)}
          />
          <svg className="type-card__icon" viewBox="0 0 64 44" aria-hidden="true">
            {PICTOGRAMS[info.value]}
          </svg>
          <span className="type-card__label">{info.label}</span>
          <span className="type-card__text">{info.description}</span>
        </label>
      ))}
    </div>
  )
}
