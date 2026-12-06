import type { OccasionType, Priority, Visibility } from '@/features/wishlists/types'

export type PublicWishItem = {
  id: string
  title: string
  description: string | null
  url: string | null
  imageUrl: string | null
  price: number | null
  currency: string
  priority: Priority
  isReserved: boolean
}

export type PublicWishlist = {
  title: string
  ownerName: string
  occasionType: OccasionType
  birthdayDate: string | null
  daysUntil: number | null
  themePreset: string
  visibility: Visibility
  itemCount: number
  reservedCount: number
  items: PublicWishItem[]
}
