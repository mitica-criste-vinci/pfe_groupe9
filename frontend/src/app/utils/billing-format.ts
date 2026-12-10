import { HttpErrorResponse } from '@angular/common/http';
import { PaymentMethod, PaymentStatus, Plan } from '../models/billing.models';
import { activityById, activityPages } from '../config/activities';

const euro = new Intl.NumberFormat('fr-BE', { style: 'currency', currency: 'EUR' });
const euroRound = new Intl.NumberFormat('fr-BE', { style: 'currency', currency: 'EUR', maximumFractionDigits: 0 });
const longDate = new Intl.DateTimeFormat('fr-BE', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'Europe/Brussels' });
const dateTime = new Intl.DateTimeFormat('fr-BE', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit', timeZone: 'Europe/Brussels' });

export function money(cents: number | null | undefined): string {
  if (cents == null) return '—';
  return cents % 100 === 0 ? euroRound.format(cents / 100) : euro.format(cents / 100);
}

export function formatDate(iso: string | null | undefined): string {
  return iso ? longDate.format(new Date(iso)) : '—';
}

/** Date (AAAA-MM-JJ) encore à venir, sinon null : lancement d'une activité, mise en vente d'une formule. */
export function futureDate(date: string | null | undefined): string | null {
  const today = new Date().toLocaleDateString('sv-SE', { timeZone: 'Europe/Brussels' });
  return date && date > today ? date : null;
}

export function formatDateTime(iso: string | null | undefined): string {
  return iso ? dateTime.format(new Date(iso)) : '—';
}

export function validityLabel(days: number): string {
  if (days >= 360) return '1 an';
  if (days % 7 === 0) return `${days / 7} semaines`;
  return `${days} jours`;
}

export function daysLeft(iso: string): number {
  return Math.max(0, Math.ceil((new Date(iso).getTime() - Date.now()) / 86_400_000));
}

export const methodLabels: Record<PaymentMethod, string> = {
  Online: 'En ligne',
  QrCode: 'QR code',
  Cash: 'Espèces',
  Card: 'Carte (accueil)'
};

export const statusLabels: Record<PaymentStatus, string> = {
  Pending: 'En attente',
  Paid: 'Payé',
  Failed: 'Refusé',
  Cancelled: 'Annulé',
  Expired: 'Expiré',
  Refunded: 'Remboursé'
};

export function activitySlug(activityId: number): string | undefined {
  return activityPages().find(activity => activity.id === activityId)?.slug;
}

/** Ancre de la section d’un combiné sur la page Abonnements, ex. « combine-aquabike-aquapower ». */
export function comboAnchor(activityId: number, secondaryActivityId: number): string {
  // Même ancre quel que soit l'ordre des deux activités : un combiné A + B est aussi B + A.
  const [first, second] = [activityId, secondaryActivityId].sort((a, b) => a - b);
  return `combine-${activitySlug(first) ?? first}-${activitySlug(second) ?? second}`;
}

export function apiError(error: unknown, fallback = 'Une erreur est survenue. Réessayez dans un instant.'): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) return 'Le serveur ne répond pas. Vérifiez votre connexion.';
    const message = (error.error as { message?: string } | null)?.message;
    if (message) return message;
  }
  return fallback;
}

export const adjustmentReasonLabels: Record<string, string> = {
  KinelineCancellation: 'Séance annulée par Kineline',
  MedicalCertificate: 'Certificat médical',
  Goodwill: 'Geste commercial',
  Correction: 'Correction',
  Other: 'Autre',
  ReservationCancelled: 'Désinscription (crédit rendu)'
};

export const manualReasons = ['KinelineCancellation', 'MedicalCertificate', 'Goodwill', 'Correction', 'Other'] as const;

/**
 * Phrase d'accroche d'un nouveau combiné (formules d'une même paire d'activités),
 * ex. « Regardez notre nouvelle formule : combinez Aquapower et Aquagym… ».
 */
export function comboPitch(plans: Plan[], withLaunch = true): string {
  const cheapest = [...plans].sort((a, b) => a.priceCents - b.priceCents)[0];
  const first = activityById(cheapest.activityId)?.name ?? '';
  const second = activityById(cheapest.secondaryActivityId)?.name ?? '';
  const half = cheapest.creditsGranted / 2;
  let text = `Regardez notre nouvelle formule : combinez ${first} et ${second} avec un seul abonnement, `
    + `par exemple ${half} séance${half > 1 ? 's' : ''} de chaque pour ${money(cheapest.priceCents)}.`;
  const launch = withLaunch ? futureDate(cheapest.startsOn) : null;
  if (launch) text += ` Disponible à partir du ${formatDate(launch)}, déjà en prévente.`;
  return text;
}
