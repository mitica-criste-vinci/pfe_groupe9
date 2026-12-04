export interface Session {
  id: number;
<<<<<<< HEAD
  startsAtUtc: string;
  activity: string;
  capacity: number;
  durationInMinutes: number;
  reserved: number;
}

export interface SessionFilters {
  date: string;
  activity: string;
}

export interface Activity {
  code: string;
  name: string;
  capacity: number;
  durationInMinutes: number;
}

export type ActivitySettings = Pick<Activity, 'capacity' | 'durationInMinutes'>;
=======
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

export function isCancelled(session: Session): boolean {
  return ['canceled', 'cancelled'].includes(session.status.toLowerCase()) ||
    session.cancellationReason !== null;
}

export function remainingPlaces(session: Session): number {
  return Math.max(0, session.capacity - session.reservedCount);
}

export function sessionDate(startsAtUtc: string): string {
  return dateFormatter.format(new Date(startsAtUtc));
}
>>>>>>> origin/dev
