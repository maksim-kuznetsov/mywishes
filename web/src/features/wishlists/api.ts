import { apiFetch } from '@/lib/apiClient'
import type {
  CreateWishlistInput,
  UpdateWishlistInput,
  WishItem,
  WishItemInput,
  WishlistDetail,
  WishlistSummary,
} from './types'

export function listWishlists(): Promise<WishlistSummary[]> {
  return apiFetch<WishlistSummary[]>('/wishlists')
}

export function getWishlist(id: string): Promise<WishlistDetail> {
  return apiFetch<WishlistDetail>(`/wishlists/${id}`)
}

export function createWishlist(input: CreateWishlistInput): Promise<WishlistDetail> {
  return apiFetch<WishlistDetail>('/wishlists', { method: 'POST', body: input })
}

export function updateWishlist(id: string, input: UpdateWishlistInput): Promise<WishlistDetail> {
  return apiFetch<WishlistDetail>(`/wishlists/${id}`, { method: 'PUT', body: input })
}

export function deleteWishlist(id: string): Promise<void> {
  return apiFetch<void>(`/wishlists/${id}`, { method: 'DELETE' })
}

export function regenerateSlug(id: string): Promise<{ slug: string }> {
  return apiFetch<{ slug: string }>(`/wishlists/${id}/regenerate-slug`, { method: 'POST' })
}

export function createItem(wishlistId: string, input: WishItemInput): Promise<WishItem> {
  return apiFetch<WishItem>(`/wishlists/${wishlistId}/items`, { method: 'POST', body: input })
}

export function updateItem(itemId: string, input: WishItemInput): Promise<WishItem> {
  return apiFetch<WishItem>(`/items/${itemId}`, { method: 'PUT', body: input })
}

export function deleteItem(itemId: string): Promise<void> {
  return apiFetch<void>(`/items/${itemId}`, { method: 'DELETE' })
}

export function reorderItems(wishlistId: string, itemIds: string[]): Promise<WishItem[]> {
  return apiFetch<WishItem[]>(`/wishlists/${wishlistId}/items/order`, {
    method: 'PUT',
    body: { itemIds },
  })
}
