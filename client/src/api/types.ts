// Contrato con el API (docs/week1/01-arquitectura.md §4). Nombres en camelCase como los serializa ASP.NET Core.

export type Role = 'Student' | 'Staff';
export type ReservationStatus = 'Reserved' | 'CheckedOut' | 'Cancelled' | 'Returned';

export interface Me {
  id: string;
  displayName: string;
  role: Role;
}

export interface EquipmentSummary {
  id: string;
  assetCode: string;
  name: string;
  category: string;
  available: boolean;
}

export interface EquipmentDetail extends EquipmentSummary {
  description: string;
}

export interface HistoryEvent {
  eventType: string;
  resultingStatus: ReservationStatus;
  actorDisplayName: string;
  occurredAtUtc: string;
}

export interface ReservationSummary {
  id: string;
  equipmentItemId: string;
  assetCode: string;
  equipmentName: string;
  studentDisplayName: string;
  status: ReservationStatus;
  isActive: boolean;
  createdAtUtc: string;
}

export interface ReservationDetail extends ReservationSummary {
  history: HistoryEvent[];
}

/** FR-ERR-001: tipos estables que devuelve el API. */
export type ProblemType =
  | 'validation'
  | 'unauthenticated'
  | 'forbidden'
  | 'not-found'
  | 'conflict'
  | 'server-error';

export interface Problem {
  type: ProblemType | string;
  title: string;
  status: number;
  detail?: string;
}
