import { fireEvent, render, screen, waitFor } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import i18n from '@/i18n'
import type { WishItemFormValues } from './forms'

const resolve = vi.hoisted(() => ({ mutateAsync: vi.fn() }))
vi.mock('@/features/products/queries', () => ({ useResolveProduct: () => resolve }))

import { WishItemForm } from './WishItemForm'

function values(): WishItemFormValues {
  return { title: 'T', description: '', url: '', imageUrl: '', price: '', priority: 'Medium' }
}

function urlInput(container: HTMLElement): HTMLInputElement {
  const input = container.querySelector<HTMLInputElement>('input[name="url"]')
  if (!input) throw new Error('url input not found')
  return input
}

describe('WishItemForm url field', () => {
  it('keeps only the link when pasting text with a description', async () => {
    await i18n.changeLanguage('ru')
    resolve.mutateAsync.mockReset()
    const { container } = render(
      <WishItemForm defaultValues={values()} submitLabel="Save" onSubmit={() => {}} />,
    )

    fireEvent.paste(urlInput(container), {
      clipboardData: {
        getData: () => 'Кроссовки Nike — https://www.wildberries.ru/catalog/150129790/detail.aspx',
      },
    })

    expect(urlInput(container)).toHaveValue(
      'https://www.wildberries.ru/catalog/150129790/detail.aspx',
    )
  })

  it('replaces the whole field when pasting into a non-empty url', async () => {
    await i18n.changeLanguage('ru')
    resolve.mutateAsync.mockReset()
    const { container } = render(
      <WishItemForm
        defaultValues={{ ...values(), url: 'старый текст' }}
        submitLabel="Save"
        onSubmit={() => {}}
      />,
    )

    fireEvent.paste(urlInput(container), {
      clipboardData: { getData: () => 'описание https://www.ozon.ru/product/x-1' },
    })

    expect(urlInput(container)).toHaveValue('https://www.ozon.ru/product/x-1')
  })

  it('extracts the link on resolve even if it was not pasted', async () => {
    await i18n.changeLanguage('ru')
    resolve.mutateAsync.mockReset()
    resolve.mutateAsync.mockResolvedValue({ resolved: false })
    const { container } = render(
      <WishItemForm defaultValues={values()} submitLabel="Save" onSubmit={() => {}} />,
    )

    fireEvent.change(urlInput(container), {
      target: { value: 'Кроссовки Nike — https://www.wildberries.ru/catalog/150129790/detail.aspx' },
    })
    fireEvent.click(screen.getByRole('button', { name: 'Подтянуть данные' }))

    await waitFor(() =>
      expect(resolve.mutateAsync).toHaveBeenCalledWith(
        'https://www.wildberries.ru/catalog/150129790/detail.aspx',
      ),
    )
    expect(urlInput(container)).toHaveValue(
      'https://www.wildberries.ru/catalog/150129790/detail.aspx',
    )
  })
})
