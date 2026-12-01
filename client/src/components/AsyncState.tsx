import type { ReactNode } from 'react';
import { describeError } from '../api/apiClient';
import type { ReservationStatus } from '../api/types';

/**
 * FR-ERR-002 / NFR-USAB-001: estados de carga, vacío y falla como TEXTO legible (no solo color),
 * anunciados a lectores de pantalla con role="status" / role="alert".
 */
export function AsyncState(props: {
  loading: boolean;
  error: unknown;
  empty: boolean;
  emptyText: string;
  emptyAction?: ReactNode;
  loadingFallback?: ReactNode;
  onRetry?: () => void;
  children: ReactNode;
}) {
  if (props.loading) {
    return (
      <>
        <p role="status" className={props.loadingFallback ? 'visually-hidden' : 'state-note'}>
          Cargando…
        </p>
        {props.loadingFallback}
      </>
    );
  }
  if (props.error) {
    return (
      <div role="alert" className="state-panel state-error">
        <p>{describeError(props.error)}</p>
        {props.onRetry && (
          <button type="button" className="btn btn-secondary" onClick={props.onRetry}>
            Reintentar
          </button>
        )}
      </div>
    );
  }
  if (props.empty) {
    return (
      <div className="state-panel">
        <p role="status">{props.emptyText}</p>
        {props.emptyAction}
      </div>
    );
  }
  return <>{props.children}</>;
}

/** Mensaje de resultado en línea (lo usa el login; el resto de acciones usa avisos flotantes). */
export function Feedback({ kind, text }: { kind: 'success' | 'error' | 'info'; text: string }) {
  return (
    <p role={kind === 'error' ? 'alert' : 'status'} className={`feedback feedback-${kind}`}>
      {kind === 'success' ? 'Listo: ' : kind === 'error' ? 'Error: ' : ''}
      {text}
    </p>
  );
}

export const statusLabels: Record<ReservationStatus, string> = {
  Reserved: 'Reservada',
  CheckedOut: 'Prestada',
  Cancelled: 'Cancelada',
  Returned: 'Devuelta',
};

export function StatusBadge({ status }: { status: string }) {
  // key: al cambiar de estado la etiqueta se vuelve a montar y su animación muestra el cambio.
  return (
    <span key={status} className={`badge badge-${status}`}>
      {statusLabels[status as ReservationStatus] ?? status}
    </span>
  );
}

/** Disponibilidad como texto (NFR-USAB-001); el punto de color es solo un apoyo visual. */
export function Availability({ available }: { available: boolean }) {
  return <span className={`avail ${available ? 'is-available' : 'is-taken'}`}>{available ? 'Available' : 'Unavailable'}</span>;
}

/** Código de inventario con forma de etiqueta de activo (la que lleva el equipo pegada). */
export function AssetTag({ code }: { code: string }) {
  return (
    <span className="asset-tag">
      <span className="visually-hidden">Código </span>
      {code}
    </span>
  );
}

export function formatDate(iso: string) {
  // Q-14: se guarda en UTC y se muestra en la hora local del navegador.
  return new Date(iso).toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' });
}

/** Hay datos de antes pero la última actualización falló: se muestran con aviso, no se esconden. */
export function StaleNotice({ onRetry }: { onRetry: () => void }) {
  return (
    <div role="alert" className="stale-notice">
      <span>No se pudo actualizar. Lo que ves puede estar desactualizado.</span>
      <button type="button" className="btn btn-quiet btn-small" onClick={onRetry}>
        Reintentar
      </button>
    </div>
  );
}
