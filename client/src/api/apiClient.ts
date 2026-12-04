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

export interface ApiClientOptions {
  /** Tiempo máximo de espera por respuesta. Pasado ese tiempo se trata como "sin respuesta". */
  timeoutMs?: number;
  /** Espera antes del único reintento automático de un GET que no obtuvo respuesta. */
  retryDelayMs?: number;
}

/**
 * Cliente HTTP de la SPA:
 * - credentials: 'include' para la cookie de sesión (nunca se lee desde JS: es HttpOnly).
 * - Header X-CSRF-TOKEN en todo POST (NFR-SEC-002). El token se pide a /api/auth/csrf y se
 *   renueva después de login/logout porque queda ligado al usuario.
 * - Traduce ProblemDetails a ApiError.
 * - Timeout en toda petición. Un GET sin respuesta se reintenta UNA vez (es idempotente);
 *   un POST nunca se reintenta solo: podría aplicarse dos veces (UC-002 E7.1).
 * - Avisa a quien escuche cuando el servidor responde 401 fuera de /api/auth (sesión vencida).
 */
export function createApiClient(
  fetchImpl: FetchLike = (input, init) => fetch(input, init),
  { timeoutMs = 15_000, retryDelayMs = 700 }: ApiClientOptions = {},
) {
  let csrfToken: string | null = null;
  const unauthorizedListeners = new Set<() => void>();

  async function fetchWithTimeout(path: string, init: RequestInit): Promise<Response> {
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), timeoutMs);
    try {
      return await fetchImpl(path, { ...init, signal: controller.signal });
    } finally {
      clearTimeout(timer);
    }
  }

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

    const init: RequestInit = {
      method,
      headers,
      credentials: 'include',
      body: body === undefined ? undefined : JSON.stringify(body),
    };

    let response: Response;
    try {
      response = await fetchWithTimeout(path, init);
    } catch (err) {
      if (method !== 'GET') throw new UnknownOutcomeError(err);
      await new Promise((resolve) => setTimeout(resolve, retryDelayMs));
      try {
        response = await fetchWithTimeout(path, init);
      } catch (retryErr) {
        throw new UnknownOutcomeError(retryErr);
      }
    }

    if (!response.ok) {
      const problem = await parseProblem(response);
      if (response.status === 401 && !path.startsWith('/api/auth/')) {
        unauthorizedListeners.forEach((listener) => listener());
      }
      throw new ApiError(problem);
    }
    if (response.status === 204) {
      return undefined as T;
    }
    try {
      return (await response.json()) as T;
    } catch (err) {
      // 2xx con un cuerpo que no es JSON (p. ej. un proxy devolvió HTML). En un POST el servidor
      // sí pudo aplicar el cambio, así que no sabemos el resultado; en un GET es un error normal.
      if (method !== 'GET') throw new UnknownOutcomeError(err);
      throw new ApiError({ type: 'server-error', title: 'Respuesta no válida del servidor.', status: response.status });
    }
  }

  async function refreshCsrf(): Promise<void> {
    const result = await send<{ token: string }>('GET', '/api/auth/csrf');
    csrfToken = result.token;
  }

  return {
    get: <T>(path: string) => send<T>('GET', path),
    post: <T>(path: string, body?: unknown) => send<T>('POST', path, body),
    refreshCsrf,
    /** Se llama cuando el servidor rechaza la sesión (401) en una ruta que no es de auth. */
    onUnauthorized(listener: () => void) {
      unauthorizedListeners.add(listener);
      return () => {
        unauthorizedListeners.delete(listener);
      };
    },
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
      case 'rate-limited':
        // ADR-004: el servidor frenó demasiados intentos seguidos; no se hizo ningún cambio.
        return 'Demasiados intentos seguidos. Espera un minuto y vuelve a intentarlo.';
      default:
        return 'Ocurrió un error en el servidor. No se aplicó ningún cambio.';
    }
  }
  return 'Ocurrió un error inesperado.';
}
