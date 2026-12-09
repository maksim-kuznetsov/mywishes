import { useTranslation } from 'react-i18next'

/**
 * Офлайн-оболочка: рендерится без провайдеров и роутера, когда приложение
 * открыто без сети, и не обращается к API.
 */
export function OfflineApp() {
  const { t } = useTranslation()

  return (
    <main className="flex min-h-screen items-center justify-center p-4">
      <section className="w-full max-w-md rounded-app border border-border bg-card p-6 text-center">
        <h1 className="text-lg font-semibold">{t('pwa.offlineTitle')}</h1>
        <p className="mt-2 text-sm text-muted">{t('pwa.offlineText')}</p>
        <button
          type="button"
          onClick={() => window.location.reload()}
          className="mt-4 rounded-app bg-primary px-4 py-2 text-primary-foreground hover:opacity-90"
        >
          {t('pwa.offlineRetry')}
        </button>
      </section>
    </main>
  )
}
