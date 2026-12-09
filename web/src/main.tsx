import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider } from 'react-router-dom'
import '@/i18n'
import '@/index.css'
import { router } from '@/app/router'
import { AuthProvider } from '@/features/auth/AuthProvider'
import { ThemeProvider } from '@/features/theme/ThemeProvider'
import { queryClient } from '@/lib/queryClient'
import { OfflineApp } from '@/pwa/OfflineApp'
import { PwaProvider } from '@/pwa/PwaProvider'
import { listen } from '@/pwa/pwaState'
import { registerPwaServiceWorker } from '@/pwa/registerServiceWorker'

const root = createRoot(document.getElementById('root')!)

if (navigator.onLine === false) {
  // Офлайн-старт обходит провайдеры и роутер, чтобы не обращаться к API.
  root.render(
    <StrictMode>
      <OfflineApp />
    </StrictMode>,
  )
} else {
  // Подписки и service worker — до первого рендера, чтобы не пропустить beforeinstallprompt.
  listen()
  registerPwaServiceWorker()

  root.render(
    <StrictMode>
      <PwaProvider>
        <ThemeProvider>
          <QueryClientProvider client={queryClient}>
            <AuthProvider>
              <RouterProvider router={router} />
            </AuthProvider>
          </QueryClientProvider>
        </ThemeProvider>
      </PwaProvider>
    </StrictMode>,
  )
}
