import { defineConfig } from '@playwright/test';

// Requiere la app corriendo (API + SPA). Ver README "Pruebas end-to-end".
export default defineConfig({
  testDir: './tests',
  timeout: 30_000,
  retries: 0,
  workers: 1,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: process.env.CELD_BASE_URL ?? 'http://localhost:5173',
    trace: 'on',
    video: 'on',
    screenshot: 'on',
  },
});
