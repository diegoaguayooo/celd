import { useEffect, useMemo, useRef, useState, type CSSProperties } from 'react';
import { useSearchParams } from 'react-router-dom';
import { UnknownOutcomeError, api, describeError } from '../api/apiClient';
import type { EquipmentSummary, ReservationDetail, ReservationStatus, ReservationSummary } from '../api/types';
import { TransitionLink } from '../transitions';
import { useLoad } from '../useLoad';
import { useOnline } from '../useOnline';
import { AssetTag, AsyncState, StaleNotice, StatusBadge, formatDate, statusLabels } from './AsyncState';
import { Glyph, tintClass } from './Glyph';
import { Pagination, paginate } from './Pagination';
import { useToast } from './Toast';
import { prefersLessMotion } from '../a11yPrefs';

export interface PanelAction {
  label: string;
  /** Ruta POST relativa al detalle, ej. "cancel" o "pickup". */
  path: string;
  /** Solo se muestra cuando el estado lo permite. El servidor vuelve a validar (no es frontera). */
  visibleWhen: (r: ReservationSummary) => boolean;
  /** Si existe, la acción pide un segundo clic para confirmar (para lo que no se puede deshacer). */
  confirmLabel?: string;
  tone: 'primary' | 'danger';
}

const PAGE_SIZE = 6;

const filterOptions: { value: '' | ReservationStatus; label: string }[] = [
  { value: '', label: 'Todas' },
  { value: 'Reserved', label: 'Reservadas' },
  { value: 'CheckedOut', label: 'Prestadas' },
  { value: 'Returned', label: 'Devueltas' },
  { value: 'Cancelled', label: 'Canceladas' },
];

/**
 * Lista de reservas + detalle con historial (FR-RES-002, 004, 007) + acciones.
 * Las acciones están en cada fila (un clic) y también en el detalle.
 * Después de cada acción, con éxito, falla o sin respuesta, se vuelve a consultar al servidor (BR-RES-007).
 */
export function ReservationPanel(props: {
  title: string;
  intro: string;
  listPath: string;
  detailBase: string;
  emptyText: string;
  emptyLink?: { to: string; label: string };
  showStudent: boolean;
  actions: PanelAction[];
  statusFilter?: boolean;
}) {
  const toast = useToast();
  const online = useOnline();
  const [busyId, setBusyId] = useState<string | null>(null);
  const paneRef = useRef<HTMLElement>(null);
  const listRef = useRef<HTMLUListElement>(null);

  // Filtro, página y reserva elegida viven en la URL: se pueden recargar, compartir y volver atrás.
  const [params, setParams] = useSearchParams();
  const rawStatus = params.get('estado') ?? '';
  const urlStatus = (filterOptions.some((o) => o.value === rawStatus) ? rawStatus : '') as '' | ReservationStatus;
  // El filtro elegido se refleja al instante: React Router 7 aplica los cambios de URL dentro de una
  // transición, y sin este estado el radio tardaría un instante en marcarse (lo detectó E2E-01).
  // La URL sigue siendo la fuente: atrás/adelante o un enlace compartido actualizan este valor.
  const [status, setStatusNow] = useState(urlStatus);
  useEffect(() => setStatusNow(urlStatus), [urlStatus]);
  const selectedId = params.get('r');
  const requestedPage = Number.parseInt(params.get('page') ?? '1', 10) || 1;

  function setParam(changes: Record<string, string | null>, push = false) {
    setParams(
      (prev) => {
        const next = new URLSearchParams(prev);
        for (const [k, v] of Object.entries(changes)) {
          if (v) next.set(k, v);
          else next.delete(k);
        }
        return next;
      },
      { replace: !push },
    );
  }
  const setStatus = (value: '' | ReservationStatus) => {
    setStatusNow(value);
    setParam({ estado: value || null, page: null });
  };
  const setSelectedId = (id: string) => setParam({ r: id });

  const list = useLoad(
    () => api.get<ReservationSummary[]>(status ? `${props.listPath}?status=${encodeURIComponent(status)}` : props.listPath),
    [props.listPath, status],
    { cacheKey: `${props.listPath}?${status}`, keepPreviousData: false },
  );
  const detail = useLoad(
    () => (selectedId ? api.get<ReservationDetail>(`${props.detailBase}/${selectedId}`) : Promise.resolve(null)),
    [props.detailBase, selectedId],
  );
  // El resumen de reserva no trae la categoría; el catálogo público sí (solo para el dibujo).
  const equipment = useLoad(() => api.get<EquipmentSummary[]>('/api/equipment'), [], { cacheKey: 'equipment?|' });
  const categoryOf = useMemo(() => new Map((equipment.data ?? []).map((e) => [e.id, e.category])), [equipment.data]);

  function select(id: string) {
    setSelectedId(id);
    if (window.matchMedia('(max-width: 899px)').matches) {
      requestAnimationFrame(() => paneRef.current?.scrollIntoView({ behavior: prefersLessMotion() ? 'auto' : 'smooth', block: 'start' }));
    }
  }

  async function run(action: PanelAction, r: ReservationSummary) {
    if (busyId) return; // una acción a la vez: el doble clic no manda dos transiciones
    setBusyId(r.id);
    try {
      const updated = await api.post<ReservationDetail>(`${props.detailBase}/${r.id}/${action.path}`);
      toast({
        kind: 'success',
        text: `${action.label}: la reserva ahora está ${updated.status} (${statusLabels[updated.status].toLowerCase()}).`,
      });
    } catch (err) {
      toast({ kind: err instanceof UnknownOutcomeError ? 'info' : 'error', text: describeError(err) });
    } finally {
      setBusyId(null);
      // Al terminar, el detalle muestra la reserva tocada con su historial nuevo.
      if (r.id === selectedId) await Promise.all([list.reload(), detail.reload()]);
      else {
        setSelectedId(r.id);
        await list.reload();
      }
    }
  }

  // Activas primero (FR-RES-002: activas y terminadas se distinguen); dentro, el orden del servidor.
  const rows = useMemo(() => [...(list.data ?? [])].sort((a, b) => Number(b.isActive) - Number(a.isActive)), [list.data]);
  const pageInfo = paginate(rows, requestedPage, PAGE_SIZE);
  const filterIndex = filterOptions.findIndex((o) => o.value === status);

  function goToPage(p: number) {
    setParam({ page: p > 1 ? String(p) : null }, true);
    listRef.current?.scrollIntoView({ behavior: prefersLessMotion() ? 'auto' : 'smooth', block: 'nearest' });
    listRef.current?.focus({ preventScroll: true });
  }
  const selected = detail.data && detail.data.id === selectedId ? detail.data : null;

  return (
    <section aria-labelledby="panel-title" className="panel">
      <header className="panel-head">
        <div>
          <h1 id="panel-title" className="display display-small">
            {props.title}
          </h1>
          <p className="lede">{props.intro}</p>
        </div>

        {props.statusFilter && (
          <fieldset className="segmented" style={{ '--n': filterOptions.length, '--at': filterIndex } as CSSProperties}>
            <legend className="visually-hidden">Filtrar por estado</legend>
            <span className="segmented-thumb" aria-hidden="true" />
            {filterOptions.map((o) => (
              <label key={o.value} className="segmented-option">
                <input type="radio" name="status-filter" value={o.value} checked={status === o.value} onChange={() => setStatus(o.value)} />
                <span>{o.label}</span>
              </label>
            ))}
          </fieldset>
        )}
      </header>

      <div className="panel-body">
        <div className="panel-list">
          <AsyncState
            loading={list.loading && !list.data}
            error={list.data ? null : list.error}
            empty={rows.length === 0}
            emptyText={props.emptyText}
            emptyAction={
              props.emptyLink && (
                <TransitionLink to={props.emptyLink.to} className="btn btn-primary">
                  {props.emptyLink.label}
                </TransitionLink>
              )
            }
            loadingFallback={<SkeletonRows />}
            onRetry={list.reload}
          >
            {Boolean(list.error) && list.data && <StaleNotice onRetry={list.reload} />}
            <ul
              ref={listRef}
              key={pageInfo.page}
              role="list"
              tabIndex={-1}
              className={`rows${list.loading ? ' is-refreshing' : ''}`}
              aria-busy={list.loading}
              aria-label="Reservas"
            >
              {pageInfo.pageItems.map((r, index) => {
                const category = categoryOf.get(r.equipmentItemId) ?? '';
                const inline = props.actions.filter((a) => a.visibleWhen(r));
                return (
                  <li
                    key={r.id}
                    className={`row${r.id === selectedId ? ' is-selected' : ''}${r.isActive ? '' : ' is-done'}`}
                    style={{ '--i': index } as CSSProperties}
                  >
                    <button type="button" className="row-main" aria-current={r.id === selectedId ? 'true' : undefined} onClick={() => select(r.id)}>
                      <span className={`row-glyph ${tintClass(category)}`} aria-hidden="true">
                        <Glyph category={category} />
                      </span>
                      <span className="row-text">
                        <span className="row-title">{r.equipmentName}</span>
                        <span className="row-sub">
                          {props.showStudent && <span>{r.studentDisplayName}</span>}
                          <span>{formatDate(r.createdAtUtc)}</span>
                          <DeadlineText reservation={r} />
                        </span>
                      </span>
                      <span className="row-status">
                        <StatusBadge status={r.status} />
                        {r.isOverdue && <span className="badge badge-overdue">Atrasado</span>}
                        <span className="row-state">{r.isActive ? 'activa' : 'terminada'}</span>
                      </span>
                      <span className="visually-hidden">Ver detalle</span>
                    </button>
                    {inline.length > 0 && (
                      <div className="row-actions">
                        {inline.map((a) => (
                          <ActionButton key={a.path} action={a} busy={busyId === r.id} disabled={busyId !== null || !online} small onRun={() => run(a, r)} />
                        ))}
                      </div>
                    )}
                  </li>
                );
              })}
            </ul>
            <Pagination {...pageInfo} noun="reservas" onChange={goToPage} />
          </AsyncState>
        </div>

        <aside ref={paneRef} className="pane" aria-label="Detalle de la reserva">
          {!selectedId ? (
            <div className="pane-empty">
              <Glyph category="" />
              <p>Elige una reserva para ver su historial.</p>
            </div>
          ) : (
            <AsyncState loading={!selected && !detail.error} error={detail.error} empty={false} emptyText="" onRetry={detail.reload}>
              {selected && (
                <article key={selected.id} className="pane-card">
                  <div className={`pane-stage ${tintClass(categoryOf.get(selected.equipmentItemId) ?? '')}`}>
                    <Glyph category={categoryOf.get(selected.equipmentItemId) ?? ''} />
                  </div>
                  <h2 id="detail-title" className="pane-title">
                    {selected.equipmentName}
                  </h2>
                  <p className="pane-meta">
                    <AssetTag code={selected.assetCode} />
                    <StatusBadge status={selected.status} />
                    {selected.isOverdue && <span className="badge badge-overdue">Atrasado</span>}
                  </p>
                  <p className="pane-deadline">
                    <DeadlineText reservation={selected} />
                  </p>
                  {props.showStudent && <p className="pane-student">Reservada por {selected.studentDisplayName}</p>}

                  <h3 className="pane-subtitle">Historial</h3>
                  <ol className="timeline" aria-label="Historial">
                    {selected.history.map((h, i) => (
                      <li key={`${h.occurredAtUtc}-${i}`} className="timeline-item" style={{ '--i': i } as CSSProperties}>
                        <time dateTime={h.occurredAtUtc}>{formatDate(h.occurredAtUtc)}</time>{' '}
                        <span className="timeline-event">
                          {h.eventType} → {h.resultingStatus}
                        </span>{' '}
                        <span className="timeline-actor">(por {h.actorDisplayName})</span>
                      </li>
                    ))}
                  </ol>

                  <div className="pane-actions">
                    {props.actions
                      .filter((a) => a.visibleWhen(selected))
                      .map((a) => (
                        <ActionButton key={a.path} action={a} busy={busyId === selected.id} disabled={busyId !== null || !online} onRun={() => run(a, selected)} />
                      ))}
                  </div>
                </article>
              )}
            </AsyncState>
          )}
        </aside>
      </div>
    </section>
  );
}

/**
 * CR-02: plazo de recogida (Reserved) o fecha de devolución (CheckedOut), en texto y no solo con color
 * (NFR-USAB-001). Con la regla apagada el API no manda fechas y no se muestra nada.
 */
function DeadlineText({ reservation: r }: { reservation: ReservationSummary }) {
  if (r.status === 'Reserved' && r.pickupDeadlineUtc) {
    return <span>Recoger antes de {formatDate(r.pickupDeadlineUtc)}</span>;
  }
  if (r.status === 'CheckedOut' && r.dueAtUtc) {
    return <span>{r.isOverdue ? 'Debía devolverse el' : 'Devolver antes de'} {formatDate(r.dueAtUtc)}</span>;
  }
  return null;
}

/** Botón de acción. Con `confirmLabel`, el primer clic lo "arma" y el segundo confirma (se desarma solo). */
function ActionButton(props: { action: PanelAction; busy: boolean; disabled: boolean; small?: boolean; onRun: () => void }) {
  const [armed, setArmed] = useState(false);
  useEffect(() => {
    if (!armed) return;
    const t = window.setTimeout(() => setArmed(false), 4000);
    return () => window.clearTimeout(t);
  }, [armed]);

  const { action } = props;
  const tone = armed ? 'btn-danger' : action.tone === 'danger' ? 'btn-secondary btn-danger-text' : 'btn-primary';
  return (
    <button
      type="button"
      className={`btn ${tone}${props.small ? ' btn-small' : ''}${armed ? ' is-armed' : ''}`}
      disabled={props.disabled}
      onClick={() => {
        if (action.confirmLabel && !armed) {
          setArmed(true);
          return;
        }
        setArmed(false);
        props.onRun();
      }}
    >
      {props.busy ? 'Guardando…' : armed ? action.confirmLabel : action.label}
    </button>
  );
}

function SkeletonRows() {
  return (
    <ul className="rows" aria-hidden="true">
      {Array.from({ length: 4 }, (_, i) => (
        <li key={i} className="row is-skeleton">
          <span className="row-main">
            <span className="row-glyph" />
            <span className="row-text">
              <span className="skel skel-title" />
              <span className="skel skel-line short" />
            </span>
          </span>
        </li>
      ))}
    </ul>
  );
}
