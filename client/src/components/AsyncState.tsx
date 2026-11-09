import type { ReactNode } from 'react';
import { describeError } from '../api/apiClient';

/**
 * FR-ERR-002 / NFR-USAB-001: estados de carga, vacío y falla como TEXTO legible (no solo color),
 * anunciados a lectores de pantalla con role="status" / role="alert".
 */
export function AsyncState(props: {
  loading: boolean;
  error: unknown;
  empty: boolean;
  emptyText: string;
  onRetry?: () => void;
  children: ReactNode;
}) {
  if (props.loading) {
    return <p role="status">Cargando…</p>;
  }
  if (props.error) {
    return (
      <div role="alert" className="alert">
        <p>{describeError(props.error)}</p>
        {props.onRetry && (
          <button type="button" onClick={props.onRetry}>
            Reintentar
          </button>
        )}
      </div>
    );
  }
  if (props.empty) {
    return <p role="status">{props.emptyText}</p>;
  }
  return <>{props.children}</>;
}

/** Mensaje de resultado de una acción (éxito o falla). */
export function Feedback({ kind, text }: { kind: 'success' | 'error' | 'info'; text: string }) {
  return (
    <p role={kind === 'error' ? 'alert' : 'status'} className={`feedback feedback-${kind}`}>
      {kind === 'success' ? 'Listo: ' : kind === 'error' ? 'Error: ' : ''}
      {text}
    </p>
  );
}

export function StatusBadge({ status }: { status: string }) {
  const labels: Record<string, string> = {
    Reserved: 'Reservada',
    CheckedOut: 'Prestada',
    Cancelled: 'Cancelada',
    Returned: 'Devuelta',
  };
  return <span className={`badge badge-${status}`}>{labels[status] ?? status}</span>;
}

export function formatDate(iso: string) {
  // Q-14: se guarda en UTC y se muestra en la hora local del navegador.
  return new Date(iso).toLocaleString();
}
