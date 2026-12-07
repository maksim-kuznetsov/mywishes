import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import i18n from '@/i18n'
import type { PublicWishItem, PublicWishlist } from '@/features/public/types'

const mock = vi.hoisted(() => ({ data: {} as Record<string, unknown> }))

vi.mock('@/features/public/queries', () => ({
  usePublicWishlist: () => ({ data: mock.data, isLoading: false, error: null }),
}))
vi.mock('@/features/reservations/ReserveControl', () => ({ ReserveControl: () => <div /> }))

import { PublicWishlistPage } from './PublicWishlistPage'

function item(overrides: Partial<PublicWishItem> = {}): PublicWishItem {
  return {
    id: 'x',
    title: 'Item',
    description: null,
    url: null,
    imageUrl: null,
    price: null,
    currency: 'RUB',
    priority: 'Medium',
    isReserved: false,
    ...overrides,
  }
}

function wishlist(overrides: Partial<PublicWishlist> = {}): PublicWishlist {
  return {
    title: 'Birthday list',
    ownerName: 'Ann',
    occasionType: 'Birthday',
    birthdayDate: null,
    daysUntil: null,
    themePreset: 'minimalism',
    visibility: 'Unlisted',
    itemCount: 3,
    reservedCount: 1,
    items: [
      item({
        id: '1',
        title: 'Headphones',
        url: 'https://www.ozon.ru/product/1',
        price: 2990,
        priority: 'High',
      }),
      item({ id: '2', title: 'Book', isReserved: true, priority: 'Low' }),
      item({ id: '3', title: 'Mug' }),
    ],
    ...overrides,
  }
}

function renderPage() {
  return render(
    <MemoryRouter initialEntries={['/w/test']}>
      <Routes>
        <Route path="/w/:slug" element={<PublicWishlistPage />} />
      </Routes>
    </MemoryRouter>,
  )
}

describe('PublicWishlistPage', () => {
  beforeEach(async () => {
    mock.data = wishlist()
    await i18n.changeLanguage('en')
  })

  it('renders a shop link with the marketplace favicon and host only when url is set', () => {
    renderPage()

    const links = screen.getAllByRole('link')
    expect(links).toHaveLength(1)
    expect(links[0]).toHaveAttribute('href', 'https://www.ozon.ru/product/1')
    expect(links[0]).toHaveTextContent('www.ozon.ru')
    expect(links[0].querySelector('img')).toHaveAttribute('src', 'https://www.ozon.ru/favicon.ico')
  })

  it('hides the favicon on load error, keeping the link text', () => {
    renderPage()

    const icon = screen.getByRole('link').querySelector('img')!
    fireEvent.error(icon)
    expect(icon.style.display).toBe('none')
  })

  it('shows how many items are still free', () => {
    renderPage()
    expect(screen.getByText(/2 items left/)).toBeInTheDocument()
  })

  it('hides reserved items when the filter is on', () => {
    renderPage()
    expect(screen.getByText('Book')).toBeInTheDocument()

    fireEvent.click(screen.getByLabelText('Hide reserved'))

    expect(screen.queryByText('Book')).not.toBeInTheDocument()
    expect(screen.getByText('Headphones')).toBeInTheDocument()
  })

  it('shows an empty grid with the filter still available when every item is reserved', () => {
    mock.data = wishlist({
      itemCount: 3,
      reservedCount: 3,
      items: [
        item({ id: '1', title: 'Headphones', isReserved: true }),
        item({ id: '2', title: 'Book', isReserved: true }),
        item({ id: '3', title: 'Mug', isReserved: true }),
      ],
    })
    renderPage()

    fireEvent.click(screen.getByLabelText('Hide reserved'))

    expect(screen.queryByText('Headphones')).not.toBeInTheDocument()
    expect(screen.queryByText('Book')).not.toBeInTheDocument()
    expect(screen.queryByText('Mug')).not.toBeInTheDocument()
    expect(screen.getByLabelText('Hide reserved')).toBeInTheDocument()
  })

  it('uses navigator.share when available', async () => {
    const share = vi.fn().mockResolvedValue(undefined)
    Object.defineProperty(navigator, 'share', { value: share, configurable: true })
    renderPage()

    fireEvent.click(screen.getByRole('button', { name: /share/i }))
    await waitFor(() => expect(share).toHaveBeenCalled())
  })

  it('falls back to clipboard, and never throws when neither is available', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    Object.defineProperty(navigator, 'share', { value: undefined, configurable: true })
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })
    renderPage()
    fireEvent.click(screen.getByRole('button', { name: /share/i }))
    await waitFor(() => expect(writeText).toHaveBeenCalled())

    Object.defineProperty(navigator, 'clipboard', { value: undefined, configurable: true })
    expect(() => fireEvent.click(screen.getByRole('button'))).not.toThrow()
  })
})
