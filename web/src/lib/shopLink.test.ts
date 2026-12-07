import { describe, expect, it } from 'vitest'
import { shopLink } from './shopLink'

describe('shopLink', () => {
  it('builds host and favicon from an https product url, ignoring path and query', () => {
    expect(shopLink('https://www.ozon.ru/product/naushniki-123/?q=1#x')).toEqual({
      host: 'www.ozon.ru',
      favicon: 'https://www.ozon.ru/favicon.ico',
    })
  })

  it('keeps scheme and drops port from the label but keeps it for the favicon origin', () => {
    expect(shopLink('http://localhost:3000/product/1')).toEqual({
      host: 'localhost',
      favicon: 'http://localhost:3000/favicon.ico',
    })
  })

  it('returns null for non-http schemes', () => {
    expect(shopLink('javascript:alert(1)')).toBeNull()
  })

  it('returns null for a relative url', () => {
    expect(shopLink('/uploads/2026/12/x.png')).toBeNull()
  })

  it('returns null for null or empty input', () => {
    expect(shopLink(null)).toBeNull()
    expect(shopLink('')).toBeNull()
  })
})
