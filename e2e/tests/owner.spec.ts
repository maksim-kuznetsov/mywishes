import { expect, test } from '@playwright/test'
import {
  addItem,
  createWishlist,
  itemRow,
  itemsSection,
  openWishlist,
  registerUser,
  uniqueEmail,
} from './helpers'

test.describe('owner flow', () => {
  test('registers, creates a wishlist and manages its items', async ({ page }) => {
    page.on('dialog', (dialog) => void dialog.accept())

    await registerUser(page, uniqueEmail(), 'Владелец Списка')

    const listTitle = 'Список на день рождения'
    await createWishlist(page, {
      title: listTitle,
      occasion: 'Birthday',
      date: '2030-06-15',
      theme: 'festive',
    })
    await openWishlist(page, listTitle)

    // Add two items.
    await addItem(page, { title: 'Книга', price: '1200', priority: 'High' })
    await addItem(page, { title: 'Наушники', price: '8000', priority: 'MustHave' })

    const section = itemsSection(page)
    await expect(section.locator('li')).toHaveCount(2)

    // Both start as free.
    await expect(itemRow(page, 'Книга').getByText('Свободно')).toBeVisible()
    await expect(itemRow(page, 'Наушники').getByText('Свободно')).toBeVisible()

    // Initial order: Книга, Наушники.
    await expect(section.locator('li').nth(0)).toContainText('Книга')
    await expect(section.locator('li').nth(1)).toContainText('Наушники')

    // Reorder: move Наушники above Книга and confirm the DOM order changed.
    await itemRow(page, 'Наушники').getByRole('button', { name: 'Выше' }).click()
    await expect(section.locator('li').nth(0)).toContainText('Наушники')
    await expect(section.locator('li').nth(1)).toContainText('Книга')

    // Edit an item.
    await itemRow(page, 'Книга').getByRole('button', { name: 'Изменить' }).click()
    const editForm = section.locator('form')
    await editForm.getByLabel('Название').fill('Книга (2-е издание)')
    await editForm.getByRole('button', { name: 'Сохранить' }).click()
    await expect(section.getByText('Книга (2-е издание)', { exact: true })).toBeVisible()
    await expect(section.locator('li')).toHaveCount(2)

    // Delete an item.
    await itemRow(page, 'Наушники').getByRole('button', { name: 'Удалить' }).click()
    await expect(section.locator('li')).toHaveCount(1)
    await expect(section.getByText('Наушники', { exact: true })).toHaveCount(0)
  })
})
