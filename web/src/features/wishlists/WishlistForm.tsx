import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useTranslation } from 'react-i18next'
import { occasionTypes, themePresets, visibilities } from './types'
import { wishlistFormSchema, type WishlistFormValues } from './forms'

type Props = {
  defaultValues: WishlistFormValues
  submitLabel: string
  isSubmitting?: boolean
  error?: string | null
  onSubmit: (values: WishlistFormValues) => void | Promise<void>
}

const fieldClass =
  'rounded-app border border-border bg-card px-3 py-2 text-sm outline-none focus:border-primary'

export function WishlistForm({ defaultValues, submitLabel, isSubmitting, error, onSubmit }: Props) {
  const { t } = useTranslation()
  const {
    register,
    handleSubmit,
    formState: { errors },
  } = useForm<WishlistFormValues>({
    resolver: zodResolver(wishlistFormSchema),
    defaultValues,
  })

  return (
    <form onSubmit={handleSubmit(onSubmit)} className="flex flex-col gap-4" noValidate>
      <label className="flex flex-col gap-1 text-sm">
        <span>{t('wishlist.title')}</span>
        <input className={fieldClass} {...register('title')} />
        {errors.title && <span className="text-xs text-accent">{t('errors.validation_failed')}</span>}
      </label>

      <label className="flex flex-col gap-1 text-sm">
        <span>{t('wishlist.description')}</span>
        <textarea rows={2} className={fieldClass} {...register('description')} />
      </label>

      <div className="grid gap-4 sm:grid-cols-2">
        <label className="flex flex-col gap-1 text-sm">
          <span>{t('wishlist.occasion')}</span>
          <select className={fieldClass} {...register('occasionType')}>
            {occasionTypes.map((occasion) => (
              <option key={occasion} value={occasion}>
                {t(`occasions.${occasion}`)}
              </option>
            ))}
          </select>
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('wishlist.birthdayDate')}</span>
          <input type="date" className={fieldClass} {...register('birthdayDate')} />
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('wishlist.visibility')}</span>
          <select className={fieldClass} {...register('visibility')}>
            {visibilities.map((visibility) => (
              <option key={visibility} value={visibility}>
                {t(`visibilities.${visibility}`)}
              </option>
            ))}
          </select>
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('wishlist.theme')}</span>
          <select className={fieldClass} {...register('themePreset')}>
            {themePresets.map((theme) => (
              <option key={theme} value={theme}>
                {t(`themes.${theme}`)}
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

      <button
        type="submit"
        disabled={isSubmitting}
        className="self-start rounded-app bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90 disabled:opacity-50"
      >
        {submitLabel}
      </button>
    </form>
  )
}
