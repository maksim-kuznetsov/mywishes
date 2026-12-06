import { useParams } from 'react-router-dom'
import { useTranslation } from 'react-i18next'

export function PublicWishlistPage() {
  const { t } = useTranslation()
  const { slug } = useParams<{ slug: string }>()

  return (
    <div className="flex flex-col gap-6">
      <header className="flex flex-col gap-2">
        <span className="text-xs uppercase tracking-wide text-muted">{t('dashboard.openPublic')}</span>
        <h1 className="text-3xl font-bold">{slug}</h1>
        <p className="text-sm text-muted">{t('publicPage.reserved')}: 0</p>
      </header>

      {/* TODO(Этап 3): GET /api/public/wishlists/{slug} — обезличенный вид, isReserved без имён */}
      <p className="rounded-app border border-dashed border-border p-8 text-center text-sm text-muted">
        {t('common.loading')}
      </p>
    </div>
  )
}
