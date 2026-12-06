import { useTranslation } from 'react-i18next'
import { supportedLanguages } from '@/i18n'

export function LanguageSwitcher() {
  const { i18n } = useTranslation()
  const current = (i18n.resolvedLanguage ?? 'ru').slice(0, 2)

  return (
    <select
      aria-label="Language"
      value={current}
      onChange={(event) => void i18n.changeLanguage(event.target.value)}
      className="rounded-app border border-border bg-transparent px-2 py-1 text-xs"
    >
      {supportedLanguages.map((lng) => (
        <option key={lng} value={lng}>
          {lng.toUpperCase()}
        </option>
      ))}
    </select>
  )
}
