import { createContext, useCallback, useContext, useRef, useState, type ReactNode } from 'react';
import { Link } from 'react-router-dom';

export type ToastKind = 'success' | 'error' | 'info';

export interface ToastInput {
  kind: ToastKind;
  text: string;
  link?: { to: string; label: string };
}

interface Toast extends ToastInput {
  id: number;
  leaving: boolean;
}

const ToastContext = createContext<(t: ToastInput) => void>(() => undefined);

/**
 * Avisos de resultado (FR-ERR-002). Las regiones viven siempre en el DOM para que los lectores
 * de pantalla anuncien el texto: éxito/info con role="status", errores con role="alert".
 * Los errores no se cierran solos: se quedan hasta que la persona los cierra.
 */
export function ToastProvider({ children }: { children: ReactNode }) {
  const [toasts, setToasts] = useState<Toast[]>([]);
  const nextId = useRef(0);

  const dismiss = useCallback((id: number) => {
    setToasts((ts) => ts.map((t) => (t.id === id ? { ...t, leaving: true } : t)));
    window.setTimeout(() => setToasts((ts) => ts.filter((t) => t.id !== id)), 220);
  }, []);

  const push = useCallback(
    (input: ToastInput) => {
      const id = ++nextId.current;
      setToasts((ts) => [...ts.slice(-2), { ...input, id, leaving: false }]);
      if (input.kind !== 'error') window.setTimeout(() => dismiss(id), 7000);
    },
    [dismiss],
  );

  const render = (t: Toast) => (
    <div key={t.id} className={`toast toast-${t.kind}${t.leaving ? ' is-leaving' : ''}`}>
      <span className="toast-icon" aria-hidden="true" />
      <span className="visually-hidden">{t.kind === 'error' ? 'Error: ' : t.kind === 'success' ? 'Listo: ' : 'Aviso: '}</span>
      <span className="toast-text">{t.text}</span>
      {t.link && (
        <Link className="toast-link" to={t.link.to} onClick={() => dismiss(t.id)}>
          {t.link.label}
        </Link>
      )}
      <button type="button" className="toast-close" onClick={() => dismiss(t.id)}>
        <span className="visually-hidden">Cerrar aviso</span>
        <svg viewBox="0 0 16 16" aria-hidden="true">
          <path d="M4 4l8 8M12 4l-8 8" />
        </svg>
      </button>
    </div>
  );

  return (
    <ToastContext.Provider value={push}>
      {children}
      <div className="toasts">
        <div role="status" aria-live="polite" className="toast-stack">
          {toasts.filter((t) => t.kind !== 'error').map(render)}
        </div>
        <div role="alert" className="toast-stack">
          {toasts.filter((t) => t.kind === 'error').map(render)}
        </div>
      </div>
    </ToastContext.Provider>
  );
}

export function useToast() {
  return useContext(ToastContext);
}
