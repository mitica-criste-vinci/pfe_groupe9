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
