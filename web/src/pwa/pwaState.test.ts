import { beforeEach, describe, expect, it, vi } from 'vitest'
import {
  applyUpdate,
  captureInstallPrompt,
  dismissInstall,
  dismissUpdate,
  getPwaState,
  installAvailable,
  iosInstallHintAvailable,
  listen,
  markInstalled,
  markNeedRefresh,
  promptInstall,
  resetPwaState,
  setOnline,
  setUpdateHandler,
  updateAvailable,
  type BeforeInstallPromptEvent,
} from '@/pwa/pwaState'

function fakeInstallEvent(
  outcome: 'accepted' | 'dismissed' = 'accepted',
): BeforeInstallPromptEvent {
  return Object.assign(new Event('beforeinstallprompt'), {
    prompt: vi.fn().mockResolvedValue(undefined),
    userChoice: Promise.resolve({ outcome, platform: 'web' }),
  })
}

describe('Состояние PWA', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    resetPwaState()
  })

  it('отражает состояние сети', () => {
    setOnline(false)
    expect(getPwaState().isOnline).toBe(false)

    setOnline(true)
    expect(getPwaState().isOnline).toBe(true)
  })

  it('показывает установку после beforeinstallprompt и скрывает после согласия', async () => {
    const event = fakeInstallEvent('accepted')
    captureInstallPrompt(event)
    expect(installAvailable(getPwaState())).toBe(true)

    await expect(promptInstall()).resolves.toBe('accepted')
    expect(event.prompt).toHaveBeenCalledOnce()
    expect(installAvailable(getPwaState())).toBe(false)
  })

  it('считает событие установки использованным после системного окна', async () => {
    captureInstallPrompt(fakeInstallEvent('dismissed'))

    await expect(promptInstall()).resolves.toBe('dismissed')
    expect(installAvailable(getPwaState())).toBe(false)
  })

  it('не вызывает системное окно повторно для того же события', async () => {
    const event = fakeInstallEvent('dismissed')
    captureInstallPrompt(event)

    await promptInstall()
    await expect(promptInstall()).resolves.toBe('unavailable')
    expect(event.prompt).toHaveBeenCalledOnce()
  })

  it('скрывает установку до конца сеанса после закрытия предложения', () => {
    captureInstallPrompt(fakeInstallEvent())
    dismissInstall()

    expect(installAvailable(getPwaState())).toBe(false)
    expect(window.sessionStorage.getItem('mywishes.pwa.install-dismissed')).toBe('1')
  })

  it('скрывает установку в уже установленном приложении', () => {
    captureInstallPrompt(fakeInstallEvent())
    markInstalled()

    expect(installAvailable(getPwaState())).toBe(false)
  })

  it('подсказывает установку на iOS', () => {
    resetPwaState({ isIos: true })
    expect(iosInstallHintAvailable(getPwaState())).toBe(true)

    dismissInstall()
    expect(iosInstallHintAvailable(getPwaState())).toBe(false)
  })

  it('предлагает обновление и применяет его через обработчик service worker', async () => {
    const update = vi.fn().mockResolvedValue(undefined)
    setUpdateHandler(update)
    markNeedRefresh()

    expect(updateAvailable(getPwaState())).toBe(true)
    await expect(applyUpdate()).resolves.toBe(true)
    expect(update).toHaveBeenCalledWith(true)
    expect(updateAvailable(getPwaState())).toBe(false)
  })

  it('скрывает обновление до конца сеанса', () => {
    markNeedRefresh()
    dismissUpdate()

    expect(updateAvailable(getPwaState())).toBe(false)
    expect(window.sessionStorage.getItem('mywishes.pwa.update-dismissed')).toBe('1')
  })

  it('навешивает обработчики сети ровно один раз', () => {
    const addListener = vi.spyOn(window, 'addEventListener')

    listen()
    listen()

    const offlineCalls = addListener.mock.calls.filter(([type]) => type === 'offline')
    expect(offlineCalls).toHaveLength(1)

    window.dispatchEvent(new Event('offline'))
    expect(getPwaState().isOnline).toBe(false)

    window.dispatchEvent(new Event('online'))
    expect(getPwaState().isOnline).toBe(true)
  })
})
