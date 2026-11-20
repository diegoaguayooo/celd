import { createContext, useCallback, useContext, useEffect, useRef, useState, type ReactNode } from 'react';
import { ApiError, api } from '../api/apiClient';
import type { Me } from '../api/types';
import { useToast } from '../components/Toast';
import { clearLoadCache } from '../useLoad';

interface AuthState {
  me: Me | null;
  loading: boolean;
  login: (userName: string, password: string) => Promise<Me>;
  logout: () => Promise<void>;
  refresh: () => Promise<void>;
}

const AuthContext = createContext<AuthState | null>(null);

/**
 * FR-AUT-003: el rol solo decide qué navegación se muestra. NO es una frontera de seguridad:
 * el servidor vuelve a validar todo (BR-AUT-003).
 */
export function AuthProvider({ children }: { children: ReactNode }) {
  const [me, setMe] = useState<Me | null>(null);
  const [loading, setLoading] = useState(true);
  const toast = useToast();
  const meRef = useRef<Me | null>(null);
  meRef.current = me;

  // Sesión vencida o rotada en otro lado (logout en otra pestaña, SecurityStamp nuevo):
  // se limpia lo que había en pantalla y las páginas protegidas mandan a login.
  useEffect(
    () =>
      api.onUnauthorized(() => {
        if (!meRef.current) return;
        setMe(null);
        clearLoadCache();
        toast({ kind: 'error', text: 'Tu sesión terminó. Inicia sesión otra vez para seguir.' });
      }),
    [toast],
  );

  const refresh = useCallback(async () => {
    try {
      setMe(await api.get<Me>('/api/auth/me'));
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) {
        setMe(null);
      } else {
        throw err;
      }
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    refresh().catch(() => setLoading(false));
  }, [refresh]);

  const login = useCallback(async (userName: string, password: string) => {
    await api.refreshCsrf();
    const result = await api.post<Me>('/api/auth/login', { userName, password });
    await api.refreshCsrf(); // el token CSRF queda ligado al usuario nuevo
    setMe(result);
    return result;
  }, []);

  const logout = useCallback(async () => {
    try {
      await api.post('/api/auth/logout');
    } finally {
      setMe(null);
      clearLoadCache(); // lo de un usuario no se le muestra al siguiente
      await api.refreshCsrf().catch(() => undefined);
    }
  }, []);

  return <AuthContext.Provider value={{ me, loading, login, logout, refresh }}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthState {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth debe usarse dentro de AuthProvider');
  return ctx;
}
