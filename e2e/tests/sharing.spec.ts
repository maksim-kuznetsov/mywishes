import { expect, test } from '@playwright/test'
import {
  addItem,
  createWishlist,
  itemRow,
  itemsSection,
  openWishlist,
  readPublicPath,
  readStoredReservations,
  registerUser,
  uniqueEmail,
} from './helpers'

test.describe('sharing, guest reservation and surprise protection', () => {
  test('public page renders, a guest reserves an item, and the owner never sees who', async ({
    page,
    browser,
  }) => {
    page.on('dialog', (dialog) => void dialog.accept())

    const ownerName = 'Мария Секретная'
    const guestName = 'Иван Даритель'
    const listTitle = 'Список подарков'

    // --- Owner setup -------------------------------------------------------
    await registerUser(page, uniqueEmail(), ownerName)
    await createWishlist(page, {
      title: listTitle,
      occasion: 'NewYear',
      date: '2030-12-31',
      theme: 'warm',
    })
    await openWishlist(page, listTitle)
    await addItem(page, { title: 'Плед', price: '2500', priority: 'Medium' })
    await addItem(page, { title: 'Термокружка', price: '900', priority: 'Low' })

    const publicPath = await readPublicPath(page)
    expect(publicPath).toMatch(/^\/w\/.+/)

    // --- Flow 2: anonymous public page ------------------------------------
    const guestContext = await browser.newContext({ locale: 'ru-RU' })
    const guest = await guestContext.newPage()
    guest.on('dialog', (dialog) => void dialog.accept())

    await guest.goto(publicPath)
    await expect(guest.getByRole('heading', { name: listTitle })).toBeVisible()
    await expect(guest.getByText(`Список: ${ownerName}`)).toBeVisible()
    await expect(guest.getByText('Плед', { exact: true })).toBeVisible()
    await expect(guest.getByText('Термокружка', { exact: true })).toBeVisible()

    // Free items show "Свободно" and never the "Занято" badge.
    const plegCard = guest.locator('li').filter({ hasText: 'Плед' })
    await expect(plegCard.getByText('Свободно')).toBeVisible()
    await expect(plegCard.getByText('Занято', { exact: true })).toHaveCount(0)

    // --- Flow 3: guest reserves the item ----------------------------------
    await plegCard.getByRole('button', { name: 'Я подарю' }).click()
    await plegCard.getByPlaceholder('Ваше имя').fill(guestName)
    await plegCard.getByRole('button', { name: 'Я подарю' }).click()
    await expect(plegCard.getByText('Вы взяли')).toBeVisible()

    // Token persisted to localStorage under the documented key.
    const reservations = await readStoredReservations(guest)
    expect(reservations.length).toBeGreaterThan(0)
    const token = reservations[0].token
    expect(token).toBeTruthy()

    // Reservation survives a reload (read back from localStorage).
    await guest.reload()
    await expect(guest.locator('li').filter({ hasText: 'Плед' }).getByText('Вы взяли')).toBeVisible()

    // --- Flow 4: surprise protection — owner sees no bookings by default --
    await page.reload()
    const shareSection = page
      .locator('section')
      .filter({ has: page.getByRole('heading', { name: 'Публичная ссылка' }) })
    // hideReservationsFromOwner defaults to true: no count, no badge.
    await expect(shareSection).not.toContainText('Занято')
    await expect(itemRow(page, 'Плед').getByText('Занято', { exact: true })).toHaveCount(0)
    // The guest's name must never leak to the owner.
    await expect(page.locator('body')).not.toContainText(guestName)

    // Turning the setting off reveals only the aggregate, never the name.
    const settingsSection = page
      .locator('section')
      .filter({ has: page.getByRole('heading', { name: 'Настройки', exact: true }) })
    // Settings are collapsed by default — expand the disclosure before editing.
    await settingsSection.getByRole('button', { name: 'Настройки' }).click()
    await settingsSection.getByRole('checkbox').uncheck()
    await settingsSection.getByRole('button', { name: 'Сохранить' }).click()
    await expect(shareSection).toContainText('Занято: 1')
    await expect(itemRow(page, 'Плед').getByText('Занято', { exact: true })).toBeVisible()
    await expect(page.locator('body')).not.toContainText(guestName)

    // --- Flow 3 continued: manage the reservation -------------------------
    await guest.goto(`/r/${token}`)
    await expect(guest.getByRole('heading', { name: 'Ваша бронь' })).toBeVisible()
    const details = guest.locator('dl')
    await expect(details).toContainText('Зарезервировано')

    await guest.getByRole('button', { name: 'Отметить' }).click()
    await expect(details).toContainText('Куплено')

    await guest.getByRole('button', { name: 'Отменить бронь' }).click()
    await expect(guest.getByText('Бронь отменена.')).toBeVisible()

    // Item is free again on the public page.
    await guest.goto(publicPath)
    const freeAgain = guest.locator('li').filter({ hasText: 'Плед' })
    await expect(freeAgain.getByText('Свободно')).toBeVisible()
    await expect(freeAgain.getByText('Занято', { exact: true })).toHaveCount(0)

    // The owner's copy also shows it free after a refresh.
    await page.reload()
    await expect(itemsSection(page).getByText('Занято', { exact: true })).toHaveCount(0)

    await guestContext.close()
  })
})
