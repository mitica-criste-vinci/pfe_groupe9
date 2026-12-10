import { signal } from '@angular/core';
import { Presentation, activityPresentations } from './activity-presentations';

export type { Presentation, PresentationBlock } from './activity-presentations';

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
  /** Contenu de la page de présentation (voir presentationOf). */
  presentation: Presentation;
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

/**
 * Présentation d'une activité : le texte fourni par Kineline s'il existe (activités historiques),
 * sinon une page construite à partir de l'accroche et de la description saisies par le gestionnaire.
 */
export function presentationOf(activity: { slug: string; summary: string; description: string }): Presentation {
  return activityPresentations[activity.slug] ?? {
    tagline: activity.summary ? [activity.summary] : [],
    left: activity.description
      ? activity.description.split(/\n\s*\n/).map(text => ({ kind: 'p' as const, text: text.trim() })).filter(block => block.text)
      : [],
    right: []
  };
}
