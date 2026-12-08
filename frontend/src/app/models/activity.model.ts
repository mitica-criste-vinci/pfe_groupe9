export interface ActivityScheduleDto {
  id: number;
  activityId: number;
  dayOfWeek: number;
  localStartTime: string;
  durationInMinutes: number;
  capacity: number;
  coachName: string | null;
}

export interface ActivityFullDto {
  id: number;
  name: string;
  isActive: boolean;
  schedules: ActivityScheduleDto[];
}
