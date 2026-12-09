import { isIosDevice, isSecureContextAvailable, isStandaloneMode } from './environment'

export interface BeforeInstallPromptEvent extends Event {
  readonly userChoice: Promise<{ outcome: 'accepted' | 'dismissed'; platform: string }>
  prompt(): Promise<void>
}

export type InstallPromptResult = 'accepted' | 'dismissed' | 'unavailable'
export type UpdateServiceWorker = (reloadPage?: boolean) => Promise<void>

export interface PwaState {
  installEvent: BeforeInstallPromptEvent | null
  needRefresh: boolean
  offlineReady: boolean
  isInstalled: boolean
  isIos: boolean
  isOnline: boolean
  isSecure: boolean
  installDismissed: boolean
  updateDismissed: boolean
}

const INSTALL_DISMISSED_KEY = 'mywishes.pwa.install-dismissed'
const UPDATE_DISMISSED_KEY = 'mywishes.pwa.update-dismissed'

function readSessionFlag(key: string): boolean {
  try {
    return window.sessionStorage.getItem(key) === '1'
  } catch {
    return false
  }
}

function writeSessionFlag(key: string): void {
  try {
    window.sessionStorage.setItem(key, '1')
  } catch {
    // Приватный режим может запрещать sessionStorage — предложение просто не запоминается.
  }
}

function initialState(): PwaState {
  return {
    installEvent: null,
    needRefresh: false,
    offlineReady: false,
    isInstalled: isStandaloneMode(),
    isIos: isIosDevice(),
    isOnline: typeof navigator === 'undefined' ? true : navigator.onLine,
    isSecure: isSecureContextAvailable(),
    installDismissed: readSessionFlag(INSTALL_DISMISSED_KEY),
    updateDismissed: readSessionFlag(UPDATE_DISMISSED_KEY),
  }
}

let state: PwaState = initialState()
let updateHandler: UpdateServiceWorker | null = null
let listening = false

const listeners = new Set<() => void>()

function setState(patch: Partial<PwaState>): void {
  state = { ...state, ...patch }
  for (const listener of listeners) {
    listener()
  }
}

export function getPwaState(): PwaState {
  return state
}

export function subscribePwa(listener: () => void): () => void {
  listeners.add(listener)
  return () => {
    listeners.delete(listener)
  }
}

export function installAvailable(current: PwaState): boolean {
  return current.isSecure
    && current.installEvent !== null
    && !current.isInstalled
    && !current.installDismissed
}

export function iosInstallHintAvailable(current: PwaState): boolean {
  return current.isSecure && current.isIos && !current.isInstalled && !current.installDismissed
}

export function updateAvailable(current: PwaState): boolean {
  return current.needRefresh && !current.updateDismissed
}

export function setOnline(value: boolean): void {
  setState({ isOnline: value })
}

export function markInstalled(): void {
  setState({ isInstalled: true, installEvent: null })
}

export function captureInstallPrompt(event: BeforeInstallPromptEvent): void {
  setState({ installEvent: event })
}

export async function promptInstall(): Promise<InstallPromptResult> {
  const event = state.installEvent

  if (event === null) {
    return 'unavailable'
  }

  await event.prompt()
  const choice = await event.userChoice

  // prompt() вызывается один раз на событие: считаем его использованным
  // независимо от выбора (браузер пришлёт новое событие, если приложение
  // всё ещё устанавливаемо).
  setState({ installEvent: null })

  return choice.outcome
}

export function dismissInstall(): void {
  writeSessionFlag(INSTALL_DISMISSED_KEY)
  setState({ installDismissed: true })
}

export function markNeedRefresh(): void {
  setState({ needRefresh: true })
}

export function markOfflineReady(): void {
  setState({ offlineReady: true })
}

export function dismissUpdate(): void {
  writeSessionFlag(UPDATE_DISMISSED_KEY)
  setState({ updateDismissed: true })
}

export function setUpdateHandler(handler: UpdateServiceWorker): void {
  updateHandler = handler
}

export async function applyUpdate(): Promise<boolean> {
  if (updateHandler === null) {
    return false
  }

  await updateHandler(true)
  setState({ needRefresh: false })

  return true
}

/**
 * Подписывается на события браузера. Вызывается один раз при запуске, до
 * первого рендера; повторные вызовы ничего не делают.
 */
export function listen(): void {
  if (listening) {
    return
  }

  listening = true
  window.addEventListener('beforeinstallprompt', (event) => {
    event.preventDefault()
    captureInstallPrompt(event as BeforeInstallPromptEvent)
  })
  window.addEventListener('appinstalled', () => markInstalled())
  window.addEventListener('online', () => setOnline(true))
  window.addEventListener('offline', () => setOnline(false))

  if (typeof window.matchMedia === 'function') {
    const media = window.matchMedia('(display-mode: standalone)')
    media.addEventListener?.('change', (event) => setState({ isInstalled: event.matches }))
  }
}

/** Сброс синглтона для тестов. */
export function resetPwaState(overrides: Partial<PwaState> = {}): void {
  state = { ...initialState(), ...overrides }
  updateHandler = null
  listening = false
  listeners.clear()
}
