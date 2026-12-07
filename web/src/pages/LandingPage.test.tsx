import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import i18n from '@/i18n'
import type { WishlistSummary } from '@/features/wishlists/types'

const mock = vi.hoisted(() => ({
  user: null as { id: string; displayName: string; email: string } | null,
  data: undefined as WishlistSummary[] | undefined,
  error: null as unknown,
}))

vi.mock('@/features/auth/AuthProvider', () => ({
  useAuth: () => ({ user: mock.user, isLoading: false }),
}))
vi.mock('@/features/wishlists/queries', () => ({
  useWishlists: () => ({ data: mock.data, isLoading: false, error: mock.error }),
}))

import { LandingPage } from './LandingPage'

function summary(overrides: Partial<WishlistSummary> = {}): WishlistSummary {
  return {
    id: 'l1',
    title: 'Birthday',
    description: null,
    occasionType: 'Birthday',
    birthdayDate: null,
    slug: 'birthday',
    visibility: 'Unlisted',
    themePreset: 'minimalism',
    hideReservationsFromOwner: false,
    itemCount: 2,
    reservedCount: 0,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
    ...overrides,
  }
}

function renderPage() {
  return render(
    <MemoryRouter initialEntries={['/']}>
      <LandingPage />
    </MemoryRouter>,
  )
}

describe('LandingPage', () => {
  beforeEach(async () => {
    mock.user = { id: 'u1', displayName: 'Ann', email: 'ann@example.com' }
    mock.data = []
    mock.error = null
    await i18n.changeLanguage('en')
  })

  it('shows at most five recent lists for a signed-in user', () => {
    mock.data = Array.from({ length: 6 }, (_, i) =>
      summary({ id: `l${i}`, title: `List ${i}` }),
    )
    renderPage()

    const section = screen.getByRole('region', { name: 'Recent lists' })
    expect(within(section).getByRole('link', { name: 'List 0' })).toHaveAttribute('href', '/app/lists/l0')
    expect(within(section).getByRole('link', { name: 'List 4' })).toBeInTheDocument()
    expect(within(section).queryByRole('link', { name: 'List 5' })).not.toBeInTheDocument()
    expect(within(section).getByRole('link', { name: /all lists/i })).toHaveAttribute('href', '/app')
  })

  it('shows an empty note when there are no lists', () => {
    renderPage()
    const section = screen.getByRole('region', { name: 'Recent lists' })
    expect(within(section).getByText(/no lists yet/i)).toBeInTheDocument()
  })

  it('hides the section for guests and points the CTA at sign-up', () => {
    mock.user = null
    renderPage()
    expect(screen.queryByRole('region', { name: 'Recent lists' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: /create a list/i })).toHaveAttribute('href', '/register')
  })

  it('points the CTA at the dashboard for a signed-in user', () => {
    renderPage()
    expect(screen.getByRole('link', { name: /create a list/i })).toHaveAttribute('href', '/app')
  })

  it('renders the landing without crashing when the lists query fails', () => {
    mock.data = undefined
    mock.error = new Error('boom')
    renderPage()
    expect(screen.getByRole('heading', { name: /your wishlist/i })).toBeInTheDocument()
  })
})
