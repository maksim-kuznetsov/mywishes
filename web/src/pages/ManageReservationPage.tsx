import { useParams } from 'react-router-dom'
import { useTranslation } from 'react-i18next'

export function ManageReservationPage() {
  const { t } = useTranslation()
  const { token } = useParams<{ token: string }>()

  return (
    <div className="mx-auto flex max-w-md flex-col gap-6">
      <h1 className="text-2xl font-semibold">{t('reservation.title')}</h1>
      <p className="text-xs text-muted break-all">Token: {token}</p>

      {/* TODO(Этап 4): GET/PATCH/DELETE /api/public/reservations/{token} */}
      <div className="flex gap-3">
        <button
          type="button"
          className="flex-1 rounded-app bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90"
        >
          {t('reservation.markPurchased')}
        </button>
        <button
          type="button"
          className="flex-1 rounded-app border border-border px-4 py-2 text-sm font-medium hover:bg-border/50"
        >
          {t('reservation.cancel')}
        </button>
      </div>
    </div>
  )
}
