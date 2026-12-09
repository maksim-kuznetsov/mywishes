import { render, screen } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import i18n from '@/i18n'
import type { WishlistDetail } from '@/features/wishlists/types'

const mock = vi.hoisted(() => ({ data: {} as WishlistDetail }))

vi.mock('@/features/wishlists/queries', () => ({
  useWishlist: () => ({ data: mock.data, isLoading: false, error: null }),
  useUpdateWishlist: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useRegenerateSlug: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useCreateItem: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useUpdateItem: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useDeleteItem: () => ({ mutateAsync: vi.fn(), isPending: false }),
  useReorderItems: () => ({ mutate: vi.fn(), isPending: false }),
}))
vi.mock('qrcode.react', () => ({ QRCodeSVG: () => null }))

import { WishlistEditorPage } from './WishlistEditorPage'

function detail(): WishlistDetail {
  return {
    id: '1',
    title: 'Birthday',
    description: null,
    occasionType: 'Birthday',
    birthdayDate: null,
    slug: 'abc',
    visibility: 'Unlisted',
    themePreset: 'minimalism',
    hideReservationsFromOwner: false,
    itemCount: 0,
    reservedCount: 0,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
    items: [],
  }
}

function renderPage() {
  return render(
    <MemoryRouter initialEntries={['/app/lists/1']}>
      <Routes>
        <Route path="/app/lists/:id" element={<WishlistEditorPage />} />
      </Routes>
    </MemoryRouter>,
  )
}

describe('WishlistEditorPage settings disclosure', () => {
  beforeEach(async () => {
    mock.data = detail()
    await i18n.changeLanguage('en')
  })

  it('keeps the settings heading out of the toggle button', () => {
    renderPage()

    const heading = screen.getByRole('heading', { name: 'Settings' })
    expect(heading.closest('button')).toBeNull()
  })
})
