import type { Problem } from './types';

/** Error con un ProblemDetails del servidor (la operación fue RECHAZADA, no hubo cambio). */
export class ApiError extends Error {
  constructor(public readonly problem: Problem) {
    super(problem.title);
    this.name = 'ApiError';
  }

  get status() {
    return this.problem.status;
  }

  get type() {
    return this.problem.type;
  }
}

/**
 * No llegó respuesta (red caída, timeout). NO sabemos si la operación se aplicó:
 * la UI debe volver a consultar el estado antes de decir éxito o falla (UC-002 E7.1, BR-RES-007).
 */
export class UnknownOutcomeError extends Error {
  constructor(cause?: unknown) {
    super('No se recibió respuesta del servidor. Verificando el estado actual…');
    this.name = 'UnknownOutcomeError';
    this.cause = cause;
  }
}

type FetchLike = (input: string, init?: RequestInit) => Promise<Response>;

/**
 * Cliente HTTP de la SPA:
 * - credentials: 'include' para la cookie de sesión (nunca se lee desde JS: es HttpOnly).
 * - Header X-CSRF-TOKEN en todo POST (NFR-SEC-002). El token se pide a /api/auth/csrf y se
 *   renueva después de login/logout porque queda ligado al usuario.
 * - Traduce ProblemDetails a ApiError.
 */
export function createApiClient(fetchImpl: FetchLike = (input, init) => fetch(input, init)) {
  let csrfToken: string | null = null;

  async function parseProblem(response: Response): Promise<Problem> {
    try {
      const body = (await response.json()) as Partial<Problem>;
      return {
        type: body.type ?? 'server-error',
        title: body.title ?? 'Error inesperado.',
        status: body.status ?? response.status,
        detail: body.detail,
      };
    } catch {
      return { type: 'server-error', title: 'Error inesperado.', status: response.status };
    }
  }

  async function send<T>(method: 'GET' | 'POST', path: string, body?: unknown): Promise<T> {
    const headers: Record<string, string> = { Accept: 'application/json' };
    if (body !== undefined) {
      headers['Content-Type'] = 'application/json';
    }
    if (method === 'POST') {
      if (csrfToken === null) {
        await refreshCsrf();
      }
      headers['X-CSRF-TOKEN'] = csrfToken ?? '';
    }

    let response: Response;
    try {
      response = await fetchImpl(path, {
        method,
        headers,
        credentials: 'include',
        body: body === undefined ? undefined : JSON.stringify(body),
      });
    } catch (err) {
      throw new UnknownOutcomeError(err);
    }

    if (!response.ok) {
      throw new ApiError(await parseProblem(response));
    }
    if (response.status === 204) {
      return undefined as T;
    }
    return (await response.json()) as T;
  }

  async function refreshCsrf(): Promise<void> {
    const result = await send<{ token: string }>('GET', '/api/auth/csrf');
    csrfToken = result.token;
  }

  return {
    get: <T>(path: string) => send<T>('GET', path),
    post: <T>(path: string, body?: unknown) => send<T>('POST', path, body),
    refreshCsrf,
    /** Solo para pruebas. */
    get csrfToken() {
      return csrfToken;
    },
  };
}

export const api = createApiClient();

/** Mensaje para el usuario según la categoría del error (FR-ERR-002). */
export function describeError(err: unknown): string {
  if (err instanceof UnknownOutcomeError) {
    return err.message;
  }
  if (err instanceof ApiError) {
    switch (err.type) {
      case 'unauthenticated':
        return 'Tu sesión no es válida. Inicia sesión de nuevo.';
      case 'forbidden':
        return 'Tu rol no permite esta acción.';
      case 'not-found':
        return 'No se encontró lo que buscabas.';
      case 'conflict':
        return `No se pudo completar: ${err.problem.title}`;
      case 'validation':
        return `Datos no válidos: ${err.problem.title}`;
      default:
        return 'Ocurrió un error en el servidor. No se aplicó ningún cambio.';
    }
  }
  return 'Ocurrió un error inesperado.';
}
