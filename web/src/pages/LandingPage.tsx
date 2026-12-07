import { Link } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { useAuth } from '@/features/auth/AuthProvider'
import { apiErrorMessage } from '@/lib/errorText'
import { useWishlists } from '@/features/wishlists/queries'

const features = [
  { titleKey: 'landing.feature1Title', textKey: 'landing.feature1Text', icon: '🔗' },
  { titleKey: 'landing.feature2Title', textKey: 'landing.feature2Text', icon: '🚫' },
  { titleKey: 'landing.feature3Title', textKey: 'landing.feature3Text', icon: '🤫' },
] as const

// shortcut: режем до 5 на клиенте, серверный limit — когда списков станет много
const RECENT_LIMIT = 5

function RecentWishlists() {
  const { t } = useTranslation()
  const { data, isLoading, error } = useWishlists()

  return (
    <section aria-label={t('landing.recentTitle')} className="flex flex-col gap-3">
      <div className="flex items-center justify-between">
        <h2 className="text-lg font-semibold">{t('landing.recentTitle')}</h2>
        <Link to="/app" className="text-sm text-primary hover:underline">
          {t('landing.allLists')}
        </Link>
      </div>

      {data && data.length > 0 ? (
        <ul className="flex flex-col gap-3">
          {data.slice(0, RECENT_LIMIT).map((list) => (
            <li key={list.id} className="rounded-app border border-border bg-card p-4">
              <Link
                to={`/app/lists/${list.id}`}
                className="font-semibold hover:text-primary hover:underline"
              >
                {list.title}
              </Link>
              <p className="mt-1 text-xs text-muted">
                {t(`occasions.${list.occasionType}`)}
                {list.birthdayDate ? ` · ${list.birthdayDate}` : ''}
                {' · '}
                {t('dashboard.itemsCount', { count: list.itemCount })}
              </p>
            </li>
          ))}
        </ul>
      ) : isLoading ? (
        <p className="rounded-app border border-dashed border-border p-6 text-center text-sm text-muted">
          {t('common.loading')}
        </p>
      ) : error ? (
        <p className="rounded-app border border-dashed border-accent/40 p-6 text-center text-sm text-accent">
          {apiErrorMessage(error, t)}
        </p>
      ) : (
        <p className="rounded-app border border-dashed border-border p-6 text-center text-sm text-muted">
          {t('landing.noLists')}
        </p>
      )}
    </section>
  )
}

export function LandingPage() {
  const { t } = useTranslation()
  const { user } = useAuth()

  return (
    <div className="flex flex-col gap-16">
      {user && <RecentWishlists />}

      <section className="flex flex-col items-center gap-6 pt-8 text-center">
        <span className="rounded-full border border-border bg-card px-4 py-1 text-xs text-muted">
          {t('app.tagline')}
        </span>
        <h1 className="max-w-2xl text-4xl font-bold tracking-tight sm:text-5xl">
          {t('landing.title')}
        </h1>
        <p className="max-w-xl text-muted">{t('landing.subtitle')}</p>
        <Link
          to={user ? '/app' : '/register'}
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
