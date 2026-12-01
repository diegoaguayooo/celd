import { defineConfig } from 'vitest/config';
import react from '@vitejs/plugin-react';

/**
 * Cabeceras de seguridad del SPA ya construido (docs/week5/02-hardening.md). Son las mismas que debe
 * mandar el hosting en producción; `vite preview` (lo que corre E2E en CI) las aplica, así una CSP
 * que rompa la app hace fallar E2E antes del despliegue.
 * - Solo scripts propios: no hay scripts inline ni de terceros.
 * - Estilos propios + Google Fonts (CSS) y sus archivos de fuente.
 * - connect-src 'self': el API se llama por /api en el mismo origen (rewrites, ADR-002).
 */
export const securityHeaders = {
  'Content-Security-Policy': [
    "default-src 'self'",
    "script-src 'self'",
    "style-src 'self' https://fonts.googleapis.com",
    'font-src https://fonts.gstatic.com',
    "img-src 'self' data:",
    "connect-src 'self'",
    "base-uri 'self'",
    "form-action 'self'",
    "frame-ancestors 'none'",
    "object-src 'none'",
  ].join('; '),
  'X-Content-Type-Options': 'nosniff',
  'X-Frame-Options': 'DENY',
  'Referrer-Policy': 'no-referrer',
  'Permissions-Policy': 'camera=(), microphone=(), geolocation=()',
};

const apiProxy = {
  '/api': { target: process.env.CELD_API_URL ?? 'http://localhost:5080', changeOrigin: false },
};

// En desarrollo, /api va al API de ASP.NET Core: así la cookie es del mismo origen,
// igual que en producción con los rewrites (ADR-002).
export default defineConfig({
  plugins: [react()],
  server: {
    port: 5173,
    proxy: apiProxy,
  },
  preview: {
    proxy: apiProxy,
    headers: securityHeaders,
  },
  build: {
    // Build de producción: sin source maps públicos (no exponen el código fuente comentado).
    sourcemap: false,
  },
  test: {
    environment: 'node',
  },
});
