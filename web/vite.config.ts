import tailwindcss from '@tailwindcss/vite'
import react from '@vitejs/plugin-react'
import { fileURLToPath } from 'node:url'
import { defineConfig } from 'vite'

// Dev server: /api, /hubs and /health go to the gateway started by docker compose (deploy/), the same
// origin the built app uses, so the browser never needs CORS (SPEC §11). Override with SKARBNIK_GATEWAY.
const gateway = process.env.SKARBNIK_GATEWAY ?? 'http://127.0.0.1:8080'

export default defineConfig({
  plugins: [react(), tailwindcss()],
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  build: {
    // SPEC §12 budgets gzip size of the first route (~96 KB today). The lazily loaded AG Grid chunk is
    // ~775 KB minified / ~219 KB gzip and only loads on the invoices screen.
    chunkSizeWarningLimit: 800,
  },
  server: {
    proxy: {
      '/api': gateway,
      '/hubs': { target: gateway, ws: true },
      '/health': gateway,
    },
  },
})
