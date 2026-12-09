import {
  createContext,
  useContext,
  useMemo,
  useSyncExternalStore,
  type ReactNode,
} from 'react'
import {
  applyUpdate,
  dismissInstall,
  dismissUpdate,
  getPwaState,
  installAvailable,
  iosInstallHintAvailable,
  promptInstall,
  subscribePwa,
  updateAvailable,
  type InstallPromptResult,
} from './pwaState'

export interface PwaValue {
  installAvailable: boolean
  iosInstallHintAvailable: boolean
  updateAvailable: boolean
  isOnline: boolean
  promptInstall: () => Promise<InstallPromptResult>
  dismissInstall: () => void
  dismissUpdate: () => void
  applyUpdate: () => Promise<boolean>
}

const PwaContext = createContext<PwaValue | null>(null)

export function PwaProvider({ children }: { children: ReactNode }) {
  const state = useSyncExternalStore(subscribePwa, getPwaState)

  const value = useMemo<PwaValue>(
    () => ({
      installAvailable: installAvailable(state),
      iosInstallHintAvailable: iosInstallHintAvailable(state),
      updateAvailable: updateAvailable(state),
      isOnline: state.isOnline,
      promptInstall,
      dismissInstall,
      dismissUpdate,
      applyUpdate,
    }),
    [state],
  )

  return <PwaContext.Provider value={value}>{children}</PwaContext.Provider>
}

// eslint-disable-next-line react-refresh/only-export-components
export function usePwa(): PwaValue {
  const context = useContext(PwaContext)
  if (!context) {
    throw new Error('usePwa must be used within PwaProvider')
  }
  return context
}
