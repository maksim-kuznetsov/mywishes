import { describe, expect, it } from 'vitest'
import { extractUrl } from './extractUrl'

describe('extractUrl', () => {
  it('returns a clean url unchanged', () => {
    expect(extractUrl('https://www.wildberries.ru/catalog/150129790/detail.aspx')).toBe(
      'https://www.wildberries.ru/catalog/150129790/detail.aspx',
    )
  })

  it('pulls the link out of surrounding description text', () => {
    expect(
      extractUrl('Кроссовки Nike — https://www.wildberries.ru/catalog/150129790/detail.aspx'),
    ).toBe('https://www.wildberries.ru/catalog/150129790/detail.aspx')
  })

  it('strips trailing punctuation and quotes', () => {
    expect(extractUrl('Смотрите https://www.ozon.ru/product/x-1/.')).toBe('https://www.ozon.ru/product/x-1/')
    expect(extractUrl('Ссылка: https://example.com/a?b=1, и всё')).toBe('https://example.com/a?b=1')
    expect(extractUrl('«https://example.com/x»')).toBe('https://example.com/x')
  })

  it('keeps the first url when there are several', () => {
    expect(extractUrl('https://a.com/1\nhttps://b.com/2')).toBe('https://a.com/1')
  })

  it('returns null when there is no url', () => {
    expect(extractUrl('без ссылки')).toBeNull()
    expect(extractUrl('')).toBeNull()
  })
})
