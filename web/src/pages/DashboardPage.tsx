import { useState } from 'react'
import { Link } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { apiErrorMessage } from '@/lib/errorText'
import { toWishlistInput, type WishlistFormValues } from '@/features/wishlists/forms'
import { WishlistForm } from '@/features/wishlists/WishlistForm'
import { publicUrl } from '@/features/wishlists/types'
import { useCreateWishlist, useDeleteWishlist, useWishlists } from '@/features/wishlists/queries'

const emptyValues: WishlistFormValues = {
  title: '',
  description: '',
  occasionType: 'Birthday',
  birthdayDate: '',
  visibility: 'Unlisted',
  themePreset: 'minimalism',
}

export function DashboardPage() {
  const { t } = useTranslation()
  const { data, isLoading, error: loadError } = useWishlists()
  const createMutation = useCreateWishlist()
  const deleteMutation = useDeleteWishlist()

  const [showForm, setShowForm] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [listError, setListError] = useState<string | null>(null)

  const handleCreate = async (values: WishlistFormValues) => {
    setError(null)
    try {
      await createMutation.mutateAsync(toWishlistInput(values))
      setShowForm(false)
    } catch (submitError) {
      setError(apiErrorMessage(submitError, t))
    }
  }

  const handleDelete = async (id: string) => {
    if (!window.confirm(t('dashboard.confirmDelete'))) {
      return
    }
    setListError(null)
    try {
      await deleteMutation.mutateAsync(id)
    } catch (submitError) {
      setListError(apiErrorMessage(submitError, t))
    }
  }

  return (
    <div className="flex flex-col gap-6">
      <div className="flex items-center justify-between">
        <h1 className="text-2xl font-semibold">{t('dashboard.title')}</h1>
        <button
          type="button"
          onClick={() => setShowForm((visible) => !visible)}
          className="rounded-app bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90"
        >
          {t('dashboard.create')}
        </button>
      </div>

      {showForm && (
        <div className="rounded-app border border-border bg-card p-6">
          <WishlistForm
            defaultValues={emptyValues}
            submitLabel={t('dashboard.create')}
            isSubmitting={createMutation.isPending}
            error={error}
            onSubmit={handleCreate}
          />
        </div>
      )}

      {isLoading ? (
        <p className="text-center text-sm text-muted">{t('common.loading')}</p>
      ) : loadError ? (
        <p className="rounded-app border border-dashed border-accent/40 p-8 text-center text-sm text-accent">
          {apiErrorMessage(loadError, t)}
        </p>
      ) : !data || data.length === 0 ? (
        <p className="rounded-app border border-dashed border-border p-8 text-center text-sm text-muted">
          {t('dashboard.empty')}
        </p>
      ) : (
        <>
          {listError && (
            <p className="rounded-app border border-accent/40 bg-accent/10 px-3 py-2 text-xs text-accent">
              {listError}
            </p>
          )}
          <ul className="flex flex-col gap-4">
          {data.map((list) => (
            <li key={list.id} className="rounded-app border border-border bg-card p-5">
              <div className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
                <div className="min-w-0">
                  <Link
                    to={`/app/lists/${list.id}`}
                    className="text-lg font-semibold hover:text-primary hover:underline"
                  >
                    {list.title}
                  </Link>
                  <p className="mt-1 text-sm text-muted">
                    {t(`occasions.${list.occasionType}`)}
                    {list.birthdayDate ? ` · ${list.birthdayDate}` : ''}
                  </p>
                  <p className="mt-2 text-sm text-muted">
                    {t('dashboard.itemsCount', { count: list.itemCount })}
                    {!list.hideReservationsFromOwner && (
                      <> · {t('dashboard.reservedCount', { count: list.reservedCount })}</>
                    )}
                  </p>
                  <p className="mt-1 break-all text-sm text-muted">{publicUrl(list.slug)}</p>
                </div>

                <div className="flex shrink-0 flex-row gap-2 sm:flex-col">
                  <Link
                    to={`/app/lists/${list.id}`}
                    className="rounded-app border border-border px-3 py-1.5 text-center text-sm hover:bg-border/50"
                  >
                    {t('dashboard.open')}
                  </Link>
                  <button
                    type="button"
                    onClick={() => void handleDelete(list.id)}
                    className="rounded-app border border-accent/40 px-3 py-1.5 text-sm text-accent hover:bg-accent/10"
                  >
                    {t('dashboard.delete')}
                  </button>
                </div>
              </div>
            </li>
          ))}
          </ul>
        </>
      )}
    </div>
  )
}
