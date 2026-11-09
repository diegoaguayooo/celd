import { useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { ApiError, UnknownOutcomeError, api, describeError } from '../api/apiClient';
import type { EquipmentDetail, ReservationDetail } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { AsyncState, Feedback } from '../components/AsyncState';
import { useLoad } from '../useLoad';

/** UC-001 pasos 5–7 y UC-002 (reservar). */
export function ItemDetailPage() {
  const { id = '' } = useParams();
  const { me } = useAuth();
  const [busy, setBusy] = useState(false);
  const [feedback, setFeedback] = useState<{ kind: 'success' | 'error' | 'info'; text: string } | null>(null);

  const { data: item, error, loading, reload } = useLoad(() => api.get<EquipmentDetail>(`/api/equipment/${id}`), [id]);

  async function reserve() {
    setBusy(true);
    setFeedback(null);
    try {
      const r = await api.post<ReservationDetail>('/api/reservations', { equipmentItemId: id });
      setFeedback({ kind: 'success', text: `Reservaste ${r.equipmentName}. Puedes verla en Mis reservas.` });
    } catch (err) {
      if (err instanceof UnknownOutcomeError) {
        // UC-002 E7.1: no asumimos nada; revisamos "Mis reservas" para saber si quedó hecha.
        setFeedback({ kind: 'info', text: err.message });
        const mine = await api.get<{ equipmentItemId: string; isActive: boolean }[]>('/api/reservations/mine').catch(() => null);
        const made = mine?.some((m) => m.equipmentItemId === id && m.isActive);
        setFeedback(
          mine === null
            ? { kind: 'error', text: 'No pudimos confirmar el resultado. Revisa Mis reservas cuando vuelva la conexión.' }
            : made
              ? { kind: 'success', text: 'La reserva sí quedó hecha.' }
              : { kind: 'error', text: 'La reserva no se completó.' },
        );
      } else {
        setFeedback({ kind: 'error', text: describeError(err) });
      }
    } finally {
      setBusy(false);
      await reload(); // BR-RES-007: mostrar la disponibilidad real del servidor
    }
  }

  const notFound = error instanceof ApiError && error.type === 'not-found';

  return (
    <section aria-labelledby="item-title">
      <p>
        <Link to="/">← Volver al catálogo</Link>
      </p>
      {notFound ? (
        <p role="alert">Este item no existe.</p>
      ) : (
        <AsyncState loading={loading && !item} error={error} empty={false} emptyText="" onRetry={reload}>
          {item && (
            <article>
              <h1 id="item-title">{item.name}</h1>
              <dl>
                <dt>Código</dt>
                <dd>{item.assetCode}</dd>
                <dt>Categoría</dt>
                <dd>{item.category}</dd>
                <dt>Estado</dt>
                <dd>{item.available ? 'Available' : 'Unavailable'}</dd>
              </dl>
              <p>{item.description}</p>

              {me?.role === 'Student' && (
                <button type="button" onClick={reserve} disabled={busy || !item.available}>
                  {busy ? 'Reservando…' : 'Reservar'}
                </button>
              )}
              {!me && <p>Inicia sesión como estudiante para reservar.</p>}
            </article>
          )}
        </AsyncState>
      )}
      {feedback && <Feedback kind={feedback.kind} text={feedback.text} />}
    </section>
  );
}
