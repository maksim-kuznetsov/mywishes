import { act, render, screen } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { PwaProvider, usePwa } from '@/pwa/PwaProvider'
import { resetPwaState, setOnline } from '@/pwa/pwaState'

function Consumer() {
  const { isOnline } = usePwa()

  return <span>{isOnline ? 'online' : 'offline'}</span>
}

describe('PwaProvider', () => {
  beforeEach(() => {
    resetPwaState()
  })

  it('отдаёт состояние сети потребителям', () => {
    setOnline(false)
    render(
      <PwaProvider>
        <Consumer />
      </PwaProvider>,
    )
    expect(screen.getByText('offline')).toBeInTheDocument()

    act(() => setOnline(true))
    expect(screen.getByText('online')).toBeInTheDocument()
  })

  it('бросает вне провайдера', () => {
    const error = vi.spyOn(console, 'error').mockImplementation(() => {})

    expect(() => render(<Consumer />)).toThrow()

    error.mockRestore()
  })
})
