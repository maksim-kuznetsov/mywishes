import { useState, type ChangeEvent } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useTranslation } from 'react-i18next'
import { apiErrorMessage } from '@/lib/errorText'
import { uploadImage } from '@/features/uploads/api'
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
    formState: { errors },
  } = useForm<WishItemFormValues>({
    resolver: zodResolver(wishItemFormSchema),
    defaultValues,
  })

  const [uploading, setUploading] = useState(false)
  const [uploadError, setUploadError] = useState<string | null>(null)
  const imageUrl = useWatch({ control, name: 'imageUrl' })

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

      <div className="grid gap-3 sm:grid-cols-2">
        <label className="flex flex-col gap-1 text-sm">
          <span>{t('items.url')}</span>
          <input className={fieldClass} {...register('url')} />
          {errors.url && (
            <span className="text-xs text-accent">{errors.url.message ?? t('errors.validation_failed')}</span>
          )}
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('items.price')}</span>
          <input inputMode="decimal" className={fieldClass} {...register('price')} />
          {errors.price && (
            <span className="text-xs text-accent">{errors.price.message ?? t('errors.validation_failed')}</span>
          )}
        </label>
      </div>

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
