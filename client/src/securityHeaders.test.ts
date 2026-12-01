import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import { securityHeaders } from '../vite.config';

/**
 * Las cabeceras del SPA están en dos lugares: vite.config.ts (vite preview, lo que prueba E2E) y
 * vercel.json (producción). Si alguien cambia una y no la otra, esta prueba falla.
 */
describe('cabeceras de seguridad del SPA', () => {
  it('vercel.json manda exactamente las mismas que vite preview', () => {
    const vercel = JSON.parse(readFileSync(new URL('../../vercel.json', import.meta.url), 'utf8'));
    const rules: { source: string; headers: { key: string; value: string }[] }[] = vercel.services.frontend.headers;
    const all = Object.fromEntries(rules.find((r) => r.source === '/(.*)')!.headers.map((h) => [h.key, h.value]));
    expect(all).toEqual(securityHeaders);
  });

  it('/api va al backend y lo demás al frontend, en ese orden', () => {
    const vercel = JSON.parse(readFileSync(new URL('../../vercel.json', import.meta.url), 'utf8'));
    expect(vercel.rewrites.map((r: { destination: { service: string } }) => r.destination.service)).toEqual(['backend', 'frontend']);
    expect(vercel.rewrites[0].source).toBe('/api/(.*)');
  });
});
