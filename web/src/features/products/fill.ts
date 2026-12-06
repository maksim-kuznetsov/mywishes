import type { WishItemFormValues } from '@/features/wishlists/forms'
import type { ResolvedProduct } from './types'

/** Значение пустое или состоит из пробелов. */
function isBlank(value: string | undefined): boolean {
  return !value?.trim()
}

/** Разрешённый провайдером текст или `null`, если он пустой. */
function usable(value: string | null): string | null {
  return value && value.trim() ? value : null
}

/**
 * Накладывает распознанный товар на значения формы, не затирая ввод пользователя.
 * Возвращает копию значений и признак пропущенной не-RUB цены.
 */
export function applyResolved(
  values: WishItemFormValues,
  resolved: ResolvedProduct,
): { values: WishItemFormValues; currencySkipped: boolean } {
  const next: WishItemFormValues = { ...values }

  const resolvedTitle = usable(resolved.title)
  if (resolvedTitle && isBlank(next.title)) {
    next.title = resolvedTitle
  }

  const resolvedImageUrl = usable(resolved.imageUrl)
  if (resolvedImageUrl && isBlank(next.imageUrl)) {
    next.imageUrl = resolvedImageUrl
  }

  const isNonRub = resolved.currency !== null && resolved.currency !== 'RUB'
  const priceAcceptable = (resolved.currency === null || resolved.currency === 'RUB') && resolved.price !== null
  if (priceAcceptable && isBlank(next.price)) {
    next.price = String(resolved.price)
  }

  const currencySkipped = resolved.price !== null && isNonRub

  return { values: next, currencySkipped }
}
