import { Suspense } from 'react'
import { Link, Outlet } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { LanguageSwitcher } from '@/components/LanguageSwitcher'
import { PwaInstallPrompt } from '@/components/PwaInstallPrompt'
import { PwaUpdatePrompt } from '@/components/PwaUpdatePrompt'
import { ThemeSwitcher } from '@/components/ThemeSwitcher'
import { useAuth } from '@/features/auth/AuthProvider'
import { usePwa } from '@/pwa/PwaProvider'

export function Layout() {
  const { t } = useTranslation()
  const { user, isLoading, logout } = useAuth()
  const { isOnline } = usePwa()

  const handleLogout = () => {
    void logout().catch(() => {
      // Проглатываем reject, чтобы не было непойманного исключения; сессия остаётся.
    })
  }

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

          <nav className="flex flex-wrap items-center justify-end gap-2 text-sm">
            <LanguageSwitcher />
            <ThemeSwitcher />

            {isLoading ? null : user ? (
              <>
                <Link to="/app" className="rounded-app px-3 py-1.5 hover:bg-border/50">
                  {t('nav.dashboard')}
                </Link>
                <span className="hidden text-muted sm:inline">{user.displayName}</span>
                <button
                  type="button"
                  onClick={handleLogout}
                  className="rounded-app border border-border px-3 py-1.5 hover:bg-border/50"
                >
                  {t('nav.logout')}
                </button>
              </>
            ) : (
              <>
                <Link to="/login" className="rounded-app px-3 py-1.5 hover:bg-border/50">
                  {t('nav.login')}
                </Link>
                <Link
                  to="/register"
                  className="rounded-app bg-primary px-3 py-1.5 text-primary-foreground hover:opacity-90"
                >
                  {t('nav.register')}
                </Link>
              </>
            )}
          </nav>
        </div>
      </header>

      <div className="mx-auto w-full max-w-5xl space-y-3 px-4 pt-4">
        {!isOnline && (
          <div className="rounded-app border border-border bg-card p-3 text-sm">
            {t('pwa.offlineBanner')}
          </div>
        )}
        <PwaInstallPrompt />
        <PwaUpdatePrompt />
      </div>

      <main className="mx-auto w-full max-w-5xl flex-1 px-4 py-8">
        <Suspense fallback={<p className="py-16 text-center text-sm text-muted">{t('common.loading')}</p>}>
          <Outlet />
        </Suspense>
      </main>

      <footer className="border-t border-border py-6 text-center text-xs text-muted">
        {t('app.name')} · {t('app.tagline')}
      </footer>
    </div>
  )
}
