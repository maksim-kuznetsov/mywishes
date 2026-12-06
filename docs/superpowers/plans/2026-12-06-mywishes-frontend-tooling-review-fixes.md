# MyWishes — Frontend & Tooling review-remediation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Устранить High/Medium-дефекты frontend и CI/e2e, найденные ревью, и завести минимальные юнит-тесты фронта.

**Architecture:** React 19 SPA (Vite) + TanStack Query + react-hook-form/zod + i18next. Чистые функции форм выносятся в `forms.ts` и покрываются Vitest; UI-фиксы — точечные правки страниц/компонентов.

**Tech Stack:** TypeScript, React 19, Vite, TanStack Query, Vitest + Testing Library (jsdom), Playwright.

**Spec:** `docs/superpowers/specs/2026-12-06-mywishes-review-fixes-design.md`
**Depends on:** backend plan `docs/superpowers/plans/2026-12-06-mywishes-backend-review-fixes.md` — Task 3 (owner-ответы маскируются флагом `HideReservationsFromOwner`).

## Global Constraints

- Пакетный менеджер — npm; рабочая папка — `web/`, e2e — `e2e/`.
- Проверки: `npm run lint`, `npm run build`, `npm run test`.
- Коды ошибок API локализуются ключами `errors.<code>` с фолбэком `errors.generic`.
- `@` — алиас на `web/src` (как в `vite.config.ts`).
- e2e ходит по `http://localhost:5173` → добавлять код, не ломающий dev.

## Review Focus

- `imageUrl` из загрузчика — относительный `/uploads/...` (не отклонять).
- Пробельное значение `url`/`title` не должно уходить на сервер как пустое.
- Ошибка может прийти как до открытия формы брони, так и после — сообщение видно всегда.
- При `hide=true` UI владельца не показывает ни счётчик, ни бейдж брони.
- После logout кэш прежнего пользователя не показывается следующему.

---

### Task 1: Vitest setup

**Files:**
- Modify: `web/package.json`
- Create: `web/vitest.config.ts`, `web/src/test/setup.ts`, `web/src/lib/utils.test.ts`

**Interfaces:** Produces the `npm run test` command.

- [ ] **Step 1: Add deps + script** — devDependencies: `vitest`, `jsdom`, `@testing-library/react`, `@testing-library/jest-dom`; scripts: `"test": "vitest run"`, `"test:watch": "vitest"`.

- [ ] **Step 2: Create `web/vitest.config.ts`** — mirror the `@` alias from `vite.config.ts`, `test: { environment: 'jsdom', globals: true, setupFiles: './src/test/setup.ts' }`.

- [ ] **Step 3: Create `web/src/test/setup.ts`** — `import '@testing-library/jest-dom'`.

- [ ] **Step 4: Write a trivial passing test** — `web/src/lib/utils.test.ts` asserting `cn('a','b') === 'a b'` (uses `web/src/lib/utils.ts`).

- [ ] **Step 5: Run** — `cd web; npm run test` → PASS.

- [ ] **Step 6: Commit** — `git commit -m "test(web): add vitest harness"`

---

### Task 2: Form schema — URL schemes, price, description/currency passthrough

**Files:**
- Modify: `web/src/features/wishlists/forms.ts`
- Test: `web/src/features/wishlists/forms.test.ts`

**Interfaces:**
- Produces: `toItemInput(values: WishItemFormValues, currency: string): WishItemInput` (currency now a parameter, no longer hard-coded `'RUB'`); `wishItemFormSchema` gains `description`.
- Consumes: `WishItemInput` from `./types`.

- [ ] **Step 1: Write failing tests**

```ts
it('preserves currency and description', () => {
  const out = toItemInput({ title:'t', description:'d', url:'', imageUrl:'', price:'10', priority:'High' }, 'USD')
  expect(out.currency).toBe('USD'); expect(out.description).toBe('d')
})
it('rejects javascript: url via schema', () => {
  expect(wishItemFormSchema.safeParse({ title:'t', url:'javascript:alert(1)', priority:'High' }).success).toBe(false)
})
it('accepts relative /uploads imageUrl', () => {
  expect(wishItemFormSchema.safeParse({ title:'t', imageUrl:'/uploads/x.png', priority:'High' }).success).toBe(true)
})
```

- [ ] **Step 2: Run, verify fail** — `cd web; npm run test -- forms`.

- [ ] **Step 3: Implement** — `wishItemFormSchema`: `url` = `z.string().max(2000).refine(isHttpUrl).optional()`, `imageUrl` = `.max(1000).refine(isHttpOrRelative).optional()`; add `description: z.string().max(4000).optional()`. `toItemInput(values, currency)` returns `description: values.description?.trim() || null` and `currency`. Add helpers `isHttpUrl`, `isHttpOrRelative`.

- [ ] **Step 4: Run, verify pass.**

- [ ] **Step 5: Commit** — `git commit -m "fix(web): validate URL schemes and stop wiping description/currency"`

---

### Task 3: WishItemForm — description field + validation messages

**Files:**
- Modify: `web/src/features/wishlists/WishItemForm.tsx`
- Modify: `web/src/features/wishlists/forms.ts` (`itemToFormValues` adds `description`)

**Interfaces:** Consumes `WishItemFormValues` now including `description`.

- [ ] **Step 1: Implement** — add a `description` textarea bound to `register('description')`; `itemToFormValues(item)` returns `description: item?.description ?? ''`. Show messages for `errors.url`/`errors.imageUrl`/`errors.price` (not only `title`).

- [ ] **Step 2: Verify** — `cd web; npm run build` (tsc) PASS.

- [ ] **Step 3: Commit** — `git commit -m "feat(web): edit item description; surface field errors"`

---

### Task 4: WishlistEditorPage — currency passthrough, error handling, hide reservations

**Files:**
- Modify: `web/src/pages/WishlistEditorPage.tsx`
- Modify: `e2e/tests/sharing.spec.ts` (assert default-hidden), `e2e/tests/owner.spec.ts` (if it asserts reserved badge)

**Interfaces:** Consumes `toItemInput(values, currency)` (Task 2).

- [ ] **Step 1: Implement**
  - `handleUpdateItem`: pass the item's `currency` → `toItemInput(values, item.currency)`; `handleAddItem` → `toItemInput(values, 'RUB')`.
  - Wrap `handleDeleteItem`, `regenerateSlug.mutate`, `reorderItems.mutate` in try/catch with `setItemError`.
  - Hide `reservedCount` (line ~177) and the `isReserved` badge (line ~237-245) when `hideReservations` is true.

- [ ] **Step 2: Update e2e** — `sharing.spec.ts`: with the default toggle ON, owner must NOT see `Занято`/`Занято: 1`; then toggle "скрывать" OFF in the settings card and assert the count/badge appears. Remove the previous assumption that the owner sees bookings by default.

- [ ] **Step 3: Verify** — `cd web; npm run lint; npm run build` PASS; `cd e2e; npm run test:e2e` PASS (needs Docker Postgres + migrations).

- [ ] **Step 4: Commit** — `git commit -m "fix(web): preserve currency, handle errors, hide reservations by flag"`

---

### Task 5: DashboardPage — error state and hide count

**Files:** Modify `web/src/pages/DashboardPage.tsx`; e2e `sharing.spec.ts`/`owner.spec.ts` if needed.

- [ ] **Step 1: Implement** — destructure `error`; render `t('errors.generic')` branch before the empty state; wrap `handleDelete` `mutateAsync` in try/catch with an error message; hide `reservedCount` (line ~93) when `list.hideReservationsFromOwner`.

- [ ] **Step 2: Verify** — `npm run lint; npm run build` PASS.

- [ ] **Step 3: Commit** — `git commit -m "fix(web): dashboard error state and hidden reserved count"`

---

### Task 6: ReserveControl + reservation query invalidation

**Files:**
- Modify: `web/src/features/reservations/ReserveControl.tsx`
- Modify: `web/src/features/reservations/queries.ts`

- [ ] **Step 1: Implement**
  - `reserve()` catch: stop calling `setOpen(false)`; keep the form open so `<p>{error}</p>` renders; also render `error` in the collapsed branch.
  - Wrap `updateReservation.mutateAsync`/`deleteReservation.mutateAsync` in try/catch (free the user, show message).
  - `useCreateReservation`: add `onError` (import `ApiError`) that invalidates `['public','wishlist']` when code is `already_reserved`.

- [ ] **Step 2: Verify** — `npm run lint; npm run build` PASS.

- [ ] **Step 3: Commit** — `git commit -m "fix(web): show reservation errors and refresh on conflict"`

---

### Task 7: Auth cache clearing + logout error

**Files:**
- Modify: `web/src/features/auth/AuthProvider.tsx`
- Modify: `web/src/app/Layout.tsx`

- [ ] **Step 1: Implement** — on login/register/logout success call `queryClient.clear()` then set/clear `['me']`; in `Layout`, `logout()` wrapped in try/catch (show/ignore error without unhandled rejection).

- [ ] **Step 2: Verify** — `npm run lint; npm run build` PASS.

- [ ] **Step 3: Commit** — `git commit -m "fix(web): clear query cache on identity change"`

---

### Task 8: ThemeProvider storage guard

**Files:** Modify `web/src/features/theme/ThemeProvider.tsx`

- [ ] **Step 1: Implement** — wrap `localStorage.getItem`/`setItem` in try/catch (as in `index.html`).

- [ ] **Step 2: Verify** — `npm run lint; npm run build` PASS.

- [ ] **Step 3: Commit** — `git commit -m "fix(web): guard theme localStorage access"`

---

### Task 9: ManageReservationPage error handling + disable purchased

**Files:** Modify `web/src/pages/ManageReservationPage.tsx`

- [ ] **Step 1: Implement** — wrap `mutateAsync`/`cancel` in try/catch with an error state; disable the "mark purchased" button when `data.status === 'Purchased'`.

- [ ] **Step 2: Verify** — `npm run lint; npm run build` PASS.

- [ ] **Step 3: Commit** — `git commit -m "fix(web): manage-reservation errors and purchased state"`

---

### Task 10: Locale keys + password hint

**Files:** Modify `web/src/locales/en.json`, `web/src/locales/ru.json`.

- [ ] **Step 1: Implement** — add to the top-level `errors` block: `file_required`, `file_too_large`, `invalid_image`, `invalid_request`. Update `auth.passwordHint` to the real policy (≥8, верхний/нижний регистр, цифра, спецсимвол).

- [ ] **Step 2: Verify** — `npm run build` PASS; keys exist in both files.

- [ ] **Step 3: Commit** — `git commit -m "fix(web): localize upload errors and password policy hint"`

---

### Task 11: e2e config hardening

**Files:** Modify `e2e/playwright.config.ts`, `e2e/package.json`.

- [ ] **Step 1: Implement** — `reuseExistingServer: !process.env.CI` for both servers; add `@types/node` to `e2e` devDependencies.

- [ ] **Step 2: Verify** — `cd e2e; npx tsc --noEmit` resolves `node:path`; `npm run test:e2e` PASS.

- [ ] **Step 3: Commit** — `git commit -m "test(e2e): only reuse servers locally; add @types/node"`

---

### Task 12: CI hardening

**Files:** Modify `.github/workflows/ci.yml`.

- [ ] **Step 1: Implement** — `permissions: contents: read`; workflow `concurrency` with `cancel-in-progress: true`; `timeout-minutes` on the `e2e` job; cache NuGet (`actions/cache` on `~/.nuget/packages` keyed by `**/*.csproj` + `MyWishes.slnx`); run `npm run test` in the frontend job.

- [ ] **Step 2: Verify** — YAML lints; pipeline steps reference existing scripts.

- [ ] **Step 3: Commit** — `git commit -m "ci: least-privilege token, concurrency, timeouts, nuget cache"`

---

## Self-Review

- Spec coverage: F1/F2→T2/T3/T4, F3/F4→T6, F5→T7, F6→T8, F7→T4/T5/T9, F8→T4/T5, F9→T5, F10→T10, T1→T12, T2→T11, Vitest→T1/T2.
- Types: `toItemInput(values, currency)` signature change is applied at both call sites (Task 4) — consistent with Task 2.
- Review Focus: relative `/uploads` → T2; blank `url`/`title` → T2 (`trim` before send); error-visibility → T6; hide-in-UI → T4/T5; cache-on-logout → T7.
