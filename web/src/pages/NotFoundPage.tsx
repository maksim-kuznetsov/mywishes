import { Link } from 'react-router-dom'
import { useTranslation } from 'react-i18next'

export function NotFoundPage() {
  const { t } = useTranslation()

  return (
    <div className="flex flex-col items-center gap-4 py-24 text-center">
      <p className="text-5xl font-bold">404</p>
      <h1 className="text-xl font-semibold">{t('common.notFound')}</h1>
      <Link to="/" className="rounded-app bg-primary px-4 py-2 text-sm text-primary-foreground">
        {t('common.backHome')}
      </Link>
    </div>
  )
}
