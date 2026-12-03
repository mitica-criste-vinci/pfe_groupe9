export interface Session {
  id: number;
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
