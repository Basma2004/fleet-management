import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'
import { defineConfig } from 'vite'

/* Dev proxy to the backend microservices (only the Fuel service sends CORS headers).
   /svc/<service>/api/... → http://localhost:<port>/api/...   See dev/BACKEND.md. */
// ml = internal-only AI model sidecar; auth = Identity & Security service
const services: Record<string, number> = { auth: 5106, vehicle: 5101, driver: 5102, gps: 5103, trip: 5104, fuel: 5105 }
const proxy = Object.fromEntries(Object.entries(services).map(([name, port]) => [
  `/svc/${name}`,
  { target: `http://localhost:${port}`, changeOrigin: true, rewrite: (p: string) => p.replace(new RegExp(`^/svc/${name}`), '') },
]))

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: { proxy },
})
