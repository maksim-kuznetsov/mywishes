# Публичная страница для дарящих — удобство (Implementation Plan)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Сделать публичную страницу `/w/{slug}` удобнее для дарящего — заметная ссылка в магазин с favicon, шеринг, счётчик свободного, фильтр «Скрыть занятое» и мобильная эргономика.

**Architecture:** Только фронтенд React SPA. Вся логика строится на уже приходящих с сервера полях (`url`, `isReserved`, `itemCount`, `reservedCount`); API, домен и миграции не трогаем. Чистая логика разбора `url` выносится в `lib/shopLink.ts`, остальное — разметка страницы и строки i18n.

**Tech Stack:** React 19 + TypeScript, react-i18next (ru/en), TailwindCSS, vitest.

**Spec:** `docs/superpowers/specs/2026-12-07-gifter-page-convenience-design.md`

## Global Constraints

- Только фронтенд: не менять API, домен, миграции.
- i18n — ru и en сразу; новые ключи в секции `publicPage`.
- Favicon магазина — `${origin}/favicon.ico` из `item.url` на клиенте; третьи стороны (favicon-сервисы) запрещены; схема (http/https) сохраняется из `url`.
- Порядок желаний владельца (`sortOrder`) не менять; приоритет не сортировать.
- Ничто не должно раскрывать личность дарителя — фильтр работает только по `isReserved`.
- Команды верификации: `cd web; npm run lint; npm run build; npm run test`.
- Проект использует oxlint и строгий TS (`tsc -b`); неиспользуемые импорты/переменные — ошибка сборки.

## Review Focus

Входные данные и режимы отказа, которые спека подразумевает, но обычные тесты не покрывают. Тест прикреплён к задаче, владеющей кодом; где теста нет — явный шаг ручной проверки в той же задаче.

1. В БД лежит `item.url` без схемы / относительный / `javascript:` → страница не падает и не рисует ссылку в магазин. → unit-тест Task 1.
2. В `item.url` есть путь, query и порт → favicon берётся только из `scheme://host`. → unit-тест Task 1.
3. У магазина нет `favicon.ico` (404/таймаут) → иконка скрывается, ссылка остаётся текстом. → ручная проверка Task 2.
4. `navigator.share` и `navigator.clipboard` недоступны (http, старый браузер) → клик «Поделиться» не бросает исключение. → ручная проверка Task 2.
5. Все позиции заняты + фильтр включён → сетка пустая, состояние читаемое (не «битый» экран). → ручная проверка Task 2.

---

## Task 1: Хелпер ссылки в магазин (`shopLink`)

**Files:**
- Create: `web/src/lib/shopLink.ts`
- Test: `web/src/lib/shopLink.test.ts`

**Interfaces:**
- Produces: `shopLink(url: string | null): ShopLink | null`, где `type ShopLink = { host: string; favicon: string }`.

- [ ] **Step 1: Write the failing test**

Создать `web/src/lib/shopLink.test.ts`:

```ts
import { describe, expect, it } from 'vitest'
import { shopLink } from './shopLink'

describe('shopLink', () => {
  it('builds host and favicon from an https product url, ignoring path and query', () => {
    expect(shopLink('https://www.ozon.ru/product/naushniki-123/?q=1#x')).toEqual({
      host: 'www.ozon.ru',
      favicon: 'https://www.ozon.ru/favicon.ico',
    })
  })

  it('keeps scheme and drops port from the label but keeps it for the favicon origin', () => {
    expect(shopLink('http://localhost:3000/product/1')).toEqual({
      host: 'localhost',
      favicon: 'http://localhost:3000/favicon.ico',
    })
  })

  it('returns null for non-http schemes', () => {
    expect(shopLink('javascript:alert(1)')).toBeNull()
  })

  it('returns null for a relative url', () => {
    expect(shopLink('/uploads/2026/12/x.png')).toBeNull()
  })

  it('returns null for null or empty input', () => {
    expect(shopLink(null)).toBeNull()
    expect(shopLink('')).toBeNull()
  })
})
```

- [ ] **Step 2: Run test to verify it fails**

Run: `cd web; npx vitest run src/lib/shopLink.test.ts`
Expected: FAIL — не удаётся импортировать `./shopLink` (модуль не найден).

- [ ] **Step 3: Implement `shopLink` in `web/src/lib/shopLink.ts`**

```ts
export type ShopLink = { host: string; favicon: string }

export function shopLink(url: string | null): ShopLink | null {
  if (!url) {
    return null
  }
  try {
    const parsed = new URL(url)
    if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
      return null
    }
    return { host: parsed.hostname, favicon: `${parsed.origin}/favicon.ico` }
  } catch {
    return null
  }
}
```

- [ ] **Step 4: Run test to verify it passes**

Run: `cd web; npx vitest run src/lib/shopLink.test.ts`
Expected: PASS — 5 тестов зелёные.

- [ ] **Step 5: Commit**

```bash
git add web/src/lib/shopLink.ts web/src/lib/shopLink.test.ts
git commit -m "feat(web): shop link helper (host + favicon) for public page"
```

---

## Task 2: UI публичной страницы (ссылка в магазин, шеринг, счётчик, фильтр, мобильное)

**Files:**
- Modify: `web/src/pages/PublicWishlistPage.tsx`
- Modify: `web/src/features/reservations/ReserveControl.tsx`
- Modify: `web/src/locales/ru.json` (секция `publicPage`)
- Modify: `web/src/locales/en.json` (секция `publicPage`)

**Interfaces:**
- Consumes: `shopLink(url)` из Task 1.
- Produces: —

- [ ] **Step 1: Добавить строки i18n**

`web/src/locales/ru.json`, в объект `publicPage` (после `"empty"`) добавить:

```json
    "openInShop": "Открыть в магазине",
    "share": "Поделиться",
    "copied": "Скопировано",
    "freeLeft_one": "остался {{count}} свободный",
    "freeLeft_few": "осталось {{count}} свободных",
    "freeLeft_many": "осталось {{count}} свободных",
    "freeLeft_other": "осталось {{count}} свободных",
    "hideReserved": "Скрыть занятое"
```

Не забыть запятую после `"empty"`. `en.json`, в объект `publicPage` (после `"empty"`):

```json
    "openInShop": "Open in shop",
    "share": "Share",
    "copied": "Copied",
    "freeLeft_one": "{{count}} item left",
    "freeLeft_other": "{{count}} items left",
    "hideReserved": "Hide reserved"
```

- [ ] **Step 2: Подключить `shopLink` и локальный стейт**

В `web/src/pages/PublicWishlistPage.tsx`:
- заменить импорт с `useEffect` на `import { useEffect, useState } from 'react'`;
- добавить `import { shopLink } from '@/lib/shopLink'`;
- после `const { data, isLoading, error } = usePublicWishlist(slug)` добавить:

```tsx
  const [copied, setCopied] = useState(false)
  const [hideReserved, setHideReserved] = useState(false)
```

- перед `return` (после вычисления `countdown`) добавить:

```tsx
  const freeCount = Math.max(0, data.itemCount - data.reservedCount)
  const visibleItems = hideReserved ? data.items.filter((item) => !item.isReserved) : data.items

  const handleShare = async () => {
    const shareUrl = window.location.href
    if (navigator.share) {
      try {
        await navigator.share({ title: data.title, url: shareUrl })
      } catch {
        // гость закрыл нативный диалог — ничего не делаем
      }
      return
    }
    try {
      await navigator.clipboard.writeText(shareUrl)
      setCopied(true)
      window.setTimeout(() => setCopied(false), 1500)
    } catch {
      // нет доступа к буферу обмена — молча выходим
    }
  }
```

- [ ] **Step 3: Шапка — кнопка «Поделиться» и счётчик свободного**

В `<header>` после блока со счётчиками (`t('dashboard.itemsCount')`/`t('dashboard.reservedCount')`) добавить счётчик свободного и кнопку шеринга:

```tsx
        <p className="text-xs text-muted">
          {t('dashboard.itemsCount', { count: data.itemCount })} ·{' '}
          {t('dashboard.reservedCount', { count: data.reservedCount })} ·{' '}
          {t('publicPage.freeLeft', { count: freeCount })}
        </p>
        <button
          type="button"
          onClick={() => void handleShare()}
          className="rounded-app border border-border px-3 py-1.5 text-sm hover:bg-border/50"
        >
          {copied ? t('publicPage.copied') : t('publicPage.share')}
        </button>
```

(Существующий `<p>` со счётчиками заменяется на этот — счётчик свободного добавляется в ту же строку.)

- [ ] **Step 4: Фильтр «Скрыть занятое» и рендер по `visibleItems`**

Перед `<ul className="grid ...">` (внутри ветки, где `data.items.length > 0`) вставить переключатель, а в `<ul>` заменить `data.items.map` на `visibleItems.map`:

```tsx
        <label className="mb-4 flex items-center gap-2 text-sm">
          <input
            type="checkbox"
            checked={hideReserved}
            onChange={(event) => setHideReserved(event.target.checked)}
          />
          <span>{t('publicPage.hideReserved')}</span>
        </label>
```

Пустая сетка после фильтра остаётся пустой — отдельная надпись не нужна (Review Focus, п.5).

- [ ] **Step 5: Карточка — ссылка в магазин с favicon и мобильные правки**

В карточке (`<li>`) заменить блок метаданных (`<div className="flex flex-wrap items-center gap-3 text-xs text-muted">`) на `text-sm` и убрать из него старую текстовую ссылку (`item.url`), затем перед `<ReserveControl ... />` добавить блок покупки:

```tsx
              {(() => {
                const shop = shopLink(item.url)
                return shop ? (
                  <a
                    href={item.url ?? '#'}
                    target="_blank"
                    rel="noreferrer"
                    aria-label={t('publicPage.openInShop')}
                    className="inline-flex items-center justify-center gap-2 rounded-app bg-primary px-4 py-2 text-sm font-medium text-primary-foreground hover:opacity-90"
                  >
                    <img
                      src={shop.favicon}
                      alt=""
                      width={16}
                      height={16}
                      className="h-4 w-4"
                      onError={(event) => {
                        event.currentTarget.style.display = 'none'
                      }}
                    />
                    {shop.host}
                  </a>
                ) : null
              })()}
```

Метаданные-строка становится `text-sm`:

```tsx
              <div className="flex flex-wrap items-center gap-3 text-sm text-muted">
                <span>{t(`priorities.${item.priority}`)}</span>
                {item.price != null && <span>{formatPrice(item.price, item.currency)}</span>}
              </div>
```

Кнопки карточки (ссылка в магазин и `ReserveControl`) — на всю ширину; у ссылки уже `inline-flex justify-center`, добавить `w-full`.

- [ ] **Step 6: `ReserveControl` — «Я подарю» как вторичная кнопка**

В `web/src/features/reservations/ReserveControl.tsx` заменить класс начальной кнопки «Я подарю» (ветка `if (!open)`):

```tsx
        className="mt-auto w-full rounded-app border border-primary px-4 py-2 text-sm font-medium text-primary hover:bg-primary/10"
```

Остальные состояния (`token`, `item.isReserved`, открытая форма) не менять.

- [ ] **Step 7: Линт, сборка и тесты**

Run: `cd web; npm run lint; npm run build; npm run test`
Expected: все три команды зелёные; тесты `shopLink.test.ts` и существующие проходят.

- [ ] **Step 8: Ручная проверка в браузере**

Run: `cd web; npm run dev` (прод-сборка проверяется в Task 3 после `npm run build`).

Проверить на `/w/{slug}` для списка, где есть желания с `url` и без, и хотя бы одно занятое:
- желание с `url` → видна ссылка с favicon и доменом магазина; клик открывает товар в новой вкладке (Review Focus, п.2);
- желание без `url` → блока покупки нет, вёрстка не ломается;
- товар с недоступным favicon (напр. домен без `/favicon.ico`) → иконка скрыта, ссылка с доменом остаётся (Review Focus, п.3);
- «Поделиться» — нативный шер на мобильном, на десктопе/без Web Share копирует ссылку и показывает «Скопировано»; в браузере без `navigator.share`/`clipboard` клик не бросает ошибку (Review Focus, п.4);
- «Скрыть занятое» прячет и возвращает занятые позиции; при всех занятых сетка пустая, без поломок (Review Focus, п.5);
- «Я подарю» работает как раньше: создание, «куплено», «Отмена»;
- мобильный вид: метаданные `text-sm`, кнопки на всю ширину, удобные тач-цели.

- [ ] **Step 9: Commit**

```bash
git add web/src/pages/PublicWishlistPage.tsx web/src/features/reservations/ReserveControl.tsx web/src/locales/ru.json web/src/locales/en.json
git commit -m "feat(web): gifter-friendly public page (shop link, share, filter, mobile)"
```

Запомнить хеш этого коммита — он понадобится в Task 3.

---

## Task 3: Дополнить `docs/DESIGN.md`

**Files:**
- Modify: `docs/DESIGN.md` (§3 п.3; §8 «Гость»)

**Interfaces:**
- Consumes: хеш коммита из Task 2.
- Produces: —

- [ ] **Step 1: Дополнить правило гостя (§3, п.3)**

В `docs/DESIGN.md`, §3 п.3, после существующего предложения добавить датированное уточнение:

```
   Гость видит по каждой позиции ссылку в магазин (с favicon), может скрыть
   занятые позиции фильтром и поделиться списком; в шапке — счётчик свободных
   позиций. *(уточнено 2026-12-07, коммит <hash Task 2>)*
```

- [ ] **Step 2: Дополнить сценарий гостя (§8)**

В §8 «Гость (без входа)» в пункт 1 добавить:

```
   Ссылка на товар вынесена в заметную кнопку с favicon магазина; есть фильтр
   «Скрыть занятое», счётчик свободного и кнопка «Поделиться»
   *(2026-12-07, коммит <hash Task 2>)*.
```

- [ ] **Step 3: Commit**

```bash
git add docs/DESIGN.md
git commit -m "docs(design): gifter page shop link, share, filter, counter"
```

---

## Self-Review

**Spec coverage:** §5.1 карточка/ссылка с favicon → Task 2 Step 5; §5.1 иерархия действий + `ReserveControl` → Step 6; §5.2 шаринг и счётчик → Steps 2–3; §5.3 фильтр → Step 4; §5.4 мобильное → Step 5; §5.5 i18n → Step 1; §5.6 тест на хелпер → Task 1; §6 верификация + `DESIGN.md` → Steps 7–8, Task 3. Пробелов нет.

**Step scan:** каждая реализующая ступень — одна правка с проверяемым результатом; тела даны только там, где сигнатура/тест не определяют код (разметка и разбор URL). Лишних «decide-nothing» строк нет.

**Type consistency:** `shopLink(url: string | null): ShopLink | null` и `type ShopLink = { host; favicon }` совпадают между Task 1 и использованием в Task 2. Имена ключей i18n (`openInShop`, `share`, `copied`, `freeLeft`, `hideReserved`) совпадают между Step 1 и разметкой Steps 3–5.

**Review Focus:** пять пунктов, у каждого либо unit-тест (Task 1), либо явный шаг ручной проверки (Task 2 Step 8).

**Proportion:** план сопоставим со спекой; код в телах — только разметка и один разбор URL.
