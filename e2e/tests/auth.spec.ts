import { expect, test } from '@playwright/test'

test.describe('auth guard and chrome', () => {
  test('opening /app while logged out redirects to /login', async ({ page }) => {
    await page.goto('/app')
    await expect(page).toHaveURL(/\/login$/)
    await expect(page.getByRole('heading', { name: 'Вход' })).toBeVisible()
  })

  test('language and theme switchers work without crashing the page', async ({ page }) => {
    await page.goto('/')
    await expect(page.getByRole('heading', { name: /Ваш вишлист/ })).toBeVisible()

    // Switch RU -> EN via the language select.
    await page.getByLabel('Language').selectOption('en')
    await expect(page.getByRole('heading', { name: /Your wishlist/ })).toBeVisible()

    // Toggle the theme (label is localized: "Theme" in EN).
    await page.getByLabel('Theme').selectOption('dark')
    await expect(page.locator('html')).toHaveClass(/dark/)

    await page.getByLabel('Theme').selectOption('light')
    await expect(page.getByRole('heading', { name: /Your wishlist/ })).toBeVisible()
  })
})
