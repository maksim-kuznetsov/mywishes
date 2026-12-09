# Страница списка желаний — упрощение (Implementation Plan)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Упростить страницу редактора списка: свернуть «Настройки» под кнопку, разделить форму желания на блоки «По ссылке»/«Вручную», сделать кнопку «Подтянуть» заметной и заменить «Скопировать» на системный «Поделиться» с подписью в сообщении.

**Architecture:** Только фронтенд React SPA. Логика шаринга (`navigator.share` с откатом на clipboard) выносится в общий хелпер `lib/share.ts` и переиспользуется публичной страницей дарящих и редактором. Остальное — разметка `WishlistEditorPage`/`WishItemForm` и строки i18n. API, домен, схема валидации и `extractUrl` не меняются.

**Tech Stack:** React 19 + TypeScript, react-i18next (ru/en), TailwindCSS, vitest + jsdom.

**Spec:** `docs/superpowers/specs/2026-12-09-wishlist-page-simplify-design.md`

## Global Constraints

- Только фронтенд: не менять API, домен, миграции, `wishItemFormSchema`, `toItemInput`.
- Поведение резолвера (`useResolveProduct`) и очистку ссылки из буфера (`extractUrl`) не менять.
- Состав шер-сообщения публичной страницы дарящих не менять (рефактор без смены поведения).
- i18n — ru и en сразу; ключ должен существовать в обоих файлах.
- Команды верификации: `cd web; npm run lint; npm run build; npm run test`.
- Проект использует oxlint и строгий TS (`tsc -b`); неиспользуемые импорты/переменные — ошибка сборки.
- Существующие тесты `WishItemForm.test.tsx` и `PublicWishlistPage.test.tsx` должны остаться зелёными.

## Review Focus

Режимы отказа, которые спека подразумевает; у каждой строки — unit-тест в задаче, владеющей кодом.

1. Среда без `navigator.share` (десктоп, старый браузер) → клик уходит в копирование ссылки, не падает. → unit-тест Task 1.
2. `navigator.share` есть, но вызов отклонён (пользователь отменил диалог) → результат `'failed'`, в буфер ничего не пишем. → unit-тест Task 1.
3. Ни `navigator.share`, ни `navigator.clipboard` (http/старый браузер) → `'failed'` без исключения. → unit-тест Task 1.
4. Текст не передан (как на публичной странице) → копируется только URL. → unit-тест Task 1.

---

## Task 1: Хелпер `shareLink` + перевод публичной страницы на него

**Files:**
- Create: `web/src/lib/share.ts`
- Test: `web/src/lib/share.test.ts`
- Modify: `web/src/pages/PublicWishlistPage.tsx` (функция `handleShare`)

**Interfaces:**
- Produces: `shareLink(data: { title?: string; text?: string; url: string }): Promise<'shared' | 'copied' | 'failed'>`
- Consumes (в следующих задачах): ничего.

- [ ] **Step 1: Write the failing test**

Создать `web/src/lib/share.test.ts`:

```ts
import { describe, expect, it, vi } from 'vitest'
import { shareLink } from './share'

function setNavigator(key: 'share' | 'clipboard', value: unknown) {
  Object.defineProperty(navigator, key, { value, configurable: true })
}

describe('shareLink', () => {
  it('uses navigator.share and returns "shared"', async () => {
    const share = vi.fn().mockResolvedValue(undefined)
    setNavigator('share', share)

    await expect(shareLink({ title: 'T', text: 'Hello', url: 'https://x/y' })).resolves.toBe('shared')
    expect(share).toHaveBeenCalledWith({ title: 'T', text: 'Hello', url: 'https://x/y' })
  })

  it('returns "failed" and does not touch the clipboard when share is rejected', async () => {
    const writeText = vi.fn()
    setNavigator('share', vi.fn().mockRejectedValue(new Error('cancel')))
    setNavigator('clipboard', { writeText })

    await expect(shareLink({ url: 'https://x/y' })).resolves.toBe('failed')
    expect(writeText).not.toHaveBeenCalled()
  })

  it('falls back to clipboard with text and url when share is unavailable', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    setNavigator('share', undefined)
    setNavigator('clipboard', { writeText })

    await expect(shareLink({ text: 'Hello', url: 'https://x/y' })).resolves.toBe('copied')
    expect(writeText).toHaveBeenCalledWith('Hello\nhttps://x/y')
  })

  it('copies only the url when no text is given', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    setNavigator('share', undefined)
    setNavigator('clipboard', { writeText })

    await expect(shareLink({ url: 'https://x/y' })).resolves.toBe('copied')
    expect(writeText).toHaveBeenCalledWith('https://x/y')
  })

  it('returns "failed" without throwing when neither share nor clipboard is available', async () => {
    setNavigator('share', undefined)
    setNavigator('clipboard', undefined)

    await expect(shareLink({ url: 'https://x/y' })).resolves.toBe('failed')
  })
})
```

- [ ] **Step 2: Run test to verify it fails**

Run: `cd web; npx vitest run src/lib/share.test.ts`
Expected: FAIL — `Failed to resolve import "./share"` (файла ещё нет).

- [ ] **Step 3: Implement `shareLink` in `web/src/lib/share.ts`**

```ts
/**
 * Делится ссылкой: системный диалог, при его отсутствии — копирование.
 * 'failed' — пользователь отменил share или буфер недоступен; исключений не бросаем.
 */
export async function shareLink(data: {
  title?: string
  text?: string
  url: string
}): Promise<'shared' | 'copied' | 'failed'> {
  if (navigator.share) {
    try {
      await navigator.share(data)
      return 'shared'
    } catch {
      return 'failed'
    }
  }
  try {
    await navigator.clipboard.writeText([data.text, data.url].filter(Boolean).join('\n'))
    return 'copied'
  } catch {
    return 'failed'
  }
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `cd web; npx vitest run src/lib/share.test.ts`
Expected: PASS (5 tests).

- [ ] **Step 5: Перевести `PublicWishlistPage.handleShare` на `shareLink`**

В `web/src/pages/PublicWishlistPage.tsx` добавить импорт `import { shareLink } from '@/lib/share'` и заменить функцию `handleShare` (строки ~78–95) на:

```ts
  const handleShare = async () => {
    const result = await shareLink({ title: data.title, url: window.location.href })
    if (result === 'copied') {
      setCopied(true)
      window.setTimeout(() => setCopied(false), 1500)
    }
  }
```

Больше в `handleShare` менять нечего; `copied`/`setCopied` и разметка кнопки остаются как есть.

- [ ] **Step 6: Run full web checks**

Run: `cd web; npm run lint; npm run build; npm run test`
Expected: всё зелёное; `PublicWishlistPage.test.tsx` (в т.ч. «uses navigator.share» и «falls back to clipboard…») проходит без правок.

- [ ] **Step 7: Commit**

```bash
git add web/src/lib/share.ts web/src/lib/share.test.ts web/src/pages/PublicWishlistPage.tsx
git commit -m "refactor(web): extract shareLink helper, reuse on gifter page"
```

---

## Task 2: Кнопка «Поделиться» в редакторе списка

**Files:**
- Modify: `web/src/pages/WishlistEditorPage.tsx`
- Modify: `web/src/locales/ru.json`, `web/src/locales/en.json`

**Interfaces:**
- Consumes: `shareLink` из Task 1.

- [ ] **Step 1: Добавить ключи i18n**

`web/src/locales/ru.json`, секция `wishlist`: **удалить** `"copy": "Скопировать",` и добавить:

```json
    "shareAction": "Поделиться",
    "shareText": "Мой список желаний «{{title}}»",
```

`web/src/locales/en.json`, секция `wishlist`: **удалить** `"copy": "Copy",` и добавить:

```json
    "shareAction": "Share",
    "shareText": "My wishlist “{{title}}”",
```

- [ ] **Step 2: Заменить `handleCopy` на `handleShare`**

В `web/src/pages/WishlistEditorPage.tsx` добавить импорт `import { shareLink } from '@/lib/share'` и заменить функцию `handleCopy`:

```ts
  const handleShare = async () => {
    const result = await shareLink({
      title: data.title,
      text: t('wishlist.shareText', { title: data.title }),
      url: publicUrl(data.slug),
    })
    if (result === 'copied') {
      setCopied(true)
      window.setTimeout(() => setCopied(false), 1500)
    }
  }
```

- [ ] **Step 3: Обновить кнопку**

В карточке `t('wishlist.share')` заменить `onClick={() => void handleCopy()}` на `onClick={() => void handleShare()}`, а подпись `{copied ? t('wishlist.copied') : t('wishlist.copy')}` на:

```tsx
            {copied ? t('wishlist.copied') : t('wishlist.shareAction')}
```

Кнопку «Обновить ссылку» и поле со ссылкой не трогать.

- [ ] **Step 4: Run full web checks**

Run: `cd web; npm run lint; npm run build; npm run test`
Expected: всё зелёное.

- [ ] **Step 5: Manual verification**

Открыть `/app/lists/{id}`: на телефоне «Поделиться» открывает системный диалог, в тексте — «Мой список желаний «…»» и ссылка; на десктопе без Web Share копирует `подпись\nссылка` и показывает «Скопировано».

- [ ] **Step 6: Commit**

```bash
git add web/src/pages/WishlistEditorPage.tsx web/src/locales/ru.json web/src/locales/en.json
git commit -m "feat(web): share wishlist link via system share with a caption"
```

---

## Task 3: «Настройки» под кнопкой в редакторе

**Files:**
- Modify: `web/src/pages/WishlistEditorPage.tsx`

**Interfaces:**
- Consumes: ничего.

- [ ] **Step 1: Добавить состояние раскрытия**

В `web/src/pages/WishlistEditorPage.tsx` рядом с `const [saved, setSaved] = useState(false)` добавить:

```ts
  const [showSettings, setShowSettings] = useState(false)
```

- [ ] **Step 2: Заменить карточку «Настройки» на раскрывающуюся секцию**

Найти `<Card title={t('wishlist.settings')}> … </Card>` (строки ~210–226) и заменить на:

```tsx
      <section className="rounded-app border border-border bg-card">
        <button
          type="button"
          aria-expanded={showSettings}
          onClick={() => setShowSettings((visible) => !visible)}
          className="flex w-full items-center justify-between p-6 text-left"
        >
          <h2 className="text-lg font-semibold">{t('wishlist.settings')}</h2>
          <span aria-hidden="true" className="text-muted">
            {showSettings ? '▾' : '▸'}
          </span>
        </button>
        {showSettings && (
          <div className="px-6 pb-6">
            <WishlistForm
              defaultValues={toFormValues(data)}
              submitLabel={saved ? t('wishlist.saved') : t('wishlist.save')}
              isSubmitting={updateList.isPending}
              error={settingsError}
              onSubmit={handleSaveSettings}
            />
            <label className="mt-4 flex items-center gap-2 text-sm">
              <input
                type="checkbox"
                checked={hideReservations}
                onChange={(event) => setHideOverride(event.target.checked)}
              />
              <span>{t('wishlist.hideReservations')}</span>
            </label>
          </div>
        )}
      </section>
```

`Card` остаётся для карточек «Публичная ссылка» и «Желания».

- [ ] **Step 3: Run full web checks**

Run: `cd web; npm run lint; npm run build; npm run test`
Expected: всё зелёное.

- [ ] **Step 4: Manual verification**

Открыть `/app/lists/{id}`: «Настройки» свёрнуты при открытии (виден только заголовок с шевроном `▸`), клик раскрывает форму (`▾`), сохранение и чекбокс «Скрывать от меня, кто что дарит» работают как раньше.

- [ ] **Step 5: Commit**

```bash
git add web/src/pages/WishlistEditorPage.tsx
git commit -m "feat(web): collapse wishlist settings behind a toggle"
```

---

## Task 4: Два блока в форме желания

**Files:**
- Modify: `web/src/features/wishlists/WishItemForm.tsx`
- Modify: `web/src/locales/ru.json`, `web/src/locales/en.json`

**Interfaces:**
- Consumes: ничего.

- [ ] **Step 1: Добавить ключи i18n**

`web/src/locales/ru.json`, секция `items`: добавить

```json
    "byLink": "По ссылке",
    "manual": "Вручную",
```

`web/src/locales/en.json`, секция `items`: добавить

```json
    "byLink": "By link",
    "manual": "Manually",
```

- [ ] **Step 2: Разделить форму на два блока**

В `web/src/features/wishlists/WishItemForm.tsx` в блоке `return (<form …>)`:

1. Обернуть текущую группу с полем `url` (label + `errors.url` + `{!resolveHidden && …}`) в блок:

```tsx
      <div className="rounded-app border border-border p-3">
        <p className="mb-2 text-xs font-medium text-muted">{t('items.byLink')}</p>
        <div className="flex flex-col gap-1 text-sm">
          {/* текущее содержимое группы url как есть */}
        </div>
      </div>
```

2. Кнопке резолва заменить классы с
   `self-start rounded-app border border-border px-3 py-2 text-sm hover:bg-border/50 disabled:opacity-50`
   на
   `self-start rounded-app bg-primary px-3 py-2 text-sm font-medium text-primary-foreground hover:opacity-90 disabled:opacity-50`.

3. Обернуть оставшиеся поля (`title`, `description`, `price`, `imageUrl`, загрузка файла + `uploadError`, `priority`) в блок:

```tsx
      <div className="flex flex-col gap-3 rounded-app border border-border p-3">
        <p className="text-xs font-medium text-muted">{t('items.manual')}</p>
        {/* поля как есть */}
      </div>
```

Блок `{error && …}` и ряд кнопок submit/cancel остаются прямыми детьми формы, после обоих блоков. Разметку внутри блоков и `register`/`errors` не менять.

- [ ] **Step 3: Run full web checks**

Run: `cd web; npm run lint; npm run build; npm run test`
Expected: всё зелёное; `WishItemForm.test.tsx` (поле `input[name="url"]`, кнопка «Подтянуть данные») проходит без правок.

- [ ] **Step 4: Manual verification**

На `/app/lists/{id}` открыть «Добавить желание»: видны два блока «По ссылке» и «Вручную», кнопка «Подтянуть данные» залита основным цветом; вставка ссылки + «Подтянуть» заполняет поля; сохранение без ссылки (только ручные поля) работает; при выключенном резолвере (`404`) кнопки резолва нет, поле ссылки остаётся.

- [ ] **Step 5: Commit**

```bash
git add web/src/features/wishlists/WishItemForm.tsx web/src/locales/ru.json web/src/locales/en.json
git commit -m "feat(web): split wish form into link and manual blocks"
```

---

## Task 5: Дополнить спеку импорта датированной записью

**Files:**
- Modify: `docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md`

**Interfaces:**
- Consumes: коммиты Task 4 (и Task 2/3, если упоминаются).

- [ ] **Step 1: Узнать короткий хеш кода**

Run: `git log --oneline -6`
Найти хеш коммита с сообщением `feat(web): split wish form into link and manual blocks`.

- [ ] **Step 2: Дополнить §10 новой записью**

В `docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md`, в конец списка §10 добавить пункт:

```markdown
20. **Форма желания разделена на блоки, кнопка заметнее** (уточнено 2026-12-09,
    коммит `<хеш из Step 1>`). Поле ссылки и кнопка «Подтянуть данные» вынесены
    в блок «По ссылке», остальные поля — в блок «Вручную»; кнопка резолва стала
    залитой (`primary`). Разметка и i18n (`items.byLink`, `items.manual`) — только
    фронтенд, поведение резолвера и `extractUrl` не менялись. Отдельно: в
    редакторе списка «Настройки» свёрнуты за кнопку, а «Скопировать» заменено на
    «Поделиться» (`navigator.share` с откатом на clipboard, общий хелпер
    `lib/share.ts`).
```

- [ ] **Step 3: Commit**

```bash
git add docs/superpowers/specs/2026-12-06-marketplace-wish-import-design.md
git commit -m "docs(spec): note wish form blocks and share button"
```
