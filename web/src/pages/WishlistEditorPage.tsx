import { useState, type ReactNode } from 'react'
import { Link, useParams } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { QRCodeSVG } from 'qrcode.react'
import { ApiError } from '@/lib/apiClient'
import { apiErrorMessage } from '@/lib/errorText'
import { shareLink } from '@/lib/share'
import { WishlistForm } from '@/features/wishlists/WishlistForm'
import { WishItemForm } from '@/features/wishlists/WishItemForm'
import {
  itemToFormValues,
  toItemInput,
  toWishlistInput,
  type WishItemFormValues,
  type WishlistFormValues,
} from '@/features/wishlists/forms'
import { publicUrl, type WishlistDetail } from '@/features/wishlists/types'
import {
  useCreateItem,
  useDeleteItem,
  useRegenerateSlug,
  useReorderItems,
  useUpdateItem,
  useUpdateWishlist,
  useWishlist,
} from '@/features/wishlists/queries'

function toFormValues(list: WishlistDetail): WishlistFormValues {
  return {
    title: list.title,
    description: list.description ?? '',
    occasionType: list.occasionType,
    birthdayDate: list.birthdayDate ?? '',
    visibility: list.visibility,
    themePreset: list.themePreset,
  }
}

function Card({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="rounded-app border border-border bg-card p-6">
      <h2 className="mb-4 text-lg font-semibold">{title}</h2>
      {children}
    </section>
  )
}

export function WishlistEditorPage() {
  const { t } = useTranslation()
  const { id = '' } = useParams<{ id: string }>()

  const { data, isLoading, error } = useWishlist(id)
  const updateList = useUpdateWishlist(id)
  const regenerateSlug = useRegenerateSlug(id)
  const createItem = useCreateItem(id)
  const updateItem = useUpdateItem(id)
  const deleteItem = useDeleteItem(id)
  const reorderItems = useReorderItems(id)

  const [settingsError, setSettingsError] = useState<string | null>(null)
  const [saved, setSaved] = useState(false)
  const [showSettings, setShowSettings] = useState(false)
  const [hideOverride, setHideOverride] = useState<boolean | null>(null)
  const [copied, setCopied] = useState(false)
  const [addingItem, setAddingItem] = useState(false)
  const [editingItemId, setEditingItemId] = useState<string | null>(null)
  const [itemError, setItemError] = useState<string | null>(null)
  const [linkError, setLinkError] = useState<string | null>(null)

  if (isLoading) {
    return <p className="py-16 text-center text-sm text-muted">{t('common.loading')}</p>
  }

  if (error || !data) {
    const notFound = error instanceof ApiError && error.status === 404
    return (
      <div className="py-16 text-center">
        <p className="text-muted">{notFound ? t('wishlist.notFound') : t('errors.generic')}</p>
        <Link to="/app" className="mt-4 inline-block text-primary hover:underline">
          {t('nav.dashboard')}
        </Link>
      </div>
    )
  }

  const hideReservations = hideOverride ?? data.hideReservationsFromOwner

  const handleSaveSettings = async (values: WishlistFormValues) => {
    setSettingsError(null)
    setSaved(false)
    try {
      await updateList.mutateAsync({
        ...toWishlistInput(values),
        hideReservationsFromOwner: hideReservations,
      })
      setSaved(true)
    } catch (submitError) {
      setSettingsError(apiErrorMessage(submitError, t))
    }
  }

  const handleShare = async () => {
    const result = await shareLink({
      title: data.title,
      text: t('wishlist.shareText', { title: data.title }),
      url: publicUrl(data.slug),
    })
    if (result === 'copied') {
      setCopied(true)
      window.setTimeout(() => setCopied(false), 1500)
    }
  }

  const handleAddItem = async (values: WishItemFormValues) => {
    setItemError(null)
    try {
      await createItem.mutateAsync(toItemInput(values))
      setAddingItem(false)
    } catch (submitError) {
      setItemError(apiErrorMessage(submitError, t))
    }
  }

  const handleUpdateItem = async (itemId: string, currency: string, values: WishItemFormValues) => {
    setItemError(null)
    try {
      await updateItem.mutateAsync({ itemId, input: toItemInput(values, currency) })
      setEditingItemId(null)
    } catch (submitError) {
      setItemError(apiErrorMessage(submitError, t))
    }
  }

  const handleRegenerate = async () => {
    setLinkError(null)
    try {
      await regenerateSlug.mutateAsync()
    } catch (submitError) {
      setLinkError(apiErrorMessage(submitError, t))
    }
  }

  const handleDeleteItem = async (itemId: string) => {
    if (!window.confirm(t('items.confirmDelete'))) {
      return
    }
    setItemError(null)
    try {
      await deleteItem.mutateAsync(itemId)
    } catch (submitError) {
      setItemError(apiErrorMessage(submitError, t))
    }
  }

  const move = (index: number, direction: number) => {
    const target = index + direction
    if (target < 0 || target >= data.items.length) {
      return
    }
    const ids = data.items.map((item) => item.id)
    ;[ids[index], ids[target]] = [ids[target], ids[index]]
    setItemError(null)
    reorderItems.mutate(ids, {
      onError: (submitError) => setItemError(apiErrorMessage(submitError, t)),
    })
  }

  return (
    <div className="flex flex-col gap-6">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h1 className="text-2xl font-semibold">{data.title}</h1>
        <Link to="/app" className="text-sm text-primary hover:underline">
          ← {t('nav.dashboard')}
        </Link>
      </div>

      <Card title={t('wishlist.share')}>
        <div className="flex flex-wrap items-center gap-2">
          <code className="min-w-0 flex-1 basis-full break-all rounded-app border border-border bg-background px-3 py-2 text-xs sm:basis-0">
            {publicUrl(data.slug)}
          </code>
          <button
            type="button"
            onClick={() => void handleShare()}
            className="rounded-app border border-border px-3 py-2 text-sm hover:bg-border/50"
          >
            {copied ? t('wishlist.copied') : t('wishlist.shareAction')}
          </button>
          <button
            type="button"
            onClick={() => void handleRegenerate()}
            disabled={regenerateSlug.isPending}
            className="rounded-app border border-border px-3 py-2 text-sm hover:bg-border/50 disabled:opacity-50"
          >
            {t('wishlist.regenerate')}
          </button>
        </div>
        {linkError && <p className="mt-2 text-xs text-accent">{linkError}</p>}
        <p className="mt-2 text-xs text-muted">
          {t('dashboard.itemsCount', { count: data.itemCount })}
          {!data.hideReservationsFromOwner && (
            <> · {t('dashboard.reservedCount', { count: data.reservedCount })}</>
          )}
        </p>

        <div className="mt-4 flex items-center gap-4">
          <div className="rounded-app bg-white p-2">
            <QRCodeSVG value={publicUrl(data.slug)} size={96} />
          </div>
          <p className="max-w-xs text-xs text-muted">{t('wishlist.qrHint')}</p>
        </div>
      </Card>

      <section className="rounded-app border border-border bg-card">
        <h2 className="text-lg font-semibold">
          <button
            type="button"
            aria-expanded={showSettings}
            onClick={() => setShowSettings((visible) => !visible)}
            className="flex w-full items-center justify-between p-6 text-left"
          >
            {t('wishlist.settings')}
            <span aria-hidden="true" className="text-muted">
              {showSettings ? '▾' : '▸'}
            </span>
          </button>
        </h2>
        {showSettings && (
          <div className="px-6 pb-6">
            <WishlistForm
              defaultValues={toFormValues(data)}
              submitLabel={saved ? t('wishlist.saved') : t('wishlist.save')}
              isSubmitting={updateList.isPending}
              error={settingsError}
              onSubmit={handleSaveSettings}
            />
            <label className="mt-4 flex items-center gap-2 text-sm">
              <input
                type="checkbox"
                checked={hideReservations}
                onChange={(event) => setHideOverride(event.target.checked)}
              />
              <span>{t('wishlist.hideReservations')}</span>
            </label>
          </div>
        )}
      </section>

      <Card title={t('wishlist.items')}>
        <div className="flex flex-col gap-4">
          {data.items.length === 0 && !addingItem ? (
            <p className="rounded-app border border-dashed border-border p-6 text-center text-sm text-muted">
              {t('items.empty')}
            </p>
          ) : (
            <ul className="flex flex-col gap-3">
              {data.items.map((item, index) => (
                <li key={item.id} className="rounded-app border border-border p-4">
                  {editingItemId === item.id ? (
                    <WishItemForm
                      defaultValues={itemToFormValues(item)}
                      submitLabel={t('items.save')}
                      isSubmitting={updateItem.isPending}
                      error={itemError}
                      onSubmit={(values) => void handleUpdateItem(item.id, item.currency, values)}
                      onCancel={() => setEditingItemId(null)}
                    />
                  ) : (
                    <div className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
                      <div className="min-w-0">
                        <p className="font-medium">{item.title}</p>
                        <div className="mt-1 flex flex-wrap items-center gap-2 text-sm text-muted">
                          <span>{t(`priorities.${item.priority}`)}</span>
                          {item.price != null && (
                            <span>
                              · {item.price} {item.currency}
                            </span>
                          )}
                          {!data.hideReservationsFromOwner && (
                            <span
                              className={
                                item.isReserved
                                  ? 'rounded-full bg-primary/15 px-2 py-0.5 text-primary'
                                  : 'rounded-full bg-border/60 px-2 py-0.5'
                              }
                            >
                              {item.isReserved ? t('items.reserved') : t('items.free')}
                            </span>
                          )}
                        </div>
                        {item.url && (
                          <a
                            href={item.url}
                            target="_blank"
                            rel="noreferrer"
                            className="mt-1 block truncate text-sm text-primary hover:underline"
                          >
                            {item.url}
                          </a>
                        )}
                      </div>

                      <div className="flex shrink-0 items-center gap-1">
                        <button
                          type="button"
                          aria-label={t('items.moveUp')}
                          onClick={() => move(index, -1)}
                          disabled={index === 0}
                          className="rounded-app border border-border px-2 py-1 text-xs disabled:opacity-30"
                        >
                          ↑
                        </button>
                        <button
                          type="button"
                          aria-label={t('items.moveDown')}
                          onClick={() => move(index, 1)}
                          disabled={index === data.items.length - 1}
                          className="rounded-app border border-border px-2 py-1 text-xs disabled:opacity-30"
                        >
                          ↓
                        </button>
                        <button
                          type="button"
                          onClick={() => {
                            setItemError(null)
                            setEditingItemId(item.id)
                          }}
                          className="rounded-app border border-border px-3 py-1.5 text-sm hover:bg-border/50"
                        >
                          {t('items.edit')}
                        </button>
                        <button
                          type="button"
                          onClick={() => void handleDeleteItem(item.id)}
                          className="rounded-app border border-accent/40 px-3 py-1.5 text-sm text-accent hover:bg-accent/10"
                        >
                          {t('items.delete')}
                        </button>
                      </div>
                    </div>
                  )}
                </li>
              ))}
            </ul>
          )}

          {itemError && !addingItem && editingItemId === null && (
            <p className="rounded-app border border-accent/40 bg-accent/10 px-3 py-2 text-xs text-accent">
              {itemError}
            </p>
          )}

          {addingItem ? (
            <div className="rounded-app border border-border p-4">
              <WishItemForm
                defaultValues={itemToFormValues()}
                submitLabel={t('items.add')}
                isSubmitting={createItem.isPending}
                error={itemError}
                onSubmit={handleAddItem}
                onCancel={() => {
                  setItemError(null)
                  setAddingItem(false)
                }}
              />
            </div>
          ) : (
            <button
              type="button"
              onClick={() => {
                setItemError(null)
                setAddingItem(true)
              }}
              className="self-start rounded-app bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90"
            >
              {t('items.add')}
            </button>
          )}
        </div>
      </Card>
    </div>
  )
}
