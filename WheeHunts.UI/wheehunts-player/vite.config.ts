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
  resolve: {
    // The shared blocks (../wheehunts-blocks) are plain source with no node_modules of their own. They are built as
    // part of this app, and `dedupe` makes them use this app's one copy of React.
    alias: [
      { find: /^wheehunts-blocks$/, replacement: path.resolve(dirname, '../wheehunts-blocks/src/index.ts') },
      { find: /^wheehunts-blocks\/fixtures$/, replacement: path.resolve(dirname, '../wheehunts-blocks/src/fixtures.ts') },
    ],
    dedupe: ['react', 'react-dom'],
  },
  server: {
    // The dev server may also serve the shared blocks, which sit outside this app's folder.
    fs: { allow: [path.resolve(dirname, '..')] },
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
      // @tailwindcss/vite does not write a sourcemap for the CSS it generates. That only affects the CSS's own map
      // (the generated classes have no source file anyway), so drop this one known warning and keep all others.
      onLog(level, log, defaultHandler) {
        if (log.code === 'SOURCEMAP_BROKEN' && log.plugin === '@tailwindcss/vite:generate:build') return
        defaultHandler(level, log)
      },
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
