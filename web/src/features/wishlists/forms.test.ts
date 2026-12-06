import { describe, expect, it } from 'vitest'
import { toItemInput, wishItemFormSchema, type WishItemFormValues } from './forms'

function values(overrides: Partial<WishItemFormValues> = {}): WishItemFormValues {
  return {
    title: 'Gift',
    description: '',
    url: '',
    imageUrl: '',
    price: '',
    priority: 'Medium',
    ...overrides,
  }
}

describe('toItemInput', () => {
  it('preserves currency and description', () => {
    const out = toItemInput(values({ description: '  a wish  ', price: '10' }), 'USD')

    expect(out.currency).toBe('USD')
    expect(out.description).toBe('a wish')
    expect(out.price).toBe(10)
  })

  it('defaults currency to RUB when not provided', () => {
    expect(toItemInput(values()).currency).toBe('RUB')
  })

  it('turns unparseable or out-of-range prices into null', () => {
    expect(toItemInput(values({ price: 'abc' })).price).toBeNull()
    expect(toItemInput(values({ price: '1,5' })).price).toBe(1.5)
  })
})

describe('wishItemFormSchema', () => {
  it('accepts an absolute http(s) url', () => {
    expect(wishItemFormSchema.safeParse(values({ url: 'https://example.com/x' })).success).toBe(true)
  })

  it('rejects a javascript: url', () => {
    expect(wishItemFormSchema.safeParse(values({ url: 'javascript:alert(1)' })).success).toBe(false)
  })

  it('accepts a relative /uploads image url', () => {
    expect(wishItemFormSchema.safeParse(values({ imageUrl: '/uploads/2026/12/x.png' })).success).toBe(true)
  })

  it('rejects a data: image url', () => {
    expect(wishItemFormSchema.safeParse(values({ imageUrl: 'data:image/png;base64,AAAA' })).success).toBe(false)
  })

  it('rejects a price above the numeric(12,2) ceiling', () => {
    expect(wishItemFormSchema.safeParse(values({ price: '10000000000' })).success).toBe(false)
  })
})
