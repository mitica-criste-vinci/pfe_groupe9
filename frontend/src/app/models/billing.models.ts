export type PaymentMethod = 'Online' | 'QrCode' | 'Cash' | 'Card';
export type PaymentStatus = 'Pending' | 'Paid' | 'Failed' | 'Cancelled' | 'Expired' | 'Refunded';
export type SubscriptionState = 'Active' | 'Upcoming' | 'Exhausted' | 'Expired';

export interface Plan {
  id: number;
  activityId: number;
  activityName: string;
  name: string;
  creditsGranted: number;
  validityDays: number;
  priceCents: number;
  pricePerSessionCents: number;
  /** Formule combinée (ex. 5 Aquabike + 5 Aquapower) : seconde activité. */
  secondaryActivityId?: number | null;
  /** Prévente : l'activité est lancée à cette date (AAAA-MM-JJ), l'abonnement commencera alors. */
  startsOn?: string | null;
  /** Nouveauté à mettre en avant (créée ou sortie depuis moins de 30 jours, ou sortie à venir). */
  isNew?: boolean;
}

export interface Subscription {
  id: number;
  planId: number;
  planName: string;
  activityId: number;
  activityName: string;
  creditsGranted: number;
  creditsRemaining: number;
  startsAtUtc: string;
  expiresAtUtc: string;
  state: SubscriptionState;
  paidAmountCents: number | null;
  paidAtUtc: string | null;
  paymentMethod: PaymentMethod | null;
  /** Séances passées (ou annulées hors délai). */
  creditsUsed: number;
  /** Séances réservées à venir. */
  creditsReserved: number;
  /** Acheté par anticipation : sa date de début dépend des réservations du précédent. */
  isAnticipated: boolean;
  /** Combiné : seconde activité et séances par activité. */
  secondaryActivityId?: number | null;
  parts?: ActivityCredits[] | null;
}

/** Peut-on acheter une formule de cette activité maintenant ? */
export interface PurchaseAvailability {
  activityId: number;
  canBuy: boolean;
  /** L’achat prolongera l’abonnement en cours. */
  anticipated: boolean;
  availableFromUtc: string | null;
  message: string | null;
  /** Renseigné pour l’achat d’un combiné. */
  secondaryActivityId?: number | null;
}

export interface Payment {
  id: number;
  planName: string | null;
  activityName: string | null;
  amountCents: number;
  method: PaymentMethod;
  status: PaymentStatus;
  createdAtUtc: string;
  paidAtUtc: string | null;
  clientName: string | null;
  recordedByName: string | null;
  failureReason: string | null;
}

export interface ClientSummary { id: string; firstName: string; lastName: string; email: string; }

export interface ClientBillingOverview {
  client: ClientSummary;
  subscriptions: Subscription[];
  payments: Payment[];
  purchase: PurchaseAvailability[];
}

export interface ClientExtensionRequest {
  id: number;
  subscriptionId: number;
  planName: string;
  activityName: string;
  category: 'MedicalCertificate' | 'Other';
  startsOn: string;
  endsOn: string;
  comment: string | null;
  status: 'Pending' | 'Approved' | 'Rejected';
  createdAtUtc: string;
  rejectionReason: string | null;
}

export interface PendingExtensionRequest {
  id: number;
  subscriptionId: number;
  clientUserId: string;
  clientName: string;
  clientEmail: string;
  planName: string;
  activityName: string;
  category: 'MedicalCertificate' | 'Other';
  startsOn: string;
  endsOn: string;
  daysRequested: number;
  comment: string | null;
  certificateFileName: string | null;
  createdAtUtc: string;
  currentExpiresAtUtc: string;
}

export interface DeskClient extends ClientSummary { activeSubscriptions: Subscription[]; }

export interface DeskNewClient { firstName: string; lastName: string; birthDate: string; address: string; email: string; phone: string; }

export type DeskCreateClientRequest = Omit<DeskNewClient, 'phone'> & { phone: string | null };

export interface DeskClientCreated { client: DeskClient; login: string; temporaryPassword: string; }

export interface CheckoutStarted { paymentId: number; sessionId: string; checkoutUrl: string; expiresAtUtc: string; }

export interface CheckoutInfo {
  sessionId: string;
  paymentId: number;
  status: PaymentStatus;
  method: PaymentMethod;
  amountCents: number;
  planName: string;
  activityName: string;
  creditsGranted: number;
  validityDays: number;
  clientDisplayName: string;
  expiresAtUtc: string | null;
  failureReason: string | null;
  /** « Subscription » : achat d’un abonnement ; « Reservation » : paiement des invités d’une réservation. */
  kind: 'Subscription' | 'Reservation' | 'SingleSession';
  sessionStartsAtUtc: string | null;
  sessionDurationMinutes: number | null;
}

export interface PaymentStatusResult {
  paymentId: number;
  status: PaymentStatus;
  method: PaymentMethod;
  amountCents: number;
  paidAtUtc: string | null;
  failureReason: string | null;
  subscription: Subscription | null;
}

export interface DeskSaleRequest { userId: string; planId: number; method: 'Cash' | 'Card'; cashReceivedCents?: number | null; }

export interface DeskSaleResponse { payment: Payment; subscription: Subscription; changeDueCents: number | null; }

export interface SummaryLine { label: string; count: number; totalCents: number; }

export interface DailySummary {
  date: string;
  count: number;
  totalCents: number;
  byMethod: SummaryLine[];
  byStaff: SummaryLine[];
  payments: Payment[];
}

/** Séances d’un combiné pour une de ses activités. */
export interface ActivityCredits {
  activityId: number;
  activityName: string;
  creditsGranted: number;
  creditsUsed: number;
  creditsReserved: number;
  creditsRemaining: number;
}

/** Disponibilité d’achat correspondant à une formule (simple ou combinée). */
export function purchaseForPlan(
  purchase: PurchaseAvailability[] | undefined,
  plan: { activityId: number; secondaryActivityId?: number | null }
): PurchaseAvailability | null {
  return purchase?.find(item => item.activityId === plan.activityId
    && (item.secondaryActivityId ?? null) === (plan.secondaryActivityId ?? null)) ?? null;
}
