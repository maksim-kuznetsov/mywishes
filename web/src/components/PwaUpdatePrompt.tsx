import { useTranslation } from 'react-i18next'
import { usePwa } from '@/pwa/PwaProvider'

export function PwaUpdatePrompt() {
  const { t } = useTranslation()
  const { updateAvailable, applyUpdate, dismissUpdate } = usePwa()

  if (!updateAvailable) {
    return null
  }

  return (
    <div className="rounded-app border border-border bg-card p-3 text-sm">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <span>{t('pwa.updateText')}</span>
        <span className="flex gap-2">
          <button
            type="button"
            onClick={() => void applyUpdate()}
            className="rounded-app bg-primary px-3 py-1.5 text-primary-foreground hover:opacity-90"
          >
            {t('pwa.updateAction')}
          </button>
          <button
            type="button"
            onClick={dismissUpdate}
            className="rounded-app border border-border px-3 py-1.5 hover:bg-border/50"
          >
            {t('pwa.updateLater')}
          </button>
        </span>
      </div>
    </div>
  )
}
