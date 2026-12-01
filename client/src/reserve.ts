import { UnknownOutcomeError, api, describeError } from './api/apiClient';
import type { ReservationDetail, ReservationSummary } from './api/types';
import type { ToastInput } from './components/Toast';

const toMine = { to: '/my-reservations', label: 'Ver mis reservas' };

/**
 * UC-002: reservar un item. Lo usan el catálogo y el detalle.
 * Si no sabemos si el servidor la guardó (E7.1), no asumimos nada: preguntamos a "Mis reservas".
 */
export async function reserveItem(equipmentItemId: string): Promise<ToastInput> {
  try {
    const r = await api.post<ReservationDetail>('/api/reservations', { equipmentItemId });
    return { kind: 'success', text: `Reservaste ${r.equipmentName}. Recógelo en el lending desk.`, link: toMine };
  } catch (err) {
    if (!(err instanceof UnknownOutcomeError)) {
      return { kind: 'error', text: describeError(err) };
    }
    const mine = await api.get<ReservationSummary[]>('/api/reservations/mine').catch(() => null);
    if (mine === null) {
      return { kind: 'error', text: 'No pudimos confirmar el resultado. Revisa Mis reservas cuando vuelva la conexión.' };
    }
    return mine.some((m) => m.equipmentItemId === equipmentItemId && m.isActive)
      ? { kind: 'success', text: 'La reserva sí quedó hecha.', link: toMine }
      : { kind: 'error', text: 'La reserva no se completó. Inténtalo otra vez.' };
  }
}
