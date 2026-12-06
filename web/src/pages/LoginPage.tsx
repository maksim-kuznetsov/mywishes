import { useState } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { useForm } from 'react-hook-form'
import { zodResolver } from '@hookform/resolvers/zod'
import { useTranslation } from 'react-i18next'
import { z } from 'zod'
import { useAuth } from '@/features/auth/AuthProvider'
import { authErrorMessage } from '@/features/auth/errorMessage'

const schema = z.object({
  email: z.email(),
  password: z.string().min(1),
})

type FormValues = z.infer<typeof schema>

export function LoginPage() {
  const { t } = useTranslation()
  const { login } = useAuth()
  const navigate = useNavigate()
  const location = useLocation()
  const [error, setError] = useState<string | null>(null)

  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<FormValues>({
    resolver: zodResolver(schema),
    defaultValues: { email: '', password: '' },
  })

  const onSubmit = async (values: FormValues) => {
    setError(null)
    try {
      await login(values)
      const from = (location.state as { from?: string } | null)?.from ?? '/app'
      navigate(from, { replace: true })
    } catch (submitError) {
      setError(authErrorMessage(submitError, t))
    }
  }

  return (
    <div className="mx-auto max-w-sm">
      <h1 className="mb-6 text-2xl font-semibold">{t('auth.loginTitle')}</h1>

      <form onSubmit={handleSubmit(onSubmit)} className="flex flex-col gap-4" noValidate>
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
            autoComplete="current-password"
            className="rounded-app border border-border bg-card px-3 py-2 outline-none focus:border-primary"
            {...register('password')}
          />
          {errors.password && <span className="text-xs text-accent">{errors.password.message}</span>}
        </label>

        {error && (
          <p className="rounded-app border border-accent/40 bg-accent/10 px-3 py-2 text-xs text-accent">
            {error}
          </p>
        )}

        <button
          type="submit"
          disabled={isSubmitting}
          className="rounded-app bg-primary px-4 py-2 font-medium text-primary-foreground hover:opacity-90 disabled:opacity-50"
        >
          {t('auth.submitLogin')}
        </button>
      </form>

      <p className="mt-4 text-sm text-muted">
        {t('auth.noAccount')}{' '}
        <Link to="/register" className="text-primary hover:underline">
          {t('nav.register')}
        </Link>
      </p>
    </div>
  )
}
