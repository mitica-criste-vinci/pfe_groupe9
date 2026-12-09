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
}

export interface ActivityAdmin { id: number; name: string; isActive: boolean; plans: PlanAdmin[]; }

export interface PlanRequest {
  activityId: number;
  secondaryActivityId?: number | null;
  name: string;
  creditsGranted: number;
  validityDays: number;
  priceCents: number;
  isActive: boolean;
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
