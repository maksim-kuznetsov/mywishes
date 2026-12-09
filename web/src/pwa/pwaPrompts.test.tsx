import { fireEvent, render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import i18n from '@/i18n'
import { Layout } from '@/app/Layout'

const mock = vi.hoisted(() => ({
  installAvailable: false,
  iosInstallHintAvailable: false,
  updateAvailable: false,
  isOnline: true,
  promptInstall: vi.fn(),
  dismissInstall: vi.fn(),
  dismissUpdate: vi.fn(),
  applyUpdate: vi.fn(),
}))

vi.mock('@/pwa/PwaProvider', () => ({
  usePwa: () => mock,
}))
vi.mock('@/features/auth/AuthProvider', () => ({
  useAuth: () => ({ user: null, isLoading: false, logout: vi.fn() }),
}))
vi.mock('@/components/ThemeSwitcher', () => ({ ThemeSwitcher: () => null }))
vi.mock('@/components/LanguageSwitcher', () => ({ LanguageSwitcher: () => null }))

import { PwaInstallPrompt } from '@/components/PwaInstallPrompt'
import { PwaUpdatePrompt } from '@/components/PwaUpdatePrompt'

describe('Баннеры PWA', () => {
  beforeEach(async () => {
    mock.installAvailable = false
    mock.iosInstallHintAvailable = false
    mock.updateAvailable = false
    mock.isOnline = true
    mock.promptInstall.mockClear()
    mock.dismissInstall.mockClear()
    mock.dismissUpdate.mockClear()
    mock.applyUpdate.mockClear()
    await i18n.changeLanguage('en')
  })

  it('предлагает установку и обрабатывает действия', () => {
    mock.installAvailable = true
    render(<PwaInstallPrompt />)

    fireEvent.click(screen.getByRole('button', { name: 'Install app' }))
    expect(mock.promptInstall).toHaveBeenCalledOnce()

    fireEvent.click(screen.getByRole('button', { name: 'Not now' }))
    expect(mock.dismissInstall).toHaveBeenCalledOnce()
  })

  it('подсказывает установку на iOS', () => {
    mock.iosInstallHintAvailable = true
    render(<PwaInstallPrompt />)

    expect(screen.getByText(/Add to Home Screen/)).toBeInTheDocument()

    fireEvent.click(screen.getByRole('button', { name: 'Got it' }))
    expect(mock.dismissInstall).toHaveBeenCalledOnce()
  })

  it('предлагает обновление и обрабатывает действия', () => {
    mock.updateAvailable = true
    render(<PwaUpdatePrompt />)

    fireEvent.click(screen.getByRole('button', { name: 'Update' }))
    expect(mock.applyUpdate).toHaveBeenCalledOnce()

    fireEvent.click(screen.getByRole('button', { name: 'Later' }))
    expect(mock.dismissUpdate).toHaveBeenCalledOnce()
  })

  it('показывает баннер отсутствия сети в макете', () => {
    mock.isOnline = false
    render(
      <MemoryRouter>
        <Layout />
      </MemoryRouter>,
    )
    expect(screen.getByText('No internet connection')).toBeInTheDocument()
  })

  it('скрывает баннер при наличии сети', () => {
    render(
      <MemoryRouter>
        <Layout />
      </MemoryRouter>,
    )
    expect(screen.queryByText('No internet connection')).not.toBeInTheDocument()
  })
})
