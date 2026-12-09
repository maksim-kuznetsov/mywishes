import { describe, expect, it, vi } from 'vitest'
import { shareLink } from './share'

function setNavigator(key: 'share' | 'clipboard', value: unknown) {
  Object.defineProperty(navigator, key, { value, configurable: true })
}

describe('shareLink', () => {
  it('uses navigator.share and returns "shared"', async () => {
    const share = vi.fn().mockResolvedValue(undefined)
    setNavigator('share', share)

    await expect(shareLink({ title: 'T', text: 'Hello', url: 'https://x/y' })).resolves.toBe(
      'shared',
    )
    expect(share).toHaveBeenCalledWith({ title: 'T', text: 'Hello', url: 'https://x/y' })
  })

  it('returns "failed" and does not touch the clipboard when share is rejected', async () => {
    const writeText = vi.fn()
    setNavigator('share', vi.fn().mockRejectedValue(new Error('cancel')))
    setNavigator('clipboard', { writeText })

    await expect(shareLink({ url: 'https://x/y' })).resolves.toBe('failed')
    expect(writeText).not.toHaveBeenCalled()
  })

  it('falls back to clipboard with text and url when share is unavailable', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    setNavigator('share', undefined)
    setNavigator('clipboard', { writeText })

    await expect(shareLink({ text: 'Hello', url: 'https://x/y' })).resolves.toBe('copied')
    expect(writeText).toHaveBeenCalledWith('Hello\nhttps://x/y')
  })

  it('copies only the url when no text is given', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    setNavigator('share', undefined)
    setNavigator('clipboard', { writeText })

    await expect(shareLink({ url: 'https://x/y' })).resolves.toBe('copied')
    expect(writeText).toHaveBeenCalledWith('https://x/y')
  })

  it('returns "failed" without throwing when neither share nor clipboard is available', async () => {
    setNavigator('share', undefined)
    setNavigator('clipboard', undefined)

    await expect(shareLink({ url: 'https://x/y' })).resolves.toBe('failed')
  })
})
