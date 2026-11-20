import { useEffect, useMemo, useRef, useState } from 'react';
import { useLocation, useNavigate, useParams } from 'react-router-dom';
import { ApiError, api } from '../api/apiClient';
import type { EquipmentDetail, EquipmentSummary, ReservationSummary } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { AssetTag, AsyncState, Availability, StaleNotice } from '../components/AsyncState';
import { Glyph, tintClass } from '../components/Glyph';
import { useToast } from '../components/Toast';
import { reserveItem } from '../reserve';
import { TransitionLink, useTransitionNavigate } from '../transitions';
import { useLoad } from '../useLoad';
import { useOnline } from '../useOnline';

type LocationState = { item?: EquipmentSummary; autoReserve?: string } | null;

/** UC-001 pasos 5–7 y UC-002 (reservar). */
export function ItemDetailPage() {
  const { id = '' } = useParams();
  const { me } = useAuth();
  const toast = useToast();
  const location = useLocation();
  const navigate = useNavigate();
  const go = useTransitionNavigate();
  const state = location.state as LocationState;
  const [busy, setBusy] = useState(false);
  const online = useOnline();

  const { data: item, error, loading, reload } = useLoad(() => api.get<EquipmentDetail>(`/api/equipment/${id}`), [id], {
    cacheKey: `equipment/${id}`,
  });
  // Mientras llega el detalle se muestra lo que ya traía la tarjeta del catálogo (sin parpadeo).
  const preview = state?.item?.id === id ? state.item : undefined;
  const shown: (EquipmentSummary & { description?: string }) | undefined = item ?? preview;

  const isStudent = me?.role === 'Student';
  const mine = useLoad(
    () => (isStudent ? api.get<ReservationSummary[]>('/api/reservations/mine') : Promise.resolve([])),
    [isStudent],
  );
  const stale = Boolean(error && item);
  const isMine = useMemo(() => (mine.data ?? []).some((r) => r.isActive && r.equipmentItemId === id), [mine.data, id]);

  async function reserve() {
    if (busy) return;
    setBusy(true);
    try {
      toast(await reserveItem(id));
    } finally {
      setBusy(false);
      await Promise.all([reload(), mine.reload()]); // BR-RES-007: mostrar la disponibilidad real del servidor
    }
  }

  // Reserva pendiente de un visitante que acaba de iniciar sesión.
  const handled = useRef(false);
  useEffect(() => {
    if (state?.autoReserve !== id || !isStudent || handled.current) return;
    handled.current = true;
    navigate(location.pathname, { replace: true, state: null });
    void reserve();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [state, isStudent, id]);

  const notFound = error instanceof ApiError && error.type === 'not-found';

  return (
    <section aria-labelledby="item-title" className="detail-page">
      <TransitionLink to="/" className="back-link">
        <svg viewBox="0 0 16 16" aria-hidden="true">
          <path d="M10 3L5 8l5 5" />
        </svg>
        Catálogo
      </TransitionLink>

      {notFound ? (
        <div role="alert" className="state-panel">
          <p>Este item no existe. Puede que el enlace esté mal escrito.</p>
          <TransitionLink to="/" className="btn btn-secondary">
            Ir al catálogo
          </TransitionLink>
        </div>
      ) : (
        <AsyncState loading={loading && !shown} error={item ? null : error} empty={false} emptyText="" onRetry={reload}>
          {shown && (
            <article className="product">
              {stale && <StaleNotice onRetry={reload} />}
              <div className={`product-stage ${tintClass(shown.category)}`}>
                <Glyph category={shown.category} />
              </div>
              <div className="product-info">
                <h1 id="item-title" className="product-title">
                  {shown.name}
                </h1>
                <p className="product-meta">
                  <span>{shown.category}</span>
                  <AssetTag code={shown.assetCode} />
                </p>

                <div className="buybox glass">
                  <p className="buybox-status">
                    <Availability available={shown.available} />
                    {isMine && <span className="avail is-mine">Tu reserva</span>}
                  </p>
                  <p className="buybox-help">
                    {isMine
                      ? 'Ya es tuyo. Pasa por el lending desk para recogerlo.'
                      : shown.available
                        ? 'Libre ahora. Al reservarlo nadie más lo puede apartar.'
                        : 'Alguien lo tiene reservado o prestado en este momento.'}
                  </p>
                  {isStudent && (
                    <button type="button" className="btn btn-primary btn-large" onClick={reserve} disabled={busy || !shown.available || !item || !online}>
                      {busy ? 'Reservando…' : isMine ? 'Reservado' : 'Reservar'}
                    </button>
                  )}
                  {!me && (
                    <button
                      type="button"
                      className="btn btn-primary btn-large"
                      disabled={!shown.available}
                      onClick={() => go('/login', { state: { from: location.pathname, reserve: id } })}
                    >
                      Inicia sesión para reservar
                    </button>
                  )}
                </div>

                <div className="product-desc">
                  {item ? (
                    <p>{item.description}</p>
                  ) : (
                    <>
                      <span className="skel skel-line" />
                      <span className="skel skel-line short" />
                    </>
                  )}
                </div>
              </div>
            </article>
          )}
        </AsyncState>
      )}
    </section>
  );
}
