import { useState, type ChangeEvent, type ClipboardEvent } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useTranslation } from 'react-i18next'
import { apiErrorMessage } from '@/lib/errorText'
import { ApiError } from '@/lib/apiClient'
import { extractUrl } from '@/lib/extractUrl'
import { uploadImage } from '@/features/uploads/api'
import { useResolveProduct } from '@/features/products/queries'
import { applyResolved } from '@/features/products/fill'
import { priorities } from './types'
import { wishItemFormSchema, type WishItemFormValues } from './forms'

type Props = {
  defaultValues: WishItemFormValues
  submitLabel: string
  isSubmitting?: boolean
  error?: string | null
  onSubmit: (values: WishItemFormValues) => void | Promise<void>
  onCancel?: () => void
}

const fieldClass =
  'rounded-app border border-border bg-card px-3 py-2 text-sm outline-none focus:border-primary'

type ResolveMessage = { kind: 'empty' | 'error' | 'otherCurrency'; text: string }

export function WishItemForm({
  defaultValues,
  submitLabel,
  isSubmitting,
  error,
  onSubmit,
  onCancel,
}: Props) {
  const { t } = useTranslation()
  const {
    register,
    handleSubmit,
    control,
    setValue,
    getValues,
    formState: { errors },
  } = useForm<WishItemFormValues>({
    resolver: zodResolver(wishItemFormSchema),
    defaultValues,
  })

  const resolveProduct = useResolveProduct()
  const [resolving, setResolving] = useState(false)
  const [resolveMessage, setResolveMessage] = useState<ResolveMessage | null>(null)
  const [resolveHidden, setResolveHidden] = useState(false)
  const [uploading, setUploading] = useState(false)
  const [uploadError, setUploadError] = useState<string | null>(null)
  const url = useWatch({ control, name: 'url' })
  const imageUrl = useWatch({ control, name: 'imageUrl' })

  // Магазины кладут в буфер описание вместе со ссылкой — оставляем только URL.
  const onUrlPaste = (event: ClipboardEvent<HTMLInputElement>) => {
    const extracted = extractUrl(event.clipboardData.getData('text'))
    if (!extracted) {
      return
    }
    event.preventDefault()
    setValue('url', extracted, { shouldDirty: true })
    setResolveMessage(null)
  }

  const onResolve = async () => {
    const raw = getValues('url')?.trim()
    if (!raw) {
      return
    }
    const currentUrl = extractUrl(raw) ?? raw
    if (currentUrl !== raw) {
      setValue('url', currentUrl, { shouldDirty: true })
    }

    setResolving(true)
    setResolveMessage(null)
    try {
      const resolved = await resolveProduct.mutateAsync(currentUrl)

      if (!resolved.resolved) {
        setResolveMessage({ kind: 'empty', text: t('items.resolveEmpty') })
        return
      }

      const current = getValues()
      const { values: next, currencySkipped } = applyResolved(current, resolved)
      if (next.title !== current.title) {
        setValue('title', next.title, { shouldDirty: true })
      }
      if (next.imageUrl !== current.imageUrl) {
        setValue('imageUrl', next.imageUrl, { shouldDirty: true })
      }
      if (next.price !== current.price) {
        setValue('price', next.price, { shouldDirty: true })
      }
      if (currencySkipped) {
        setResolveMessage({ kind: 'otherCurrency', text: t('items.resolveOtherCurrency') })
      }
    } catch (resolveError) {
      if (resolveError instanceof ApiError && resolveError.status === 404) {
        setResolveHidden(true)
        return
      }
      const text =
        resolveError instanceof ApiError && resolveError.code === 'unsupported_marketplace'
          ? t('items.resolveUnsupported')
          : apiErrorMessage(resolveError, t)
      setResolveMessage({ kind: 'error', text })
    } finally {
      setResolving(false)
    }
  }

  const onFileChange = async (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0]
    event.target.value = ''
    if (!file) {
      return
    }

    setUploading(true)
    setUploadError(null)
    try {
      const { url } = await uploadImage(file)
      setValue('imageUrl', url, { shouldDirty: true })
    } catch (submitError) {
      setUploadError(apiErrorMessage(submitError, t))
    } finally {
      setUploading(false)
    }
  }

  return (
    <form onSubmit={handleSubmit(onSubmit)} className="flex flex-col gap-3" noValidate>
      <div className="rounded-app border border-border p-3">
        <p className="mb-2 text-xs font-medium text-muted">{t('items.byLink')}</p>
        <div className="flex flex-col gap-1 text-sm">
          <label className="flex flex-col gap-1">
            <span>{t('items.url')}</span>
            <input
              className={fieldClass}
              {...register('url', { onChange: () => setResolveMessage(null) })}
              onPaste={onUrlPaste}
            />
          </label>
          {errors.url && (
            <span className="text-xs text-accent">{errors.url.message ?? t('errors.validation_failed')}</span>
          )}
          {!resolveHidden && (
            <>
              <button
                type="button"
                onClick={() => void onResolve()}
                disabled={resolving || isSubmitting || !url?.trim()}
                className="self-start rounded-app bg-primary px-3 py-2 text-sm font-medium text-primary-foreground hover:opacity-90 disabled:opacity-50"
              >
                {resolving ? t('items.resolving') : t('items.resolve')}
              </button>
              {resolveMessage && (
                <p
                  className={`text-xs ${
                    resolveMessage.kind === 'otherCurrency' ? 'text-muted' : 'text-accent'
                  }`}
                >
                  {resolveMessage.text}
                </p>
              )}
            </>
          )}
        </div>
      </div>

      <div className="flex flex-col gap-3 rounded-app border border-border p-3">
        <p className="text-xs font-medium text-muted">{t('items.manual')}</p>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('items.title')}</span>
          <input className={fieldClass} {...register('title')} />
          {errors.title && (
            <span className="text-xs text-accent">{errors.title.message ?? t('errors.validation_failed')}</span>
          )}
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('items.description')}</span>
          <textarea rows={2} className={fieldClass} {...register('description')} />
          {errors.description && (
            <span className="text-xs text-accent">
              {errors.description.message ?? t('errors.validation_failed')}
            </span>
          )}
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('items.price')}</span>
          <input inputMode="decimal" className={fieldClass} {...register('price')} />
          {errors.price && (
            <span className="text-xs text-accent">{errors.price.message ?? t('errors.validation_failed')}</span>
          )}
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('items.imageUrl')}</span>
          <input className={fieldClass} {...register('imageUrl')} />
          {errors.imageUrl && (
            <span className="text-xs text-accent">
              {errors.imageUrl.message ?? t('errors.validation_failed')}
            </span>
          )}
        </label>

        <div className="flex flex-wrap items-center gap-3">
          <label className="cursor-pointer rounded-app border border-border px-3 py-2 text-sm hover:bg-border/50">
            {t('items.upload')}
            <input
              type="file"
              accept="image/png,image/jpeg,image/webp,image/gif"
              className="hidden"
              onChange={(event) => void onFileChange(event)}
              disabled={uploading}
            />
          </label>
          {uploading && <span className="text-xs text-muted">{t('items.uploading')}</span>}
          {imageUrl && <img src={imageUrl} alt="" className="h-16 w-16 rounded-app object-cover" />}
        </div>
        {uploadError && <p className="text-xs text-accent">{uploadError}</p>}

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('items.priority')}</span>
          <select className={fieldClass} {...register('priority')}>
            {priorities.map((priority) => (
              <option key={priority} value={priority}>
                {t(`priorities.${priority}`)}
              </option>
            ))}
          </select>
        </label>
      </div>

      {error && (
        <p className="rounded-app border border-accent/40 bg-accent/10 px-3 py-2 text-xs text-accent">
          {error}
        </p>
      )}

      <div className="flex gap-2">
        <button
          type="submit"
          disabled={isSubmitting || uploading}
          className="rounded-app bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90 disabled:opacity-50"
        >
          {submitLabel}
        </button>
        {onCancel && (
          <button
            type="button"
            onClick={onCancel}
            className="rounded-app border border-border px-4 py-2 text-sm hover:bg-border/50"
          >
            {t('items.cancel')}
          </button>
        )}
      </div>
    </form>
  )
}
