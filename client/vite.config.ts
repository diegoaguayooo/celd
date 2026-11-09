import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';

// En desarrollo, /api va al API de ASP.NET Core: así la cookie es del mismo origen,
// igual que en producción con los rewrites de Vercel (ADR-002).
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: {
      '/api': { target: process.env.CELD_API_URL ?? 'http://localhost:5080', changeOrigin: false },
    },
  },
  test: {
    environment: 'node',
  },
});
