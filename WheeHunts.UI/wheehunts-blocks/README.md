# wheehunts-blocks

The components that draw a scene's blocks (text, puzzles, boxes, status blocks), shared by the player app and the
editor's preview. Source only: there is no build and no `node_modules` here. Each app compiles these files as part of
its own build, so it needs three things (the player's `vite.config.ts`, `tsconfig.app.json` and `src/index.css` are the model):

- **Vite:** aliases `wheehunts-blocks` (`src/index.ts`) and `wheehunts-blocks/fixtures` (`src/fixtures.ts`), `resolve.dedupe: ['react', 'react-dom']` (one React for
  the app and these files), and `server.fs.allow` including the `WheeHunts.UI` folder.
- **TypeScript:** `paths` for `wheehunts-blocks`, for `react` and `react/*` (to the app's `@types/react`, since these files
  have no `node_modules` of their own), and `include` of this `src` folder.
- **Tailwind:** `@source "../../wheehunts-blocks/src";` in the app's CSS, so the classes used here are generated.

## Rules

- A block is a **pure view**: `block` (what the server chose to show) plus `onAttempt`. No fetching, no app state.
- The blocks' own words live in `src/i18n` (Danish and English). The app wraps the blocks in `BlocksI18nProvider`.
- Block types are drawn by id in `BlockRenderer`. An unknown type shows a polite notice and the rest of the scene still works.
- `src/fixtures.ts` is static example data (blocks shaped as the server sends them) for stories in either app. It has its
  own entry point, `wheehunts-blocks/fixtures`, so it stays out of production bundles. Stories themselves stay in the apps
  (the block stories are in `wheehunts-player/src/blocks`); the player keeps only `sampleView`, which needs its `PlayerView`.
