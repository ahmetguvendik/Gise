import { useState } from 'react'
import type { FormEvent } from 'react'
import { ApiError, toApiError } from '../api/http'
import { ErrorAlert } from './ErrorAlert'

interface Props {
  title: string
  description: string
  label: string
  submitLabel: string
  busyLabel: string
  confirm?: string
  danger?: boolean
  minLength?: number
  /** API sınırıyla aynı olmalı (CancelEventCommandValidator, ReturnEventCommandValidator). */
  maxLength?: number
  onCancel?: () => void
  /** Onay penceresinden önce çalışır: 2FA popup'ı onaydan sonra engellenebilir. */
  beforeSubmit?: () => Promise<unknown>
  onSubmit: (reason: string) => Promise<unknown>
  onDone: () => void
}

export function ReasonForm({ title, description, label, submitLabel, busyLabel, confirm, danger, minLength = 1, maxLength = 500, onCancel, beforeSubmit, onSubmit, onDone }: Props) {
  const [reason, setReason] = useState('')
  const length = reason.trim().length
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<ApiError | null>(null)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true)
    setError(null)
    try {
      await beforeSubmit?.()
      if (confirm && !window.confirm(confirm)) {
        setBusy(false)
        return
      }
      await onSubmit(reason)
      onDone()
    } catch (err) {
      setError(toApiError(err))
      setBusy(false)
    }
  }

  return (
    <form className={danger ? 'form manage__danger' : 'form'} onSubmit={submit}>
      <h3>{title}</h3>
      <p className="muted">{description}</p>

      {error && <ErrorAlert error={error} />}

      <label>
        {label}
        <textarea value={reason} onChange={(e) => setReason(e.target.value)} maxLength={maxLength} rows={3} required />
        {minLength > 1 && (
          <span className="form__hint" role="status">
            {length}/{maxLength} karakter · en az {minLength}
          </span>
        )}
      </label>

      <div className="form__buttons">
        <button className={danger ? 'button button--danger' : 'button button--outline'} disabled={busy || length < minLength}>
          {busy ? busyLabel : submitLabel}
        </button>
        {onCancel && (
          <button type="button" className="button button--outline" onClick={onCancel} disabled={busy}>
            Vazgeç
          </button>
        )}
      </div>
    </form>
  )
}
