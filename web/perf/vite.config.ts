// Production build of the grid benchmark only (not part of the app build): the numbers in docs/perf.md come from
// minified React and AG Grid, as users get them.
//
//   npx vite build --config perf/vite.config.ts && npx vite preview --config perf/vite.config.ts --port 5199
import { fileURLToPath } from 'node:url'
import { defineConfig, mergeConfig } from 'vite'
import app from '../vite.config.ts'

export default mergeConfig(
  app,
  defineConfig({
    build: {
      outDir: fileURLToPath(new URL('./dist', import.meta.url)),
      emptyOutDir: true,
      rolldownOptions: { input: fileURLToPath(new URL('./grid-bench.html', import.meta.url)) },
    },
  }),
)
