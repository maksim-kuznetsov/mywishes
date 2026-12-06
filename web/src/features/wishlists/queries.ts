import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import * as api from './api'
import type { CreateWishlistInput, UpdateWishlistInput, WishItemInput } from './types'

export const wishlistKeys = {
  all: ['wishlists'] as const,
  detail: (id: string) => ['wishlists', id] as const,
}

export function useWishlists() {
  return useQuery({ queryKey: wishlistKeys.all, queryFn: api.listWishlists })
}

export function useWishlist(id: string) {
  return useQuery({
    queryKey: wishlistKeys.detail(id),
    queryFn: () => api.getWishlist(id),
    enabled: Boolean(id),
  })
}

export function useCreateWishlist() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: CreateWishlistInput) => api.createWishlist(input),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: wishlistKeys.all }),
  })
}

export function useUpdateWishlist(id: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: UpdateWishlistInput) => api.updateWishlist(id, input),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: wishlistKeys.all })
      void queryClient.invalidateQueries({ queryKey: wishlistKeys.detail(id) })
    },
  })
}

export function useDeleteWishlist() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => api.deleteWishlist(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: wishlistKeys.all }),
  })
}

export function useRegenerateSlug(id: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: () => api.regenerateSlug(id),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: wishlistKeys.detail(id) }),
  })
}

export function useCreateItem(wishlistId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (input: WishItemInput) => api.createItem(wishlistId, input),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: wishlistKeys.detail(wishlistId) }),
  })
}

export function useUpdateItem(wishlistId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ itemId, input }: { itemId: string; input: WishItemInput }) =>
      api.updateItem(itemId, input),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: wishlistKeys.detail(wishlistId) }),
  })
}

export function useDeleteItem(wishlistId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (itemId: string) => api.deleteItem(itemId),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: wishlistKeys.detail(wishlistId) }),
  })
}

export function useReorderItems(wishlistId: string) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (itemIds: string[]) => api.reorderItems(wishlistId, itemIds),
    onSuccess: () => void queryClient.invalidateQueries({ queryKey: wishlistKeys.detail(wishlistId) }),
  })
}
