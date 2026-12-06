import { defineConfig, mergeConfig } from 'vitest/config'
import viteConfig from './vite.config'

// Переиспользуем базовый Vite-конфиг (алиасы, плагины), добавляя только секцию test.
export default mergeConfig(
  viteConfig,
  defineConfig({
    test: {
      environment: 'jsdom',
      globals: true,
      setupFiles: './src/test/setup.ts',
      include: ['src/**/*.test.{ts,tsx}'],
    },
  }),
)
