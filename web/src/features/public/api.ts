import { apiFetch } from '@/lib/apiClient'
import type { PublicWishlist } from './types'

export function getPublicWishlist(slug: string): Promise<PublicWishlist> {
  return apiFetch<PublicWishlist>(`/public/wishlists/${encodeURIComponent(slug)}`)
}
