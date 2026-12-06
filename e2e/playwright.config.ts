import path from 'node:path'
import { defineConfig, devices } from '@playwright/test'

// Config lives in <repo>/e2e, so the repo root and the SPA live one level up.
const repoRoot = path.resolve(__dirname, '..')
const webDir = path.join(repoRoot, 'web')

/**
 * Self-contained E2E config: Playwright boots both the ASP.NET Core API and the
 * Vite dev server, then drives the SPA through http://localhost:5173 only.
 */
export default defineConfig({
  testDir: './tests',
  // A single shared PostgreSQL instance backs these tests — keep it serial and deterministic.
  fullyParallel: false,
  workers: 1,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  timeout: 60_000,
  expect: { timeout: 10_000 },
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : [['list']],
  use: {
    baseURL: 'http://localhost:5173',
    locale: 'ru-RU',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'], locale: 'ru-RU' },
    },
  ],
  webServer: [
    {
      command: 'dotnet run --project src/MyWishes.Api --urls http://localhost:5000',
      cwd: repoRoot,
      url: 'http://localhost:5000/health',
      reuseExistingServer: !process.env.CI,
      timeout: 180_000,
    },
    {
      command: 'npm run dev',
      cwd: webDir,
      url: 'http://localhost:5173',
      reuseExistingServer: !process.env.CI,
      timeout: 120_000,
    },
  ],
})
