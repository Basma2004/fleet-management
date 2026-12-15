import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { defineConfig } from 'vite'

/* Dev proxy to the backend microservices (only the Fuel service sends CORS headers).
   /svc/<service>/api/... → http://localhost:<port>/api/...   See dev/BACKEND.md. */
// ml = the AI model sidecar; the dashboard only reads its /health (System status), never /predict
const services: Record<string, number> = { vehicle: 5101, driver: 5102, gps: 5103, trip: 5104, fuel: 5105, ml: 8001 }
const proxy = Object.fromEntries(Object.entries(services).map(([name, port]) => [
  `/svc/${name}`,
  { target: `http://localhost:${port}`, changeOrigin: true, rewrite: (p: string) => p.replace(new RegExp(`^/svc/${name}`), '') },
]))

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: { proxy },
})
