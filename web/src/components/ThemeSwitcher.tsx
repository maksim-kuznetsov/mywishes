import { useTranslation } from 'react-i18next'
import { useTheme } from '@/features/theme/ThemeProvider'

export function ThemeSwitcher() {
  const { t } = useTranslation()
  const { theme, setTheme } = useTheme()

  return (
    <select
      aria-label={t('common.theme')}
      value={theme}
      onChange={(event) => setTheme(event.target.value as 'light' | 'dark' | 'system')}
      className="rounded-app border border-border bg-transparent px-2 py-1 text-xs"
    >
      <option value="system">{t('common.themeSystem')}</option>
      <option value="light">{t('common.themeLight')}</option>
      <option value="dark">{t('common.themeDark')}</option>
    </select>
  )
}
