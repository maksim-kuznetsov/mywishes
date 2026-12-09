import { describe, expect, it } from 'vitest'
import {
  isIosDevice,
  isSecureContextAvailable,
  isServiceWorkerSupported,
  isStandaloneMode,
  shouldRegisterServiceWorker,
} from '@/pwa/environment'

describe('Окружение PWA', () => {
  it('определяет iOS и iPadOS', () => {
    expect(isIosDevice('Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)', 5)).toBe(true)
    expect(isIosDevice('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)', 5)).toBe(true)
    expect(isIosDevice('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)', 0)).toBe(false)
    expect(isIosDevice('Mozilla/5.0 (Windows NT 10.0; Win64; x64)', 0)).toBe(false)
  })

  it('определяет режим standalone', () => {
    expect(isStandaloneMode(true, false)).toBe(true)
    expect(isStandaloneMode(false, true)).toBe(true)
    expect(isStandaloneMode(false, false)).toBe(false)
  })

  it('определяет защищённый контекст', () => {
    expect(isSecureContextAvailable(true)).toBe(true)
    expect(isSecureContextAvailable(false, 'example.com')).toBe(false)
    expect(isSecureContextAvailable(false, 'localhost')).toBe(true)
    expect(isSecureContextAvailable(false, '127.0.0.1')).toBe(true)
  })

  it('сообщает о поддержке service worker', () => {
    expect(isServiceWorkerSupported(true)).toBe(true)
    expect(isServiceWorkerSupported(false)).toBe(false)
  })

  it('регистрирует service worker только в production и защищённом контексте', () => {
    expect(shouldRegisterServiceWorker({ production: true, secure: true, supported: true })).toBe(
      true,
    )
    expect(shouldRegisterServiceWorker({ production: false, secure: true, supported: true })).toBe(
      false,
    )
    expect(shouldRegisterServiceWorker({ production: true, secure: false, supported: true })).toBe(
      false,
    )
    expect(shouldRegisterServiceWorker({ production: true, secure: true, supported: false })).toBe(
      false,
    )
  })
})
