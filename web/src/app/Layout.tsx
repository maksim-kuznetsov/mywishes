import { Link, Outlet } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { LanguageSwitcher } from '@/components/LanguageSwitcher'
import { ThemeSwitcher } from '@/components/ThemeSwitcher'

export function Layout() {
  const { t } = useTranslation()

  return (
    <div className="flex min-h-screen flex-col">
      <header className="border-b border-border bg-card/60 backdrop-blur">
        <div className="mx-auto flex w-full max-w-5xl items-center justify-between px-4 py-3">
          <Link to="/" className="flex items-center gap-2 font-semibold">
            <span className="grid h-8 w-8 place-items-center rounded-app bg-primary text-primary-foreground">
              🎁
            </span>
            <span>{t('app.name')}</span>
          </Link>

          <nav className="flex items-center gap-2 text-sm">
            <LanguageSwitcher />
            <ThemeSwitcher />
            <Link to="/login" className="rounded-app px-3 py-1.5 hover:bg-border/50">
              {t('nav.login')}
            </Link>
            <Link
              to="/register"
              className="rounded-app bg-primary px-3 py-1.5 text-primary-foreground hover:opacity-90"
            >
              {t('nav.register')}
            </Link>
          </nav>
        </div>
      </header>

      <main className="mx-auto w-full max-w-5xl flex-1 px-4 py-8">
        <Outlet />
      </main>

      <footer className="border-t border-border py-6 text-center text-xs text-muted">
        {t('app.name')} · {t('app.tagline')}
      </footer>
    </div>
  )
}
