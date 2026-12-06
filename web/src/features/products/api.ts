import { apiFetch } from '@/lib/apiClient'
import type { ResolvedProduct } from './types'

export function resolveProduct(url: string): Promise<ResolvedProduct> {
  return apiFetch<ResolvedProduct>('/products/resolve', { method: 'POST', body: { url } })
}
