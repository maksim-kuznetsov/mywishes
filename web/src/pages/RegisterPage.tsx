import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'
import { useAuth } from '@/features/auth/AuthProvider'
import { authErrorMessage } from '@/features/auth/errorMessage'
import { ApiError } from '@/lib/apiClient'

const schema = z.object({
  displayName: z.string().min(1).max(100),
  email: z.email(),
  password: z.string().min(8).max(128),
})

type FormValues = z.infer<typeof schema>

export function RegisterPage() {
  const { t } = useTranslation()
  const { register: registerUser } = useAuth()
  const navigate = useNavigate()
  const [formError, setFormError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    setError,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { displayName: '', email: '', password: '' },
  })

  const onSubmit = async (values: FormValues) => {
    setFormError(null)
    try {
      await registerUser(values)
      navigate('/app', { replace: true })
    } catch (submitError) {
      // Сервер отдаёт причину по полям — показываем её рядом с соответствующим полем.
      if (submitError instanceof ApiError && submitError.fields) {
        for (const [field, messages] of Object.entries(submitError.fields)) {
          setError(field as keyof FormValues, { type: 'server', message: messages.join(' ') })
        }
      } else {
        setFormError(authErrorMessage(submitError, t))
      }
    }
  }

  return (
    <div className="mx-auto max-w-sm">
      <h1 className="mb-6 text-2xl font-semibold">{t('auth.registerTitle')}</h1>

      <form onSubmit={handleSubmit(onSubmit)} className="flex flex-col gap-4" noValidate>
        <label className="flex flex-col gap-1 text-sm">
          <span>{t('auth.displayName')}</span>
          <input
            type="text"
            autoComplete="name"
            className="rounded-app border border-border bg-card px-3 py-2 outline-none focus:border-primary"
            {...register('displayName')}
          />
          {errors.displayName && (
            <span className="text-xs text-accent">{errors.displayName.message}</span>
          )}
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('auth.email')}</span>
          <input
            type="email"
            autoComplete="email"
            className="rounded-app border border-border bg-card px-3 py-2 outline-none focus:border-primary"
            {...register('email')}
          />
          {errors.email && <span className="text-xs text-accent">{errors.email.message}</span>}
        </label>

        <label className="flex flex-col gap-1 text-sm">
          <span>{t('auth.password')}</span>
          <input
            type="password"
            autoComplete="new-password"
            className="rounded-app border border-border bg-card px-3 py-2 outline-none focus:border-primary"
            {...register('password')}
          />
          {errors.password && (
            <span className="text-xs text-accent">
              {errors.password.type === 'server' ? t('auth.passwordHint') : errors.password.message}
            </span>
          )}
        </label>

        {formError && (
          <p className="rounded-app border border-accent/40 bg-accent/10 px-3 py-2 text-xs text-accent">
            {formError}
          </p>
        )}

        <button
          type="submit"
          disabled={isSubmitting}
          className="rounded-app bg-primary px-4 py-2 font-medium text-primary-foreground hover:opacity-90 disabled:opacity-50"
        >
          {t('auth.submitRegister')}
        </button>
      </form>

      <p className="mt-4 text-sm text-muted">
        {t('auth.haveAccount')}{' '}
        <Link to="/login" className="text-primary hover:underline">
          {t('nav.login')}
        </Link>
      </p>
    </div>
  )
}
