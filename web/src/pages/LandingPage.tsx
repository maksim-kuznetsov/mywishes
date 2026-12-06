import { Link } from 'react-router-dom'
import { useTranslation } from 'react-i18next'

const features = [
  { titleKey: 'landing.feature1Title', textKey: 'landing.feature1Text', icon: '🔗' },
  { titleKey: 'landing.feature2Title', textKey: 'landing.feature2Text', icon: '🚫' },
  { titleKey: 'landing.feature3Title', textKey: 'landing.feature3Text', icon: '🤫' },
] as const

export function LandingPage() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col gap-16">
      <section className="flex flex-col items-center gap-6 pt-8 text-center">
        <span className="rounded-full border border-border bg-card px-4 py-1 text-xs text-muted">
          {t('app.tagline')}
        </span>
        <h1 className="max-w-2xl text-4xl font-bold tracking-tight sm:text-5xl">
          {t('landing.title')}
        </h1>
        <p className="max-w-xl text-muted">{t('landing.subtitle')}</p>
        <Link
          to="/register"
          className="rounded-app bg-primary px-6 py-3 font-medium text-primary-foreground hover:opacity-90"
        >
          {t('landing.cta')}
        </Link>
      </section>

      <section className="grid gap-6 sm:grid-cols-3">
        {features.map((feature) => (
          <article key={feature.titleKey} className="rounded-app border border-border bg-card p-6">
            <div className="mb-3 text-2xl">{feature.icon}</div>
            <h2 className="mb-1 font-semibold">{t(feature.titleKey)}</h2>
            <p className="text-sm text-muted">{t(feature.textKey)}</p>
          </article>
        ))}
      </section>
    </div>
  )
}
