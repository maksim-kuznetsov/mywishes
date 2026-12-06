import { useEffect, useState } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { ApiError } from '@/lib/apiClient'
import { usePublicWishlist } from '@/features/public/queries'
import type { PublicWishItem } from '@/features/public/types'

const themeClasses: Record<string, string> = {
  minimalism: '',
  festive: 'bg-gradient-to-b from-fuchsia-50 to-rose-50 dark:from-fuchsia-950/20 dark:to-rose-950/10',
  warm: 'bg-gradient-to-b from-amber-50 to-orange-50 dark:from-amber-950/20 dark:to-orange-950/10',
}

function useNoindex(noindex: boolean) {
  useEffect(() => {
    if (!noindex) {
      return
    }
    const meta = document.createElement('meta')
    meta.name = 'robots'
    meta.content = 'noindex'
    document.head.appendChild(meta)
    return () => {
      document.head.removeChild(meta)
    }
  }, [noindex])
}

function formatPrice(price: number, currency: string): string {
  try {
    return new Intl.NumberFormat(undefined, { style: 'currency', currency }).format(price)
  } catch {
    return `${price} ${currency}`
  }
}

function ReserveButton({ item, onNotify }: { item: PublicWishItem; onNotify: () => void }) {
  const { t } = useTranslation()
  return (
    <button
      type="button"
      disabled={item.isReserved}
      onClick={onNotify}
      className="mt-auto rounded-app bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90 disabled:cursor-not-allowed disabled:opacity-40"
    >
      {item.isReserved ? t('items.reserved') : t('publicPage.reserve')}
    </button>
  )
}

export function PublicWishlistPage() {
  const { t } = useTranslation()
  const { slug = '' } = useParams<{ slug: string }>()
  const { data, isLoading, error } = usePublicWishlist(slug)
  const [notice, setNotice] = useState(false)

  useNoindex(data?.visibility === 'Unlisted')

  if (isLoading) {
    return <p className="py-16 text-center text-sm text-muted">{t('common.loading')}</p>
  }

  if (error || !data) {
    const notFound = error instanceof ApiError && error.status === 404
    return (
      <div className="py-24 text-center">
        <p className="text-lg font-semibold">
          {notFound ? t('publicPage.notFound') : t('errors.generic')}
        </p>
        <Link to="/" className="mt-4 inline-block text-primary hover:underline">
          {t('common.backHome')}
        </Link>
      </div>
    )
  }

  const countdown =
    data.daysUntil == null
      ? null
      : data.daysUntil === 0
        ? t('publicPage.today')
        : data.daysUntil > 0
          ? t('publicPage.daysUntil', { count: data.daysUntil })
          : null

  return (
    <div className={`-mx-4 rounded-app px-4 py-6 ${themeClasses[data.themePreset] ?? ''}`}>
      <header className="mb-8 flex flex-col items-center gap-2 text-center">
        <span className="text-xs uppercase tracking-wide text-muted">
          {t(`occasions.${data.occasionType}`)}
        </span>
        <h1 className="text-3xl font-bold sm:text-4xl">{data.title}</h1>
        {data.ownerName && (
          <p className="text-sm text-muted">{t('publicPage.by', { name: data.ownerName })}</p>
        )}
        {countdown && (
          <p className="rounded-full bg-primary/15 px-3 py-1 text-sm text-primary">{countdown}</p>
        )}
        <p className="text-xs text-muted">
          {t('dashboard.itemsCount', { count: data.itemCount })} ·{' '}
          {t('dashboard.reservedCount', { count: data.reservedCount })}
        </p>
      </header>

      {data.items.length === 0 ? (
        <p className="rounded-app border border-dashed border-border p-8 text-center text-sm text-muted">
          {t('publicPage.empty')}
        </p>
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2">
          {data.items.map((item) => (
            <li
              key={item.id}
              className="flex flex-col gap-3 rounded-app border border-border bg-card p-4"
            >
              {item.imageUrl && (
                <img src={item.imageUrl} alt="" className="h-40 w-full rounded-app object-cover" />
              )}

              <div className="flex items-start justify-between gap-2">
                <h2 className="font-semibold">{item.title}</h2>
                <span
                  className={
                    item.isReserved
                      ? 'shrink-0 rounded-full bg-primary/15 px-2 py-0.5 text-xs text-primary'
                      : 'shrink-0 rounded-full bg-border/60 px-2 py-0.5 text-xs'
                  }
                >
                  {item.isReserved ? t('items.reserved') : t('items.free')}
                </span>
              </div>

              {item.description && <p className="text-sm text-muted">{item.description}</p>}

              <div className="flex flex-wrap items-center gap-3 text-xs text-muted">
                <span>{t(`priorities.${item.priority}`)}</span>
                {item.price != null && <span>{formatPrice(item.price, item.currency)}</span>}
                {item.url && (
                  <a
                    href={item.url}
                    target="_blank"
                    rel="noreferrer"
                    className="text-primary hover:underline"
                  >
                    {t('items.url')} ↗
                  </a>
                )}
              </div>

              <ReserveButton item={item} onNotify={() => setNotice(true)} />
            </li>
          ))}
        </ul>
      )}

      {notice && <p className="mt-6 text-center text-sm text-muted">{t('publicPage.comingSoon')}</p>}
    </div>
  )
}
