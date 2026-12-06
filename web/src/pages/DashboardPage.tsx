import { useTranslation } from 'react-i18next'

export function DashboardPage() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col gap-6">
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-semibold">{t('dashboard.title')}</h1>
        <button
          type="button"
          className="rounded-app bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90"
        >
          {t('dashboard.create')}
        </button>
      </div>

      {/* TODO(Этап 2): список вишлистов из /api/wishlists */}
      <p className="rounded-app border border-dashed border-border p-8 text-center text-sm text-muted">
        {t('dashboard.empty')}
      </p>
    </div>
  )
}
