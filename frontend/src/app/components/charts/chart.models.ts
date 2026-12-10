/**
 * Graphiques maison (sans dépendance) : une série = une couleur fixe, attribuée par rôle,
 * jamais par rang. Palette validée (daltonisme, contraste) : voir CHART_COLORS.
 */
export interface ChartSeries {
  key: string;
  label: string;
  color: string;
  /** Série de référence (ex. capacité) : trait gris pointillé, pas de point. */
  reference?: boolean;
}

export interface ChartPoint {
  /** Libellé court de l'axe horizontal. */
  label: string;
  /** Titre de l'infobulle (par défaut : le libellé). */
  title?: string;
  values: Record<string, number>;
}

/** Couleurs catégorielles validées (ordre fixe) + neutre pour « non encodé » et les références. */
export const CHART_COLORS = {
  blue: '#257de0',
  orange: '#f47230',
  aqua: '#00b894',
  neutral: '#a7b6bb'
} as const;

/** Maximum « rond » de l'axe : 1, 2, 2.5, 5 × 10ⁿ. */
export function niceMax(value: number): number {
  if (value <= 0) return 1;
  const power = 10 ** Math.floor(Math.log10(value));
  const step = [1, 2, 2.5, 5, 10].find(candidate => candidate * power >= value) ?? 10;
  return step * power;
}

export const formatNumber = (value: number) => value.toLocaleString('fr-BE', { maximumFractionDigits: 1 });

/** Index 0 = dimanche, comme DayOfWeek côté API. */
export const WEEKDAY_NAMES = ['Dimanche', 'Lundi', 'Mardi', 'Mercredi', 'Jeudi', 'Vendredi', 'Samedi'];
