export type AttendanceStatus = 'Present' | 'Absent';

export interface AttendanceParticipant {
  reservationId: number;
  firstName: string;
  lastName: string;
  partySize: number;
  attendanceStatus: AttendanceStatus | null;
  attendanceMarkedAtUtc: string | null;
}

export interface AttendanceSession {
  sessionId: number;
  activityName: string;
  coachName: string | null;
  startsAtUtc: string;
  durationMinutes: number;
  participantCount: number;
  participants: AttendanceParticipant[];
}

export interface SaveAttendanceRequest {
  participants: { reservationId: number; status: AttendanceStatus }[];
}
