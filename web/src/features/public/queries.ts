import { useQuery } from '@tanstack/react-query'
import { getPublicWishlist } from './api'

export function usePublicWishlist(slug: string) {
  return useQuery({
    queryKey: ['public', 'wishlist', slug],
    queryFn: () => getPublicWishlist(slug),
    enabled: Boolean(slug),
    retry: false,
  })
}
