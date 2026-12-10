export enum SessionStatus {
  Scheduled = 'Scheduled',
  Closed = 'Closed',
  Cancelled = 'Cancelled'
}

export interface Session {
  id: number;
  activityName: string;
  coachName: string | null;
  startsAtUtc: string;
  durationMinutes: number;
  capacity: number;
  reservedCount: number;
  status: SessionStatus;
  cancellationReason: string | null;
}

const dateFormatter = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels',
  dateStyle: 'full',
  timeStyle: 'short'
});

type SessionState = Pick<Session, 'status' | 'cancellationReason'>;

export function isCancelled(session: SessionState): boolean {
  return session.status === SessionStatus.Cancelled || session.status === SessionStatus.Closed ||
    session.cancellationReason !== null;
}

export function unavailableSessionLabel(session: SessionState): string | null {
  if (!isCancelled(session)) return null;
  const label = session.status === SessionStatus.Closed ? 'Fermée' : 'Annulée';
  return session.cancellationReason ? `${label} · ${session.cancellationReason}` : label;
}

export function bookingCutoffReached(startsAtUtc: string): boolean {
  return Date.parse(startsAtUtc) <= Date.now() + 30 * 60_000;
}

export function remainingPlaces(session: Session): number {
  return Math.max(0, session.capacity - session.reservedCount);
}

export function sessionDate(startsAtUtc: string): string {
  return dateFormatter.format(new Date(startsAtUtc));
}
