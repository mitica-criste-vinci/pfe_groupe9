import type { Presentation } from '../config/activities';
export type AdjustmentReason = 'KinelineCancellation' | 'MedicalCertificate' | 'Goodwill' | 'Correction' | 'Other';
export type BoardFilter = 'active' | 'expiring' | 'lastCredit' | 'exhausted' | 'expired' | 'all';

export interface PlanAdmin {
  id: number;
  activityId: number;
  name: string;
  creditsGranted: number;
  validityDays: number;
  priceCents: number;
  isActive: boolean;
  soldCount: number;
  activeCount: number;
  /** Formule combinée : seconde activité (séances partagées moitié-moitié). */
  secondaryActivityId?: number | null;
  /** En vente à partir de cette date (AAAA-MM-JJ) ; null : tout de suite. */
  availableFrom?: string | null;
}

export interface ActivityAdmin {
  id: number;
  name: string;
  isActive: boolean;
  plans: PlanAdmin[];
  slug: string;
  summary: string;
  description: string;
  schedules: ScheduleAdmin[];
  /** Lancement (AAAA-MM-JJ) : avant cette date, l'activité est annoncée et en prévente. */
  startsOn?: string | null;
  /** Page de présentation composée par le gestionnaire ; null : page par défaut. */
  presentation?: Presentation | null;
  /** Brouillon pas encore publié : les clients voient toujours la page publiée. */
  presentationDraft?: Presentation | null;
}

/** Créneau hebdomadaire : dayOfWeek suit JavaScript/.NET (0 = dimanche, 1 = lundi…). */
export interface ScheduleAdmin {
  id: number;
  activityId: number;
  dayOfWeek: number;
  startTime: string;
  durationMinutes: number;
  capacity: number;
  coachName: string | null;
}

export interface ScheduleRequest {
  activityId: number;
  dayOfWeek: number;
  startTime: string;
  durationMinutes: number;
  capacity: number;
  coachName: string | null;
}

export interface ScheduleChange {
  schedule: ScheduleAdmin | null;
  sessionsCreated: number;
  sessionsRemoved: number;
  sessionsKeptWithBookings: number;
  message: string;
}

export interface NewActivityPlan { name: string; creditsGranted: number; validityDays: number; priceCents: number; }

/** Une activité est créée avec au moins une formule et au moins un créneau hebdomadaire. */
export interface CreateActivityRequest {
  name: string;
  summary: string;
  description: string;
  startsOn: string | null;
  plans: NewActivityPlan[];
  schedules: ScheduleRequest[];
}

export const weekDays: { value: number; label: string }[] = [
  { value: 1, label: 'Lundi' }, { value: 2, label: 'Mardi' }, { value: 3, label: 'Mercredi' },
  { value: 4, label: 'Jeudi' }, { value: 5, label: 'Vendredi' }, { value: 6, label: 'Samedi' }, { value: 0, label: 'Dimanche' }
];

export interface PlanRequest {
  activityId: number;
  secondaryActivityId?: number | null;
  name: string;
  creditsGranted: number;
  validityDays: number;
  priceCents: number;
  isActive: boolean;
  availableFrom?: string | null;
}

export interface PlanRemoval { planId: number; outcome: 'Deleted' | 'Archived'; message: string; }

export interface SubscriptionRow {
  id: number;
  userId: string;
  clientName: string;
  clientEmail: string;
  activityId: number;
  activityName: string;
  planName: string;
  creditsRemaining: number;
  creditsTotal: number;
  startsAtUtc: string;
  expiresAtUtc: string;
  state: 'Active' | 'Upcoming' | 'Exhausted' | 'Expired';
  renewed: boolean;
  paidAmountCents: number | null;
  paymentMethod: string | null;
  adjustmentCount: number;
}

export interface SubscriptionCounts { active: number; expiring: number; lastCredit: number; exhausted: number; expired: number; all: number; }

export interface SubscriptionBoard { counts: SubscriptionCounts; items: SubscriptionRow[]; }

export interface Adjustment {
  id: number;
  subscriptionId: number;
  userId: string;
  clientName: string;
  activityName: string;
  planName: string;
  kind: 'Credits' | 'Extension';
  creditsDelta: number;
  daysDelta: number;
  creditsBefore: number;
  creditsAfter: number;
  expiresBeforeUtc: string;
  expiresAfterUtc: string;
  reason: string;
  comment: string | null;
  performedByName: string | null;
  createdAtUtc: string;
}
