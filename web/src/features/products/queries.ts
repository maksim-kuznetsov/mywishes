import { useMutation } from '@tanstack/react-query'
import { resolveProduct } from './api'

export function useResolveProduct() {
  return useMutation({
    mutationFn: (url: string) => resolveProduct(url),
  })
}
