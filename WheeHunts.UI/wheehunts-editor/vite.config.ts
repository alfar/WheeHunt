/// <reference types="vitest/config" />
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';
import { defineConfig } from 'vite';

// https://vite.dev/config/
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { storybookTest } from '@storybook/addon-vitest/vitest-plugin';
import { playwright } from '@vitest/browser-playwright';
const dirname = typeof __dirname !== 'undefined' ? __dirname : path.dirname(fileURLToPath(import.meta.url));

// More info at: https://storybook.js.org/docs/next/writing-tests/integrations/vitest-addon
export default defineConfig({
  plugins: [react(), tailwindcss()],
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
    proxy: {
      '/api': 'http://localhost:5142'
    }
  },
  build: {
    outDir: path.resolve(dirname, '../../publish_site/wwwroot'),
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
    projects: [{
      extends: true,
      plugins: [
      // The plugin will run tests for the stories defined in your Storybook config
      // See options at: https://storybook.js.org/docs/next/writing-tests/integrations/vitest-addon#storybooktest
      storybookTest({
        configDir: path.join(dirname, '.storybook')
      })],
      test: {
        name: 'storybook',
        browser: {
          enabled: true,
          headless: true,
          provider: playwright({}),
          instances: [{
            browser: 'chromium'
          }]
        }
      }
    }]
  }
});