# Последние списки на главной — план реализации

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** На `/` залогиненный пользователь видит секцию «Последние списки» над лендингом; кнопка «Создать список» ведёт его на `/app`.

**Architecture:** Всё во фронтенде. `LandingPage` читает `useAuth()` и существующий `useWishlists()`, рендерит первые 5 списков. Новых API и зависимостей нет.

**Tech Stack:** React 19, react-router-dom 7, @tanstack/react-query 5, react-i18next, Vitest + Testing Library.

**Spec:** `docs/superpowers/specs/2026-12-07-home-recent-wishlists-design.md`

## Global Constraints

- Лимит секции — ровно 5 списков, порядок — как отдаёт API (от новых к старым).
- Новых зависимостей и серверных изменений нет.
- Гость (нет `user`) не видит секцию и кнопку «Создать список» → `/register`.
- Залогиненный: кнопка «Создать список» → `/app`.
- Строка списка: название (ссылка на `/app/lists/:id`), «повод · дата», «Позиций: N».
- Новые ключи i18n: `landing.recentTitle`, `landing.allLists`, `landing.noLists` — в обоих файлах, `ru.json` и `en.json`.

## Review Focus

- Залогинен, но запрос списков ещё грузится или упал — страница не должна падать и не должна показывать пустую секцию как ошибку.
- Больше 5 списков — показываем ровно 5, самый старый не попадает.
- Ноль списков — вместо пустого места текст и ссылка на `/app`.
- Гость при загрузке auth (`isLoading`, `user === null`) — не мигает секцией и не ломается.
- Список без `birthdayDate` — строка не должна показывать «повод · » с висячим разделителем.

---

### Task 1: Секция «Последние списки» и адрес кнопки на главной

**Files:**
- Modify: `web/src/pages/LandingPage.tsx`
- Modify: `web/src/locales/ru.json`
- Modify: `web/src/locales/en.json`
- Test: `web/src/pages/LandingPage.test.tsx` (создать)

**Interfaces:**
- Consumes: `useAuth()` → `{ user: AuthUser | null, isLoading: boolean }` из `@/features/auth/AuthProvider`; `useWishlists()` → `{ data?: WishlistSummary[], isLoading, error }` из `@/features/wishlists/queries`; `WishlistSummary` из `@/features/wishlists/types` (поля `id`, `title`, `occasionType`, `birthdayDate`, `itemCount`).
- Produces: компонент `LandingPage` без изменения пропсов.

- [ ] **Step 1: Write the failing test**

```tsx
import { render, screen, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import i18n from '@/i18n'
import type { WishlistSummary } from '@/features/wishlists/types'

const mock = vi.hoisted(() => ({
  user: null as { id: string; displayName: string; email: string } | null,
  data: undefined as WishlistSummary[] | undefined,
  error: null as unknown,
}))

vi.mock('@/features/auth/AuthProvider', () => ({
  useAuth: () => ({ user: mock.user, isLoading: false }),
}))
vi.mock('@/features/wishlists/queries', () => ({
  useWishlists: () => ({ data: mock.data, isLoading: false, error: mock.error }),
}))

import { LandingPage } from './LandingPage'

function summary(overrides: Partial<WishlistSummary> = {}): WishlistSummary {
  return {
    id: 'l1',
    title: 'Birthday',
    description: null,
    occasionType: 'Birthday',
    birthdayDate: null,
    slug: 'birthday',
    visibility: 'Unlisted',
    themePreset: 'minimalism',
    hideReservationsFromOwner: false,
    itemCount: 2,
    reservedCount: 0,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
    ...overrides,
  }
}

function renderPage() {
  return render(
    <MemoryRouter initialEntries={['/']}>
      <LandingPage />
    </MemoryRouter>,
  )
}

describe('LandingPage', () => {
  beforeEach(async () => {
    mock.user = { id: 'u1', displayName: 'Ann', email: 'ann@example.com' }
    mock.data = []
    mock.error = null
    await i18n.changeLanguage('en')
  })

  it('shows at most five recent lists for a signed-in user', () => {
    mock.data = Array.from({ length: 6 }, (_, i) =>
      summary({ id: `l${i}`, title: `List ${i}` }),
    )
    renderPage()

    const section = screen.getByRole('region', { name: 'Recent lists' })
    expect(within(section).getByRole('link', { name: 'List 0' })).toHaveAttribute('href', '/app/lists/l0')
    expect(within(section).getByRole('link', { name: 'List 4' })).toBeInTheDocument()
    expect(within(section).queryByRole('link', { name: 'List 5' })).not.toBeInTheDocument()
    expect(within(section).getByRole('link', { name: /all lists/i })).toHaveAttribute('href', '/app')
  })

  it('shows an empty note and a link to the dashboard when there are no lists', () => {
    renderPage()
    const section = screen.getByRole('region', { name: 'Recent lists' })
    expect(within(section).getByText(/no lists yet/i)).toBeInTheDocument()
  })

  it('hides the section for guests and points the CTA at sign-up', () => {
    mock.user = null
    renderPage()
    expect(screen.queryByRole('region', { name: 'Recent lists' })).not.toBeInTheDocument()
    expect(screen.getByRole('link', { name: /create a list/i })).toHaveAttribute('href', '/register')
  })

  it('points the CTA at the dashboard for a signed-in user', () => {
    renderPage()
    expect(screen.getByRole('link', { name: /create a list/i })).toHaveAttribute('href', '/app')
  })

  it('renders the landing without crashing when the lists query fails', () => {
    mock.data = undefined
    mock.error = new Error('boom')
    renderPage()
    expect(screen.getByRole('heading', { name: /your wishlist/i })).toBeInTheDocument()
  })
})
```

- [ ] **Step 2: Run test to verify it fails**

Run: `npx vitest run src/pages/LandingPage.test.tsx` (в каталоге `web`)
Expected: FAIL — секции «Recent lists» нет, CTA ведёт на `/register` для залогиненного.

- [ ] **Step 3: Add the i18n keys**

В `web/src/locales/ru.json`, в объект `landing`:

```json
"recentTitle": "Последние списки",
"allLists": "Все списки →",
"noLists": "Пока нет ни одного списка."
```

В `web/src/locales/en.json`, в объект `landing`:

```json
"recentTitle": "Recent lists",
"allLists": "All lists →",
"noLists": "No lists yet."
```

- [ ] **Step 4: Implement the section in `web/src/pages/LandingPage.tsx`**

Добавь `useAuth()` и `useWishlists()`, константу `RECENT_LIMIT = 5` и, при наличии `user`, секцию `<section aria-label={t('landing.recentTitle')}>` над hero-секцией. Внутри — заголовок `recentTitle`, ссылка `allLists` на `/app`; при `error` или пустом/отсутствующем `data` — текст `noLists`; иначе `data.slice(0, RECENT_LIMIT)` как `<Link to={`/app/lists/${list.id}`}>{list.title}</Link>` плюс строка `t(`occasions.${list.occasionType}`)` и, если `list.birthdayDate`, ` · ${list.birthdayDate}`, и `t('dashboard.itemsCount', { count: list.itemCount })`.

Кнопку CTA сделай `<Link to={user ? '/app' : '/register'} ...>`.

Добавь над `slice` комментарий:

```
// shortcut: режем до 5 на клиенте, серверный limit — когда списков станет много
```

- [ ] **Step 5: Run test to verify it passes**

Run: `npx vitest run src/pages/LandingPage.test.tsx` (в каталоге `web`)
Expected: PASS (5 тестов).

- [ ] **Step 6: Typecheck, lint and full web tests**

Run (в каталоге `web`): `npx tsc -b` → без ошибок; `npm run lint` → без ошибок; `npm test` → всё зелёное.

- [ ] **Step 7: Commit**

```bash
git add web/src/pages/LandingPage.tsx web/src/pages/LandingPage.test.tsx web/src/locales/ru.json web/src/locales/en.json docs/superpowers/specs/2026-12-07-home-recent-wishlists-design.md docs/superpowers/plans/2026-12-07-home-recent-wishlists.md
git commit -m "feat(web): show recent wishlists on the home page for signed-in users"
```
