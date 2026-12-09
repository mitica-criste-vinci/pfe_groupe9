import { signal } from '@angular/core';

/** Activité proposée aux clients, telle que le gestionnaire l'a créée (chargée depuis l'API au démarrage). */
export interface ActivityPage {
  id: number;
  name: string;
  /** Adresse de la page : /activites/{slug}. */
  slug: string;
  summary: string;
  description: string;
  /** Lancement (AAAA-MM-JJ) ; avant cette date, l'activité est annoncée « à partir du … ». */
  startsOn?: string | null;
  photo?: { src: string; alt: string };
}

/**
 * Activités actives, dans l'ordre d'affichage. Vide jusqu'au chargement initial
 * (fait avant le premier affichage, voir main.ts) ; rechargé quand le gestionnaire modifie le catalogue.
 */
export const activityPages = signal<readonly ActivityPage[]>([]);

export function activityById(id: number | null | undefined): ActivityPage | undefined {
  return activityPages().find(activity => activity.id === id);
}

export function activityBySlug(slug: string | null | undefined): ActivityPage | undefined {
  return activityPages().find(activity => activity.slug === slug);
}

/** « l’Aquabike », « d’Aquabike »… mais « Pilates Reformer », « de Pilates Reformer » pour un nom qui ne commence pas par une voyelle. */
export function withArticle(article: 'le' | 'de', name: string): string {
  const vowel = /^[aeiouyhàâäéèêëîïôöùûü]/i.test(name);
  if (article === 'le') return vowel ? `l’${name}` : name;
  return vowel ? `d’${name}` : `de ${name}`;
}
