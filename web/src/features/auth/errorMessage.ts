import type { TFunction } from 'i18next'
import { ApiError } from '@/lib/apiClient'

export function authErrorMessage(error: unknown, t: TFunction): string {
  if (error instanceof ApiError && error.code) {
    return t(`auth.errors.${error.code}`, { defaultValue: t('auth.errors.generic') })
  }
  return t('auth.errors.generic')
}
