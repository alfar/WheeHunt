/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { defineConfig } from 'vite'
import path from 'node:path';
import { storybookTest } from '@storybook/addon-vitest/vitest-plugin';
import { playwright } from '@vitest/browser-playwright';

// https://vite.dev/config/
import { fileURLToPath } from 'node:url';
const dirname = typeof __dirname !== 'undefined' ? __dirname : path.dirname(fileURLToPath(import.meta.url));

export default defineConfig({
  plugins: [react(), tailwindcss()],
  // The player is served from /play on the same site as the editor, so its assets must be too. Without this the
  // built index.html points at /assets, which is the editor's folder. The /api calls stay absolute on purpose.
  base: '/play/',
  server: {
    // 5174 so it does not clash with the editor (5173). `host: true` listens on the network, so a phone on the
    // same wifi can open it. The phone only talks to this server; the proxy forwards /api to the .NET host.
    port: 5174,
    host: true,
    proxy: { '/api': 'http://localhost:5142' },
  },
  build: {
    outDir: path.resolve(dirname, '../../publish_site/wwwroot/play'),
    emptyOutDir: true,
    sourcemap: true,
    // Split large vendor libraries into separate chunks to avoid a single huge bundle
    chunkSizeWarningLimit: 600,
    rollupOptions: {
      output: {
        manualChunks(id: string) {
          if (id.includes('node_modules')) {
            if (id.includes('react') || id.includes('react-dom')) return 'react-vendor';
            return 'vendor';
          }
        }
      }
    }
  },  
  test: {
    projects: [
      {
        extends: true,
        plugins: [
          // The plugin will run tests for the stories defined in your Storybook config
          // See options at: https://storybook.js.org/docs/next/writing-tests/integrations/vitest-addon#storybooktest
          storybookTest({ configDir: path.join(import.meta.dirname, '.storybook') }),
        ],
        test: {
          name: 'storybook',
          browser: {
            enabled: true,
            headless: true,
            provider: playwright({}),
            instances: [{ browser: 'chromium' }],
          },
        },
      },
    ],
  },
})
