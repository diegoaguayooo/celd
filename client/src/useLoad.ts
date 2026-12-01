import { useCallback, useEffect, useRef, useState } from 'react';

/** Última respuesta por clave. Solo sirve para pintar algo al instante; siempre se vuelve a pedir. */
const cache = new Map<string, unknown>();

/** No volver a pedir por foco/visibilidad más seguido que esto. */
const REFRESH_AFTER_MS = 15_000;

/**
 * Carga datos del servidor y permite volver a cargarlos (BR-RES-007: el servidor es la verdad).
 * - Con `cacheKey`, al volver a una pantalla se muestra la última respuesta mientras llega la nueva.
 * - Se vuelve a pedir solo al regresar a la pestaña o al recuperar la conexión, para que nadie
 *   actúe sobre una pantalla vieja (p. ej. la cola de Staff abierta toda la mañana).
 */
export function useLoad<T>(
  loader: () => Promise<T>,
  deps: unknown[],
  options: { cacheKey?: string; keepPreviousData?: boolean } = {},
) {
  const { cacheKey, keepPreviousData = true } = options;
  const [data, setData] = useState<T | null>(() => (cacheKey ? ((cache.get(cacheKey) as T) ?? null) : null));
  const [error, setError] = useState<unknown>(null);
  const [loading, setLoading] = useState(true);
  // Solo la respuesta de la última petición cuenta: una respuesta vieja que llega tarde
  // (por ejemplo al cambiar rápido de filtro) no debe pisar a la nueva.
  const latest = useRef(0);
  const lastLoadedAt = useRef(0);

  // eslint-disable-next-line react-hooks/exhaustive-deps
  const load = useCallback(loader, deps);

  const reload = useCallback(async () => {
    const ticket = ++latest.current;
    setLoading(true);
    setError(null);
    try {
      const result = await load();
      if (ticket === latest.current) {
        setData(result);
        lastLoadedAt.current = Date.now();
        if (cacheKey) cache.set(cacheKey, result);
      }
    } catch (err) {
      if (ticket === latest.current) setError(err);
    } finally {
      if (ticket === latest.current) setLoading(false);
    }
  }, [load, cacheKey]);

  // Con keepPreviousData=false, al cambiar de clave (p. ej. otro filtro) NO se muestran los datos de la
  // clave anterior: se muestra lo guardado para la nueva clave o el estado de carga.
  // (Patrón de React "ajustar estado cuando cambia una prop": se hace durante el render, con estado.)
  const [shownKey, setShownKey] = useState(cacheKey);
  if (!keepPreviousData && shownKey !== cacheKey) {
    setShownKey(cacheKey);
    setData(cacheKey ? ((cache.get(cacheKey) as T) ?? null) : null);
  }

  useEffect(() => {
    void reload();
  }, [reload]);

  useEffect(() => {
    function refreshIfStale() {
      if (document.visibilityState === 'visible' && Date.now() - lastLoadedAt.current > REFRESH_AFTER_MS) void reload();
    }
    function refreshNow() {
      void reload();
    }
    document.addEventListener('visibilitychange', refreshIfStale);
    window.addEventListener('focus', refreshIfStale);
    window.addEventListener('online', refreshNow);
    return () => {
      document.removeEventListener('visibilitychange', refreshIfStale);
      window.removeEventListener('focus', refreshIfStale);
      window.removeEventListener('online', refreshNow);
    };
  }, [reload]);

  return { data, error, loading, reload };
}

/** Para pruebas o al cerrar sesión: lo de un usuario no se le muestra a otro. */
export function clearLoadCache() {
  cache.clear();
}
