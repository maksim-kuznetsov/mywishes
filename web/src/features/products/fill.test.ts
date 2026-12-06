import { describe, expect, it } from 'vitest'
import type { WishItemFormValues } from '@/features/wishlists/forms'
import { applyResolved } from './fill'
import type { ResolvedProduct } from './types'

function values(overrides: Partial<WishItemFormValues> = {}): WishItemFormValues {
  return { title: '', description: '', url: '', imageUrl: '', price: '', priority: 'Medium', ...overrides }
}
function resolved(overrides: Partial<ResolvedProduct> = {}): ResolvedProduct {
  return { provider: 'wildberries', resolved: true, title: null, imageUrl: null, price: null, currency: null, ...overrides }
}

describe('applyResolved', () => {
  it('fills empty fields from resolved values', () => {
    const out = applyResolved(values(), resolved({ title: 'Naushniki', imageUrl: 'https://x/1.webp', price: 49990, currency: 'RUB' }))
    expect(out.values.title).toBe('Naushniki')
    expect(out.values.imageUrl).toBe('https://x/1.webp')
    expect(out.values.price).toBe('49990')
    expect(out.currencySkipped).toBe(false)
  })

  it('does not overwrite non-empty fields', () => {
    const out = applyResolved(values({ title: 'Mine' }), resolved({ title: 'Theirs' }))
    expect(out.values.title).toBe('Mine')
  })

  it('skips a non-RUB price and reports it', () => {
    const out = applyResolved(values(), resolved({ price: 100, currency: 'USD' }))
    expect(out.values.price).toBe('')
    expect(out.currencySkipped).toBe(true)
  })

  it('ignores null resolved values', () => {
    const out = applyResolved(values({ title: 'Mine' }), resolved())
    expect(out.values.title).toBe('Mine')
    expect(out.values.price).toBe('')
  })
})
