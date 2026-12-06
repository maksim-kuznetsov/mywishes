# MyWishes — E2E (Playwright)

End-to-end browser tests that drive the real SPA (Vite + React) against the real
API (ASP.NET Core + PostgreSQL) through `http://localhost:5173` only.

## What is covered

- **Owner flow** — register, create a wishlist (title/occasion/date/theme), add
  items, assert "Свободно", reorder, edit, delete.
- **Sharing / public page** — read the public `/w/{slug}` link, open it in a
  fresh anonymous context, assert title, owner name and items render and that free
  items have no "Занято" badge.
- **Guest reservation** — reserve an item, assert "Вы взяли", confirm the token
  persists in `localStorage` (`mywishes.reservations`) across reload, then manage
  the reservation at `/r/{token}`: mark **Purchased**, cancel, and confirm the
  item becomes free again.
- **Surprise protection** — the owner's editor shows the item as "Занято" and the
  reserved counter increments, but the reserver's name never appears on the page.
- **Auth guard** — `/app` while logged out redirects to `/login`.
- **Chrome** — the language and theme switchers don't crash the page.

## Prerequisites

- Docker running with PostgreSQL: `docker compose up -d postgres` (from the repo root).
- .NET 10 SDK and Node.js.
- Database migrated: `dotnet ef database update --project src/MyWishes.Api --startup-project src/MyWishes.Api`.

The config starts **both** servers itself (via `webServer`), so you do not need to
run them manually. Existing servers on ports `5000` / `5173` are reused.

## Install

```powershell
cd e2e
npm ci                 # or: npm install
npx playwright install chromium
```

## Run

```powershell
cd e2e
npm run test:e2e       # headless, Chromium
```

Useful variants:

```powershell
npm run test:e2e:headed          # watch the browser
npx playwright test --ui         # interactive UI mode
npm run test:e2e:report          # open the last HTML report (CI only)
npx playwright test tests/owner.spec.ts   # run one file
```

Artifacts (`test-results/`, `playwright-report/`) are git-ignored.

## Notes

- Each test run registers users with a unique email (`e2e_<timestamp>_<rand>@example.com`)
  because the database is persistent between runs.
- The Playwright context uses `locale: 'ru-RU'`, so localized (Russian) labels are
  deterministic. Selectors prefer roles/labels over CSS where possible.
