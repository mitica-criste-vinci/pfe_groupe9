export interface Session {
  id: number;
  activityName: string;
  coachName: string | null;
  startsAtUtc: string;
  durationMinutes: number;
  capacity: number;
  reservedCount: number;
  status: string;
  cancellationReason: string | null;
}

const dateFormatter = new Intl.DateTimeFormat('fr-BE', {
  timeZone: 'Europe/Brussels',
  dateStyle: 'full',
  timeStyle: 'short'
});

type SessionState = Pick<Session, 'status' | 'cancellationReason'>;

export function isCancelled(session: SessionState): boolean {
  return ['canceled', 'cancelled', 'closed'].includes(session.status.toLowerCase()) ||
    session.cancellationReason !== null;
}

export function unavailableSessionLabel(session: SessionState): string | null {
  if (!isCancelled(session)) return null;
  const label = session.status.toLowerCase() === 'closed' ? 'Fermée' : 'Annulée';
  return session.cancellationReason ? `${label} · ${session.cancellationReason}` : label;
}

export function remainingPlaces(session: Session): number {
  return Math.max(0, session.capacity - session.reservedCount);
}

export function sessionDate(startsAtUtc: string): string {
  return dateFormatter.format(new Date(startsAtUtc));
}
