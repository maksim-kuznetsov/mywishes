import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useTranslation } from 'react-i18next'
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
    formState: { errors },
  } = useForm<WishItemFormValues>({
    resolver: zodResolver(wishItemFormSchema),
    defaultValues,
  })

  return (
    <form onSubmit={handleSubmit(onSubmit)} className="flex flex-col gap-3" noValidate>
      <label className="flex flex-col gap-1 text-sm">
        <span>{t('items.title')}</span>
        <input className={fieldClass} {...register('title')} />
        {errors.title && <span className="text-xs text-accent">{t('errors.validation_failed')}</span>}
      </label>

      <div className="grid gap-3 sm:grid-cols-2">
        <label className="flex flex-col gap-1 text-sm">
          <span>{t('items.url')}</span>
          <input className={fieldClass} {...register('url')} />
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('items.imageUrl')}</span>
          <input className={fieldClass} {...register('imageUrl')} />
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('items.price')}</span>
          <input inputMode="decimal" className={fieldClass} {...register('price')} />
        </label>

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
          disabled={isSubmitting}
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
