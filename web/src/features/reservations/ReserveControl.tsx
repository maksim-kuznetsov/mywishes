import { useState } from 'react'
import { useTranslation } from 'react-i18next'
import { ApiError } from '@/lib/apiClient'
import { apiErrorMessage } from '@/lib/errorText'
import type { PublicWishItem } from '@/features/public/types'
import { getTokenForItem, removeReservation } from './storage'
import { useCreateReservation, useDeleteReservation, useUpdateReservation } from './queries'
import type { ReservationStatus } from './types'

const fieldClass =
  'rounded-app border border-border bg-card px-3 py-2 text-sm outline-none focus:border-primary'

export function ReserveControl({ item }: { item: PublicWishItem }) {
  const { t } = useTranslation()
  const [token, setToken] = useState<string | null>(() => getTokenForItem(item.id))
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [status, setStatus] = useState<ReservationStatus>('Reserved')

  const createReservation = useCreateReservation()
  const updateReservation = useUpdateReservation()
  const deleteReservation = useDeleteReservation()
  const busy =
    createReservation.isPending || updateReservation.isPending || deleteReservation.isPending

  const reserve = async () => {
    if (!name.trim()) {
      return
    }
    setError(null)
    try {
      const created = await createReservation.mutateAsync({
        itemId: item.id,
        input: { name: name.trim(), note: note.trim() || null },
      })
      setToken(created.manageToken)
      setOpen(false)
    } catch (submitError) {
      if (submitError instanceof ApiError && submitError.code === 'already_reserved') {
        setError(t('reservations.errors.already_reserved'))
      } else {
        setError(apiErrorMessage(submitError, t))
      }
      // Форма остаётся открытой, чтобы показать ошибку.
    }
  }

  const markPurchased = async () => {
    if (!token) {
      return
    }
    setError(null)
    try {
      await updateReservation.mutateAsync({ token, status: 'Purchased' })
      setStatus('Purchased')
    } catch (submitError) {
      handleActionError(submitError)
    }
  }

  const cancel = async () => {
    if (!token || !window.confirm(t('reservations.confirmCancel'))) {
      return
    }
    setError(null)
    try {
      await deleteReservation.mutateAsync(token)
      removeReservation(item.id)
      setToken(null)
    } catch (submitError) {
      handleActionError(submitError)
    }
  }

  // 404 по токену означает, что брони больше нет (позиция/список удалены или бронь снята
  // в другой сессии) — сбрасываем локальную бронь, чтобы не застрять в состоянии «Вы взяли».
  const handleActionError = (submitError: unknown) => {
    if (submitError instanceof ApiError && submitError.status === 404) {
      removeReservation(item.id)
      setToken(null)
    }
    setError(apiErrorMessage(submitError, t))
  }

  if (token) {
    return (
      <div className="mt-auto flex flex-col gap-2">
        <span className="rounded-app bg-primary/15 px-3 py-1 text-center text-sm text-primary">
          {t('publicPage.reservedByYou')}
        </span>
        <div className="flex gap-2">
          <button
            type="button"
            onClick={() => void markPurchased()}
            disabled={busy || status === 'Purchased'}
            className="flex-1 rounded-app border border-border px-3 py-1.5 text-sm hover:bg-border/50 disabled:opacity-50"
          >
            {t('reservation.markPurchased')}
          </button>
          <button
            type="button"
            onClick={() => void cancel()}
            disabled={busy}
            className="flex-1 rounded-app border border-accent/40 px-3 py-1.5 text-sm text-accent hover:bg-accent/10 disabled:opacity-50"
          >
            {t('reservation.cancel')}
          </button>
        </div>
        {error && <p className="text-xs text-accent">{error}</p>}
      </div>
    )
  }

  if (item.isReserved) {
    return (
      <div className="mt-auto flex flex-col gap-2">
        <button
          type="button"
          disabled
          className="cursor-not-allowed rounded-app bg-border/60 px-4 py-2 text-sm text-muted"
        >
          {t('items.reserved')}
        </button>
        {error && <p className="text-xs text-accent">{error}</p>}
      </div>
    )
  }

  if (!open) {
    return (
      <button
        type="button"
        onClick={() => {
          setError(null)
          setOpen(true)
        }}
        className="mt-auto w-full rounded-app border border-primary px-4 py-2 text-sm font-medium text-primary hover:bg-primary/10"
      >
        {t('publicPage.reserve')}
      </button>
    )
  }

  return (
    <div className="mt-auto flex flex-col gap-2">
      <input
        className={fieldClass}
        placeholder={t('reservations.name')}
        value={name}
        onChange={(event) => setName(event.target.value)}
      />
      <input
        className={fieldClass}
        placeholder={t('reservations.note')}
        value={note}
        onChange={(event) => setNote(event.target.value)}
      />
      {error && <p className="text-xs text-accent">{error}</p>}
      <div className="flex gap-2">
        <button
          type="button"
          onClick={() => void reserve()}
          disabled={busy || !name.trim()}
          className="flex-1 rounded-app bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90 disabled:opacity-50"
        >
          {t('publicPage.reserve')}
        </button>
        <button
          type="button"
          onClick={() => {
            setOpen(false)
            setError(null)
          }}
          className="rounded-app border border-border px-4 py-2 text-sm hover:bg-border/50"
        >
          {t('items.cancel')}
        </button>
      </div>
    </div>
  )
}
