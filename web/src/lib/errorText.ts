import type { TFunction } from 'i18next'
import { ApiError } from './apiClient'

/** Превращает ошибку API в локализованный текст по её коду. */
export function apiErrorMessage(error: unknown, t: TFunction, fallbackKey = 'errors.generic'): string {
  if (error instanceof ApiError && error.code) {
    return t(`errors.${error.code}`, { defaultValue: t(fallbackKey) })
  }
  return t(fallbackKey)
}
