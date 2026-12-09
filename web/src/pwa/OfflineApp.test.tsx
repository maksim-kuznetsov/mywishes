import { render, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import i18n from '@/i18n'
import { OfflineApp } from '@/pwa/OfflineApp'

describe('OfflineApp', () => {
  beforeEach(async () => {
    await i18n.changeLanguage('en')
  })

  it('показывает офлайн-страницу с действием «Повторить»', () => {
    render(<OfflineApp />)

    expect(screen.getByText('No internet connection')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument()
  })

  it('не обращается к API', () => {
    const fetchSpy = vi.spyOn(globalThis, 'fetch')

    render(<OfflineApp />)

    expect(fetchSpy).not.toHaveBeenCalled()
  })
})
