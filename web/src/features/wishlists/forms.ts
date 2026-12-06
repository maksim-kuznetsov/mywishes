import { z } from 'zod'
import { occasionTypes, priorities, themePresets, visibilities, type CreateWishlistInput, type WishItem, type WishItemInput } from './types'

const PRICE_MAX = 9_999_999_999.99

/** Абсолютная http(s)-ссылка (защита от javascript:/data: в href). */
function isHttpUrl(value: string): boolean {
  try {
    const url = new URL(value)
    return url.protocol === 'http:' || url.protocol === 'https:'
  } catch {
    return false
  }
}

/** http(s)-ссылка или относительный путь (загрузчик отдаёт `/uploads/...`). */
function isHttpOrRelativePath(value: string): boolean {
  return value.startsWith('/') || isHttpUrl(value)
}

export const wishlistFormSchema = z.object({
  title: z.string().min(1).max(200),
  description: z.string().max(2000).optional(),
  occasionType: z.enum(occasionTypes),
  birthdayDate: z.string().optional(),
  visibility: z.enum(visibilities),
  themePreset: z.enum(themePresets),
})

export type WishlistFormValues = z.infer<typeof wishlistFormSchema>

export function toWishlistInput(values: WishlistFormValues): CreateWishlistInput {
  return {
    title: values.title.trim(),
    description: values.description?.trim() ? values.description.trim() : null,
    occasionType: values.occasionType,
    birthdayDate: values.birthdayDate ? values.birthdayDate : null,
    visibility: values.visibility,
    themePreset: values.themePreset,
  }
}

export const wishItemFormSchema = z.object({
  title: z.string().min(1).max(300),
  description: z.string().max(4000).optional(),
  url: z
    .string()
    .max(2000)
    .refine((value) => value === '' || isHttpUrl(value), 'Must be an http(s) URL')
    .optional(),
  imageUrl: z
    .string()
    .max(1000)
    .refine(
      (value) => value === '' || isHttpOrRelativePath(value),
      'Must be an http(s) URL or a relative path',
    )
    .optional(),
  price: z
    .string()
    .optional()
    .refine((value) => {
      if (!value || !value.trim()) {
        return true
      }
      const parsed = Number(value.replace(',', '.'))
      return Number.isFinite(parsed) && parsed >= 0 && parsed <= PRICE_MAX
    }, 'Enter a valid price'),
  priority: z.enum(priorities),
})

export type WishItemFormValues = z.infer<typeof wishItemFormSchema>

export function toItemInput(values: WishItemFormValues, currency = 'RUB'): WishItemInput {
  const parsedPrice = values.price?.trim() ? Number(values.price.replace(',', '.')) : null
  return {
    title: values.title.trim(),
    description: values.description?.trim() || null,
    url: values.url?.trim() || null,
    imageUrl: values.imageUrl?.trim() || null,
    price: parsedPrice != null && Number.isFinite(parsedPrice) ? parsedPrice : null,
    currency,
    priority: values.priority,
  }
}

export function itemToFormValues(item?: WishItem): WishItemFormValues {
  return {
    title: item?.title ?? '',
    description: item?.description ?? '',
    url: item?.url ?? '',
    imageUrl: item?.imageUrl ?? '',
    price: item?.price != null ? String(item.price) : '',
    priority: item?.priority ?? 'Medium',
  }
}
