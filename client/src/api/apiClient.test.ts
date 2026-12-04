import { describe, expect, it } from 'vitest';
import { ApiError, UnknownOutcomeError, createApiClient, describeError } from './apiClient';

type Call = { path: string; init?: RequestInit };

function fakeFetch(responses: Array<Response | Error>) {
  const calls: Call[] = [];
  const impl = async (path: string, init?: RequestInit) => {
    calls.push({ path, init });
    const next = responses.shift();
    if (!next) throw new Error('sin respuesta preparada');
    if (next instanceof Error) throw next;
    return next;
  };
  return { impl, calls };
}

const json = (status: number, body: unknown, contentType = 'application/json') =>
  new Response(JSON.stringify(body), { status, headers: { 'Content-Type': contentType } });

describe('apiClient (UT-UI-01)', () => {
  it('pide el token CSRF antes del primer POST y lo manda en el header', async () => {
    const { impl, calls } = fakeFetch([json(200, { token: 'abc' }), json(201, { id: 'r1' })]);
    const api = createApiClient(impl);

    await api.post('/api/reservations', { equipmentItemId: 'x' });

    expect(calls[0].path).toBe('/api/auth/csrf');
    const headers = calls[1].init?.headers as Record<string, string>;
    expect(headers['X-CSRF-TOKEN']).toBe('abc');
    expect(calls[1].init?.credentials).toBe('include');
  });

  it('el body nunca lleva identidad: solo lo que la pantalla manda', async () => {
    const { impl, calls } = fakeFetch([json(200, { token: 't' }), json(201, {})]);
    const api = createApiClient(impl);
    await api.post('/api/reservations', { equipmentItemId: 'item-1' });
    expect(JSON.parse(String(calls[1].init?.body))).toEqual({ equipmentItemId: 'item-1' });
  });

  it('traduce ProblemDetails a ApiError con su type', async () => {
    const { impl } = fakeFetch([
      json(200, { token: 't' }),
      json(409, { type: 'conflict', title: 'El item no está disponible.', status: 409 }, 'application/problem+json'),
    ]);
    const api = createApiClient(impl);

    const err = await api.post('/api/reservations', {}).catch((e) => e);
    expect(err).toBeInstanceOf(ApiError);
    expect((err as ApiError).type).toBe('conflict');
    expect((err as ApiError).status).toBe(409);
    expect(describeError(err)).toContain('El item no está disponible.');
  });

  it('un 429 rate-limited se explica como espera, no como error del servidor (ADR-004)', async () => {
    const { impl } = fakeFetch([
      json(200, { token: 't' }),
      json(429, { type: 'rate-limited', title: 'Demasiados intentos.', status: 429 }, 'application/problem+json'),
    ]);
    const api = createApiClient(impl);

    const err = await api.post('/api/auth/login', {}).catch((e) => e);
    expect(err).toBeInstanceOf(ApiError);
    expect((err as ApiError).status).toBe(429);
    expect(describeError(err)).toMatch(/Espera un minuto/);
    expect(describeError(err)).not.toMatch(/error en el servidor/);
  });

  it('si no llega respuesta lanza UnknownOutcomeError (no se asume éxito ni falla)', async () => {
    const { impl } = fakeFetch([json(200, { token: 't' }), new TypeError('Failed to fetch')]);
    const api = createApiClient(impl);

    const err = await api.post('/api/reservations', {}).catch((e) => e);
    expect(err).toBeInstanceOf(UnknownOutcomeError);
    expect(describeError(err)).toMatch(/Verificando/);
  });

  it('un 500 sin cuerpo JSON se muestra como error del servidor, nunca como éxito', async () => {
    const { impl } = fakeFetch([new Response('boom', { status: 500 })]);
    const api = createApiClient(impl);
    const err = await api.get('/api/equipment').catch((e) => e);
    expect(err).toBeInstanceOf(ApiError);
    expect(describeError(err)).toMatch(/No se aplicó ningún cambio/);
  });

  it('un GET sin respuesta se reintenta una vez y puede salir bien', async () => {
    const { impl, calls } = fakeFetch([new TypeError('Failed to fetch'), json(200, [{ id: 'e1' }])]);
    const api = createApiClient(impl, { retryDelayMs: 0 });
    await expect(api.get('/api/equipment')).resolves.toEqual([{ id: 'e1' }]);
    expect(calls).toHaveLength(2);
  });

  it('un GET que falla dos veces termina en UnknownOutcomeError (no hay tercer intento)', async () => {
    const { impl, calls } = fakeFetch([new TypeError('Failed to fetch'), new TypeError('Failed to fetch')]);
    const api = createApiClient(impl, { retryDelayMs: 0 });
    await expect(api.get('/api/equipment')).rejects.toBeInstanceOf(UnknownOutcomeError);
    expect(calls).toHaveLength(2);
  });

  it('un POST sin respuesta NUNCA se reintenta solo (podría aplicarse dos veces)', async () => {
    const { impl, calls } = fakeFetch([json(200, { token: 't' }), new TypeError('Failed to fetch')]);
    const api = createApiClient(impl, { retryDelayMs: 0 });
    await expect(api.post('/api/reservations', {})).rejects.toBeInstanceOf(UnknownOutcomeError);
    expect(calls.filter((c) => c.path === '/api/reservations')).toHaveLength(1);
  });

  it('si el servidor no contesta a tiempo, se corta la espera y no se asume nada', async () => {
    const hang = (_: string, init?: RequestInit) =>
      new Promise<Response>((_, reject) => init?.signal?.addEventListener('abort', () => reject(new DOMException('abort', 'AbortError'))));
    const api = createApiClient(hang, { timeoutMs: 10, retryDelayMs: 0 });
    await expect(api.get('/api/equipment')).rejects.toBeInstanceOf(UnknownOutcomeError);
  });

  it('un 200 con cuerpo que no es JSON en un GET es un error del servidor, no un crash', async () => {
    const { impl } = fakeFetch([new Response('<html>', { status: 200 })]);
    const api = createApiClient(impl);
    await expect(api.get('/api/equipment')).rejects.toBeInstanceOf(ApiError);
  });

  it('avisa de sesión vencida con un 401 fuera de /api/auth, pero no en /api/auth/me', async () => {
    const problem = { type: 'unauthenticated', title: 'No autenticado', status: 401 };
    const { impl } = fakeFetch([json(401, problem), json(401, problem)]);
    const api = createApiClient(impl);
    let fired = 0;
    api.onUnauthorized(() => fired++);
    await api.get('/api/auth/me').catch(() => undefined);
    expect(fired).toBe(0);
    await api.get('/api/reservations/mine').catch(() => undefined);
    expect(fired).toBe(1);
  });

  it('204 devuelve undefined', async () => {
    const { impl } = fakeFetch([json(200, { token: 't' }), new Response(null, { status: 204 })]);
    const api = createApiClient(impl);
    await expect(api.post('/api/auth/logout')).resolves.toBeUndefined();
  });
});
