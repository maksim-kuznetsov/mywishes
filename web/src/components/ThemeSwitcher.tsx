import { useTranslation } from 'react-i18next'
import { useTheme } from 'next-themes'

export function ThemeSwitcher() {
  const { t } = useTranslation()
  const { theme, setTheme } = useTheme()

  return (
    <select
      aria-label={t('common.theme')}
      value={theme ?? 'system'}
      onChange={(event) => setTheme(event.target.value)}
      className="rounded-app border border-border bg-transparent px-2 py-1 text-xs"
    >
      <option value="system">{t('common.themeSystem')}</option>
      <option value="light">{t('common.themeLight')}</option>
      <option value="dark">{t('common.themeDark')}</option>
    </select>
  )
}
