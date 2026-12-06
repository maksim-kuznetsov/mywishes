export const occasionTypes = ['Birthday', 'NewYear', 'Wedding', 'Custom'] as const
export type OccasionType = (typeof occasionTypes)[number]

export const visibilities = ['Unlisted', 'Public'] as const
export type Visibility = (typeof visibilities)[number]

export const priorities = ['Low', 'Medium', 'High', 'MustHave'] as const
export type Priority = (typeof priorities)[number]

export const themePresets = ['minimalism', 'festive', 'warm'] as const
export type ThemePreset = (typeof themePresets)[number]

export type WishlistSummary = {
  id: string
  title: string
  description: string | null
  occasionType: OccasionType
  birthdayDate: string | null
  slug: string
  visibility: Visibility
  themePreset: ThemePreset
  hideReservationsFromOwner: boolean
  itemCount: number
  reservedCount: number
  createdAt: string
  updatedAt: string
}

export type WishItem = {
  id: string
  title: string
  description: string | null
  url: string | null
  imageUrl: string | null
  price: number | null
  currency: string
  priority: Priority
  sortOrder: number
  isReserved: boolean
  createdAt: string
}

export type WishlistDetail = WishlistSummary & {
  items: WishItem[]
}

export type CreateWishlistInput = {
  title: string
  description?: string | null
  occasionType: OccasionType
  birthdayDate?: string | null
  visibility: Visibility
  themePreset: ThemePreset
}

export type UpdateWishlistInput = CreateWishlistInput & {
  hideReservationsFromOwner: boolean
}

export type WishItemInput = {
  title: string
  description?: string | null
  url?: string | null
  imageUrl?: string | null
  price?: number | null
  currency?: string | null
  priority: Priority
}

export function publicUrl(slug: string): string {
  return `${window.location.origin}/w/${slug}`
}
