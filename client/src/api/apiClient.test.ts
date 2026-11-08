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

  it('204 devuelve undefined', async () => {
    const { impl } = fakeFetch([json(200, { token: 't' }), new Response(null, { status: 204 })]);
    const api = createApiClient(impl);
    await expect(api.post('/api/auth/logout')).resolves.toBeUndefined();
  });
});
