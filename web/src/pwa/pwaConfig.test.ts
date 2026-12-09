import { existsSync, readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { read, repoRoot } from '@/test/repo'

function pngSize(relativePath: string): { width: number; height: number } {
  const buffer = readFileSync(resolve(repoRoot, relativePath))

  return { width: buffer.readUInt32BE(16), height: buffer.readUInt32BE(20) }
}

describe('Конфигурация PWA', () => {
  it('описывает web-манифест с обязательными полями', () => {
    const config = read('web/vite.config.ts')

    expect(config).toContain("name: 'MyWishes — вишлисты без спойлеров'")
    expect(config).toContain("short_name: 'MyWishes'")
    expect(config).toContain("lang: 'ru'")
    expect(config).toContain("start_url: '/'")
    expect(config).toContain("scope: '/'")
    expect(config).toContain("display: 'standalone'")
    expect(config).toContain("theme_color: '#7c3aed'")
    expect(config).toContain("background_color: '#f7f7fb'")
  })

  it('включает иконки в сборку', () => {
    const icons = [
      ['web/public/pwa/pwa-64x64.png', 64],
      ['web/public/pwa/pwa-192x192.png', 192],
      ['web/public/pwa/pwa-512x512.png', 512],
      ['web/public/pwa/maskable-icon-512x512.png', 512],
      ['web/public/pwa/apple-touch-icon-180x180.png', 180],
    ] as const

    for (const [path, size] of icons) {
      expect(existsSync(resolve(repoRoot, path)), path).toBe(true)
      expect(pngSize(path), path).toEqual({ width: size, height: size })
    }
  })

  it('подключает PWA-мета-теги в HTML-оболочке', () => {
    const html = read('web/index.html')

    expect(html).toContain('rel="manifest" href="/manifest.webmanifest"')
    expect(html).toContain('name="theme-color" content="#7c3aed"')
    expect(html).toContain('name="apple-mobile-web-app-capable" content="yes"')
    expect(html).toContain('name="apple-mobile-web-app-title" content="MyWishes"')
    expect(html).toContain('rel="apple-touch-icon"')
    expect(html).toContain('/pwa/apple-touch-icon-180x180.png')
    expect(html).toContain('viewport-fit=cover')
  })

  it('учитывает безопасные зоны и высоту мобильного окна', () => {
    const css = read('web/src/index.css')

    expect(css).toContain('--safe-area-top: env(safe-area-inset-top, 0px)')
    expect(css).toContain('--safe-area-right: env(safe-area-inset-right, 0px)')
    expect(css).toContain('--safe-area-bottom: env(safe-area-inset-bottom, 0px)')
    expect(css).toContain('--safe-area-left: env(safe-area-inset-left, 0px)')
    expect(css).toContain('100dvh')
  })

  it('отдаёт service worker и манифест без кеширования', () => {
    const nginx = read('deploy/nginx.conf')

    expect(nginx).toContain('location = /sw.js')
    expect(nginx).toContain('location = /manifest.webmanifest')
    expect(nginx).toContain('application/manifest+json')
    expect(nginx.match(/Cache-Control "no-cache"/g)?.length ?? 0).toBeGreaterThanOrEqual(2)
  })
})
