import { useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { ApiError } from '@/lib/apiClient'
import { apiErrorMessage } from '@/lib/errorText'
import { useDeleteReservation, useReservation, useUpdateReservation } from '@/features/reservations/queries'

export function ManageReservationPage() {
  const { t } = useTranslation()
  const { token = '' } = useParams<{ token: string }>()
  const { data, isLoading, error } = useReservation(token)
  const updateReservation = useUpdateReservation()
  const deleteReservation = useDeleteReservation()
  const [cancelled, setCancelled] = useState(false)
  const [actionError, setActionError] = useState<string | null>(null)

  if (cancelled) {
    return (
      <div className="mx-auto max-w-md py-16 text-center">
        <p className="text-muted">{t('reservations.cancelled')}</p>
        <Link to="/" className="mt-4 inline-block text-primary hover:underline">
          {t('common.backHome')}
        </Link>
      </div>
    )
  }

  if (isLoading) {
    return <p className="py-16 text-center text-sm text-muted">{t('common.loading')}</p>
  }

  if (error || !data) {
    const notFound = error instanceof ApiError && error.status === 404
    return (
      <div className="mx-auto max-w-md py-16 text-center">
        <p className="text-muted">{notFound ? t('reservation.notFound') : t('errors.generic')}</p>
        <Link to="/" className="mt-4 inline-block text-primary hover:underline">
          {t('common.backHome')}
        </Link>
      </div>
    )
  }

  const cancel = async () => {
    if (!window.confirm(t('reservations.confirmCancel'))) {
      return
    }
    setActionError(null)
    try {
      await deleteReservation.mutateAsync(token)
      setCancelled(true)
    } catch (submitError) {
      setActionError(apiErrorMessage(submitError, t))
    }
  }

  const markPurchased = async () => {
    setActionError(null)
    try {
      await updateReservation.mutateAsync({ token, status: 'Purchased' })
    } catch (submitError) {
      setActionError(apiErrorMessage(submitError, t))
    }
  }

  return (
    <div className="mx-auto flex max-w-md flex-col gap-6">
      <h1 className="text-2xl font-semibold">{t('reservation.title')}</h1>

      <div className="flex flex-col gap-1 rounded-app border border-border bg-card p-5">
        <p className="font-medium">{t('reservation.forItem', { title: data.itemTitle })}</p>
        <p className="text-xs text-muted">{t('reservation.listTitle', { title: data.wishlistTitle })}</p>
        <dl className="mt-3 flex flex-col gap-1 text-sm">
          <div className="flex gap-2">
            <dt className="text-muted">{t('reservations.name')}:</dt>
            <dd>{data.reserverName}</dd>
          </div>
          <div className="flex gap-2">
            <dt className="text-muted">{t('reservation.status')}:</dt>
            <dd>
              {data.status === 'Purchased'
                ? t('reservation.statusPurchased')
                : t('reservation.statusReserved')}
            </dd>
          </div>
        </dl>
      </div>

      {actionError && (
        <p className="rounded-app border border-accent/40 bg-accent/10 px-3 py-2 text-xs text-accent">
          {actionError}
        </p>
      )}

      <div className="flex gap-3">
        <button
          type="button"
          onClick={() => void markPurchased()}
          disabled={updateReservation.isPending || data.status === 'Purchased'}
          className="flex-1 rounded-app bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90 disabled:opacity-50"
        >
          {t('reservation.markPurchased')}
        </button>
        <button
          type="button"
          onClick={() => void cancel()}
          disabled={deleteReservation.isPending}
          className="flex-1 rounded-app border border-accent/40 px-4 py-2 text-sm text-accent hover:bg-accent/10 disabled:opacity-50"
        >
          {t('reservation.cancel')}
        </button>
      </div>
    </div>
  )
}
