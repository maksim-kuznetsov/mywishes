import { expect, type Locator, type Page } from '@playwright/test'

/** Satisfies Identity's default password policy (upper + lower + digit + symbol, length >= 8). */
export const PASSWORD = 'E2ePassword1!'

/** Unique per run so the persistent PostgreSQL database never sees a duplicate email. */
export function uniqueEmail(): string {
  const rand = Math.random().toString(36).slice(2, 8)
  return `e2e_${Date.now()}_${rand}@example.com`
}

export async function registerUser(page: Page, email: string, displayName: string): Promise<void> {
  await page.goto('/register')
  await page.getByLabel('Отображаемое имя').fill(displayName)
  await page.getByLabel('Email').fill(email)
  await page.getByLabel('Пароль').fill(PASSWORD)
  await page.getByRole('button', { name: 'Зарегистрироваться' }).click()
  await expect(page).toHaveURL(/\/app$/)
  await expect(page.getByRole('heading', { name: 'Мои списки' })).toBeVisible()
}

export async function createWishlist(
  page: Page,
  opts: { title: string; occasion?: string; date?: string; theme?: string },
): Promise<void> {
  await page.getByRole('button', { name: 'Новый список' }).click()
  const form = page.locator('form')
  await form.getByLabel('Название').fill(opts.title)
  if (opts.occasion) {
    await form.getByLabel('Повод').selectOption(opts.occasion)
  }
  if (opts.date) {
    await form.getByLabel('Дата').fill(opts.date)
  }
  if (opts.theme) {
    await form.getByLabel('Оформление').selectOption(opts.theme)
  }
  await form.getByRole('button', { name: 'Новый список' }).click()
  await expect(page.getByRole('link', { name: opts.title })).toBeVisible()
}

export async function openWishlist(page: Page, title: string): Promise<void> {
  await page.getByRole('link', { name: title }).click()
  await expect(page).toHaveURL(/\/app\/lists\//)
  await expect(page.getByRole('heading', { name: title })).toBeVisible()
}

/** The list-editor card that holds wish items (scopes selectors around the "Желания" heading). */
export function itemsSection(page: Page): Locator {
  return page
    .locator('section')
    .filter({ has: page.getByRole('heading', { name: 'Желания', exact: true }) })
}

/** A single wish item row identified by its (unique) title. */
export function itemRow(page: Page, title: string): Locator {
  return itemsSection(page).locator('li').filter({ hasText: title })
}

export async function addItem(
  page: Page,
  opts: { title: string; price?: string; priority?: string },
): Promise<void> {
  const section = itemsSection(page)
  await section.getByRole('button', { name: 'Добавить желание' }).click()
  const form = section.locator('form')
  await form.getByLabel('Название').fill(opts.title)
  if (opts.price) {
    await form.getByLabel('Цена').fill(opts.price)
  }
  if (opts.priority) {
    await form.getByLabel('Приоритет').selectOption(opts.priority)
  }
  await form.getByRole('button', { name: 'Добавить желание' }).click()
  await expect(section.getByText(opts.title, { exact: true })).toBeVisible()
}

/** Reads the share card and returns the public path, e.g. `/w/abc123`. */
export async function readPublicPath(page: Page): Promise<string> {
  const shareSection = page
    .locator('section')
    .filter({ has: page.getByRole('heading', { name: 'Публичная ссылка' }) })
  const href = (await shareSection.locator('code').first().innerText()).trim()
  expect(href).toContain('/w/')
  return new URL(href).pathname
}

export type StoredReservation = { itemId: string; token: string }

export async function readStoredReservations(page: Page): Promise<StoredReservation[]> {
  const raw = await page.evaluate(() => window.localStorage.getItem('mywishes.reservations'))
  return raw ? (JSON.parse(raw) as StoredReservation[]) : []
}
