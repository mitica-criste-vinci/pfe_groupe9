export const activityPages = [
  {
    slug: 'aquabike', name: 'Aquabike', id: 1,
    summary: 'Du vélo dans l’eau pour travailler l’endurance.',
    description: 'En selle sur un vélo immergé, vous faites tourner les jambes contre la résistance de l’eau. La cadence du pédalage donne son rythme à la séance.'
  },
  {
    slug: 'aquapower', name: 'Aquapower', id: 3,
    summary: 'Des mouvements dynamiques contre la résistance de l’eau.',
    description: 'Vous poussez et ramenez l’eau avec les bras et les jambes. L’amplitude et la vitesse des mouvements font varier l’effort au fil des exercices.'
  },
  {
    slug: 'aquagym', name: 'Aquagym', id: 2,
    summary: 'De la gymnastique dans l’eau pour mobiliser tout le corps.',
    description: 'Debout dans le bassin, vous alternez mouvements des bras, pas et levées de jambes. L’eau accompagne les déplacements pendant les exercices de coordination.'
  }
] as const;

export type ActivityPage = (typeof activityPages)[number] & {
  photo?: { src: string; alt: string };
};
