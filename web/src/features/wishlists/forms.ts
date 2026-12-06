import { z } from 'zod'
import { occasionTypes, priorities, themePresets, visibilities, type CreateWishlistInput, type WishItem, type WishItemInput } from './types'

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
  url: z.string().max(2000).optional(),
  imageUrl: z.string().max(1000).optional(),
  price: z.string().optional(),
  priority: z.enum(priorities),
})

export type WishItemFormValues = z.infer<typeof wishItemFormSchema>

export function toItemInput(values: WishItemFormValues): WishItemInput {
  const parsedPrice = values.price?.trim() ? Number(values.price.replace(',', '.')) : null
  return {
    title: values.title.trim(),
    url: values.url?.trim() || null,
    imageUrl: values.imageUrl?.trim() || null,
    price: parsedPrice != null && Number.isFinite(parsedPrice) ? parsedPrice : null,
    currency: 'RUB',
    priority: values.priority,
  }
}

export function itemToFormValues(item?: WishItem): WishItemFormValues {
  return {
    title: item?.title ?? '',
    url: item?.url ?? '',
    imageUrl: item?.imageUrl ?? '',
    price: item?.price != null ? String(item.price) : '',
    priority: item?.priority ?? 'Medium',
  }
}
