export const activityPages = [
  { slug: 'aquabike', name: 'Aquabike', id: 1 },
  { slug: 'aquapower', name: 'Aquapower', id: 3 },
  { slug: 'aquagym', name: 'Aquagym', id: 2 }
] as const;

export type ActivityPage = (typeof activityPages)[number];
