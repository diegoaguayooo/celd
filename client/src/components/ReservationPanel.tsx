import { useState } from 'react';
import { UnknownOutcomeError, api, describeError } from '../api/apiClient';
import type { ReservationDetail, ReservationSummary } from '../api/types';
import { useLoad } from '../useLoad';
import { AsyncState, Feedback, StatusBadge, formatDate } from './AsyncState';

export interface PanelAction {
  label: string;
  /** Ruta POST relativa al detalle, ej. "cancel" o "pickup". */
  path: string;
  /** Solo se muestra cuando el estado lo permite. El servidor vuelve a validar (no es frontera). */
  visibleWhen: (r: ReservationDetail) => boolean;
}

/**
 * Lista de reservas + detalle con historial (FR-RES-002, 004, 007) + acciones.
 * Después de cada acción, con éxito, falla o sin respuesta, se vuelve a consultar al servidor (BR-RES-007).
 */
export function ReservationPanel(props: {
  title: string;
  listPath: string;
  detailBase: string;
  emptyText: string;
  showStudent: boolean;
  actions: PanelAction[];
  statusFilter?: boolean;
}) {
  const [status, setStatus] = useState('');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<{ kind: 'success' | 'error' | 'info'; text: string } | null>(null);
  const [busy, setBusy] = useState(false);

  const list = useLoad(
    () => api.get<ReservationSummary[]>(status ? `${props.listPath}?status=${encodeURIComponent(status)}` : props.listPath),
    [props.listPath, status],
  );
  const detail = useLoad(
    () => (selectedId ? api.get<ReservationDetail>(`${props.detailBase}/${selectedId}`) : Promise.resolve(null)),
    [props.detailBase, selectedId],
  );

  async function run(action: PanelAction, r: ReservationDetail) {
    setBusy(true);
    setFeedback(null);
    try {
      const updated = await api.post<ReservationDetail>(`${props.detailBase}/${r.id}/${action.path}`);
      setFeedback({ kind: 'success', text: `${action.label}: la reserva ahora está ${updated.status}.` });
    } catch (err) {
      setFeedback({ kind: err instanceof UnknownOutcomeError ? 'info' : 'error', text: describeError(err) });
    } finally {
      setBusy(false);
      await Promise.all([list.reload(), detail.reload()]);
    }
  }

  const rows = list.data ?? [];

  return (
    <section aria-labelledby="panel-title">
      <h1 id="panel-title">{props.title}</h1>

      {props.statusFilter && (
        <label>
          Filtrar por estado
          <select value={status} onChange={(e) => setStatus(e.target.value)}>
            <option value="">Todos</option>
            <option value="Reserved">Reserved</option>
            <option value="CheckedOut">CheckedOut</option>
            <option value="Cancelled">Cancelled</option>
            <option value="Returned">Returned</option>
          </select>
        </label>
      )}

      <AsyncState loading={list.loading && !list.data} error={list.error} empty={rows.length === 0} emptyText={props.emptyText} onRetry={list.reload}>
        <table>
          <thead>
            <tr>
              <th scope="col">Item</th>
              {props.showStudent && <th scope="col">Estudiante</th>}
              <th scope="col">Estado</th>
              <th scope="col">Creada</th>
              <th scope="col">
                <span className="visually-hidden">Acciones</span>
              </th>
            </tr>
          </thead>
          <tbody>
            {rows.map((r) => (
              <tr key={r.id} aria-current={r.id === selectedId ? 'true' : undefined}>
                <td>
                  {r.equipmentName} ({r.assetCode})
                </td>
                {props.showStudent && <td>{r.studentDisplayName}</td>}
                <td>
                  <StatusBadge status={r.status} /> {r.isActive ? '· activa' : '· terminada'}
                </td>
                <td>{formatDate(r.createdAtUtc)}</td>
                <td>
                  <button type="button" onClick={() => setSelectedId(r.id)}>
                    Ver detalle
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </AsyncState>

      {feedback && <Feedback kind={feedback.kind} text={feedback.text} />}

      {selectedId && (
        <AsyncState loading={detail.loading && !detail.data} error={detail.error} empty={false} emptyText="" onRetry={detail.reload}>
          {detail.data && (
            <article className="detail" aria-labelledby="detail-title">
              <h2 id="detail-title">
                {detail.data.equipmentName} · <StatusBadge status={detail.data.status} />
              </h2>
              <h3>Historial</h3>
              <ol>
                {detail.data.history.map((h, i) => (
                  <li key={i}>
                    {formatDate(h.occurredAtUtc)}: {h.eventType} → {h.resultingStatus} (por {h.actorDisplayName})
                  </li>
                ))}
              </ol>
              <div className="actions">
                {props.actions
                  .filter((a) => a.visibleWhen(detail.data!))
                  .map((a) => (
                    <button key={a.path} type="button" disabled={busy} onClick={() => run(a, detail.data!)}>
                      {a.label}
                    </button>
                  ))}
              </div>
            </article>
          )}
        </AsyncState>
      )}
    </section>
  );
}
