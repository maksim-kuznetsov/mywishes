# Вырезание ссылки из текста буфера (Implementation Plan)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Когда в поле «Ссылка» формы желания попадает строка вида «описание + URL» из буфера магазина, оставить в поле только ссылку — на вставке и перед разбором.

**Architecture:** Только фронтенд React SPA. Чистый разбор строки выносится в `lib/extractUrl.ts`; `WishItemForm` вызывает его в `onPaste` поля и в начале `onResolve`. API, схему `wishItemFormSchema` и бэкенд не трогаем.

**Tech Stack:** React 19 + TypeScript, react-hook-form, react-i18next (ru/en), vitest + @testing-library/react.

**Spec:** `docs/superpowers/specs/2026-12-07-clipboard-url-extract-design.md`

## Global Constraints

- Только фронтенд: не менять API, домен, миграции, `wishItemFormSchema` и бэкенд-allowlist.
- Ссылка — только со схемой `http://`/`https://`; ссылки без схемы и deep-link'и (`wildberries://`) не поддерживаем.
- Если в тексте нет ссылки — вставка и разбор идут как раньше (поле не подменяется, не режем содержимое).
- Команды верификации: `cd web; npm run lint; npm run build; npm run test`.
- oxlint + строгий TS (`tsc -b`): неиспользуемые импорты/переменные — ошибка сборки.

## Review Focus

Входные данные, которые спека подразумевает, но обычные проверки могут пропустить. Тест прикреплён к задаче, владеющей кодом; где теста нет — явный шаг ручной проверки.

1. В буфере «описание + ссылка» одной строкой → в поле остаётся только URL. → тест Task 2 (вставка).
2. В поле уже есть текст, идёт вставка → поле становится только ссылкой (не «склеивается»). → тест Task 2.
3. В буфере нет ссылки → вставка проходит как есть, поле не затирается. → unit-тест Task 1 (`null`) + ручная проверка Task 2.
4. Ссылка с хвостовой пунктуацией/кавычкой (`.`, `,`, `»`) → пунктуация срезается, схема/путь не портятся. → unit-тест Task 1.
5. В тексте несколько URL → берём первый. → unit-тест Task 1.

---

## Task 1: Хелпер `extractUrl`

**Files:**
- Create: `web/src/lib/extractUrl.ts`
- Test: `web/src/lib/extractUrl.test.ts`

**Interfaces:**
- Produces: `extractUrl(text: string): string | null` — первый `http(s)://…` в строке без хвостовой пунктуации, либо `null`.

- [ ] **Step 1: Write the failing test**

Создать `web/src/lib/extractUrl.test.ts`:

```ts
import { describe, expect, it } from 'vitest'
import { extractUrl } from './extractUrl'

describe('extractUrl', () => {
  it('returns a clean url unchanged', () => {
    expect(extractUrl('https://www.wildberries.ru/catalog/150129790/detail.aspx')).toBe(
      'https://www.wildberries.ru/catalog/150129790/detail.aspx',
    )
  })

  it('pulls the link out of surrounding description text', () => {
    expect(
      extractUrl('Кроссовки Nike — https://www.wildberries.ru/catalog/150129790/detail.aspx'),
    ).toBe('https://www.wildberries.ru/catalog/150129790/detail.aspx')
  })

  it('strips trailing punctuation and quotes', () => {
    expect(extractUrl('Смотрите https://www.ozon.ru/product/x-1/.')).toBe('https://www.ozon.ru/product/x-1/')
    expect(extractUrl('Ссылка: https://example.com/a?b=1, и всё')).toBe('https://example.com/a?b=1')
    expect(extractUrl('«https://example.com/x»')).toBe('https://example.com/x')
  })

  it('keeps the first url when there are several', () => {
    expect(extractUrl('https://a.com/1\nhttps://b.com/2')).toBe('https://a.com/1')
  })

  it('returns null when there is no url', () => {
    expect(extractUrl('без ссылки')).toBeNull()
    expect(extractUrl('')).toBeNull()
  })
})
```

- [ ] **Step 2: Run test to verify it fails**

Run: `cd web; npx vitest run src/lib/extractUrl.test.ts`
Expected: FAIL — модуль `./extractUrl` не найден.

- [ ] **Step 3: Implement `extractUrl` in `web/src/lib/extractUrl.ts`**

```ts
const URL_PATTERN = /https?:\/\/[^\s"'<>]+/i
const TRAILING_PUNCTUATION = /[.,;:!?)\]}>»"']+$/

/** Первая http(s)-ссылка в строке без хвостовой пунктуации; `null`, если её нет. */
export function extractUrl(text: string): string | null {
  const match = URL_PATTERN.exec(text)
  return match ? match[0].replace(TRAILING_PUNCTUATION, '') : null
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `cd web; npx vitest run src/lib/extractUrl.test.ts`
Expected: PASS — 5 тестов зелёные.

- [ ] **Step 5: Commit**

```bash
git add web/src/lib/extractUrl.ts web/src/lib/extractUrl.test.ts
git commit -m "feat(web): extract first url from pasted text"
```

---

## Task 2: Поле «Ссылка» в `WishItemForm`

**Files:**
- Modify: `web/src/features/wishlists/WishItemForm.tsx`
- Test: `web/src/features/wishlists/WishItemForm.test.tsx`

**Interfaces:**
- Consumes: `extractUrl(text)` из Task 1.
- Produces: —

- [ ] **Step 1: Write the failing test**

Создать `web/src/features/wishlists/WishItemForm.test.tsx`:

```tsx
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
```

- [ ] **Step 2: Run test to verify it fails**

Run: `cd web; npx vitest run src/features/wishlists/WishItemForm.test.tsx`
Expected: FAIL — при вставке в поле остаётся весь текст; `onResolve` шлёт строку целиком.

- [ ] **Step 3: Вырезать ссылку при вставке**

В `web/src/features/wishlists/WishItemForm.tsx`:
- в импорт из `react` добавить `type ClipboardEvent`: `import { useState, type ChangeEvent, type ClipboardEvent } from 'react'`;
- добавить `import { extractUrl } from '@/lib/extractUrl'`;
- после вычисления `imageUrl` (строка с `useWatch({ control, name: 'imageUrl' })`) добавить обработчик:

```tsx
  const onUrlPaste = (event: ClipboardEvent<HTMLInputElement>) => {
    const extracted = extractUrl(event.clipboardData.getData('text'))
    if (!extracted) {
      return
    }
    event.preventDefault()
    setValue('url', extracted, { shouldDirty: true })
    setResolveMessage(null)
  }
```

- на `input` поля `url` после `{...register('url', { onChange: () => setResolveMessage(null) })}` добавить `onPaste={onUrlPaste}` (проброс идёт после spread, поэтому не перезатирается).

- [ ] **Step 4: Вырезать ссылку перед разбором**

В `onResolve` заменить первые строки:

```tsx
    const currentUrl = getValues('url')?.trim()
    if (!currentUrl) {
      return
    }
```

на:

```tsx
    const raw = getValues('url')?.trim()
    if (!raw) {
      return
    }
    const currentUrl = extractUrl(raw) ?? raw
    if (currentUrl !== raw) {
      setValue('url', currentUrl, { shouldDirty: true })
    }
```

Остальное тело `onResolve` (`mutateAsync(currentUrl)` и ниже) не менять.

- [ ] **Step 5: Run test to verify it passes**

Run: `cd web; npx vitest run src/features/wishlists/WishItemForm.test.tsx`
Expected: PASS — 2 теста зелёные.

- [ ] **Step 6: Линт, сборка и все тесты**

Run: `cd web; npm run lint; npm run build; npm run test`
Expected: все три команды зелёные; `extractUrl.test.ts` и существующие тесты проходят.

- [ ] **Step 7: Ручная проверка вставки без ссылки**

Run: `cd web; npm run dev`

В форме добавления желания вставить в поле «Ссылка» текст без URL (например `просто текст`) → поле остаётся как есть, ничего не подменяется (Review Focus, п.3).

- [ ] **Step 8: Commit**

```bash
git add web/src/features/wishlists/WishItemForm.tsx web/src/features/wishlists/WishItemForm.test.tsx
git commit -m "feat(web): keep only the link when pasting into url field"
```

Запомнить хеш этого коммита (`git log -1 --format=%h`) — он понадобится в Task 3.

---

## Task 3: Дополнить спеку импорта

**Files:**
- Modify: `docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md` (§5.2, §10)

**Interfaces:**
- Consumes: хеш коммита из Task 2.
- Produces: —

- [ ] **Step 1: Дополнить §10 новой записью**

В конце списка §10 «Решения, принятые builder'ом» добавить пунктом 17:

```
17. **Ссылку из буфера вырезаем на фронте** (уточнено 2026-12-07, коммит <hash Task 2>).
    Магазины кладут в буфер описание вместе с URL; `extractUrl` (web/src/lib/extractUrl.ts)
    оставляет в поле «Ссылка» первый `http(s)://…` — при вставке (`onPaste`) и ещё раз
    перед `onResolve`. `wishItemFormSchema` и строгий бэкенд-allowlist не меняются.
```

- [ ] **Step 2: Дополнить §5.2 упоминанием**

В `§5.2 Frontend`, к абзацу про `WishItemForm.tsx` (после списка про клик по кнопке), добавить строку:

```
- Поле `url` чистится от текста буфера: `onPaste` оставляет только первую
  `http(s)`-ссылку (`extractUrl`), то же вырезание повторяется в `onResolve`
  *(2026-12-07, коммит <hash Task 2>)*.
```

- [ ] **Step 3: Commit**

```bash
git add docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md
git commit -m "docs(spec): pasted-link extraction for url field"
```

---

## Self-Review

**Spec coverage:** §5 дизайна (хелпер `extractUrl`) → Task 1; §5 (вызовы `onPaste` и `onResolve`) → Task 2; §6 (тесты, линт, сборка, ручная проверка) → Task 2 Steps 5–7; §7 (дополнение спеки импорта) → Task 3. Пробелов нет.

**Step scan:** каждая ступень — одна правка с проверяемым результатом. Тела даны только для чистого разбора и точных фрагментов правки; остальное — сигнатуры и шаги `setValue`. «decide-nothing» строк нет.

**Type consistency:** `extractUrl(text: string): string | null` совпадает между Task 1 и обоими вызовами в Task 2. Имена (`raw`, `currentUrl`, `onUrlPaste`, `extracted`) согласованы между шагами правки и тестом.

**Review Focus:** п.1–2 → тесты Task 2 (в т.ч. явная вставка поверх текста); п.3 → unit-тест Task 1 (`null`) + ручная проверка Task 2 Step 7; п.4–5 → unit-тест Task 1.

**Proportion:** план короче спеки; код в телах — один чистый разбор и точные фрагменты правки, без транскрипта компонента.
