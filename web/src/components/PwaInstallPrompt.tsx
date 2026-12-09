import { useTranslation } from 'react-i18next'
import { usePwa } from '@/pwa/PwaProvider'

export function PwaInstallPrompt() {
  const { t } = useTranslation()
  const { installAvailable, iosInstallHintAvailable, promptInstall, dismissInstall } = usePwa()

  if (!installAvailable && !iosInstallHintAvailable) {
    return null
  }

  return (
    <div className="rounded-app border border-border bg-card p-3 text-sm">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span>{installAvailable ? t('pwa.installText') : t('pwa.iosHint')}</span>
        <span className="flex gap-2">
          {installAvailable ? (
            <>
              <button
                type="button"
                onClick={() => void promptInstall()}
                className="rounded-app bg-primary px-3 py-1.5 text-primary-foreground hover:opacity-90"
              >
                {t('pwa.installAction')}
              </button>
              <button
                type="button"
                onClick={dismissInstall}
                className="rounded-app border border-border px-3 py-1.5 hover:bg-border/50"
              >
                {t('pwa.installLater')}
              </button>
            </>
          ) : (
            <button
              type="button"
              onClick={dismissInstall}
              className="rounded-app border border-border px-3 py-1.5 hover:bg-border/50"
            >
              {t('pwa.iosOk')}
            </button>
          )}
        </span>
      </div>
    </div>
  )
}
