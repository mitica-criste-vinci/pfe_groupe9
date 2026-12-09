import type { Presentation } from '../config/activities';
export interface ActivityScheduleDto {
  id: number;
  activityId: number;
  dayOfWeek: number;
  localStartTime: string;
  durationInMinutes: number;
  capacity: number;
  coachName: string | null;
}

export interface ActivityDto {
  id: number;
  name: string;
  slug: string;
  summary: string;
  description: string;
  isActive: boolean;
  /** Lancement (AAAA-MM-JJ) : avant cette date, l'activité est annoncée. */
  startsOn?: string | null;
  /** Page de présentation composée par le gestionnaire ; null : page par défaut. */
  presentation?: Presentation | null;
}

export interface ActivityFullDto {
  id: number;
  name: string;
  slug: string;
  summary: string;
  description: string;
  isActive: boolean;
  schedules: ActivityScheduleDto[];
}
