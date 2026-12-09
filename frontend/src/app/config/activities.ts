/**
 * Content of an activity's Présentation tab.
 * Each column is a list of blocks rendered in order, so every activity can use its own text and structure.
 */
export interface PresentationBlock {
  kind: 'p' | 'h2' | 'eyebrow' | 'lead' | 'list' | 'quote' | 'divider';
  text?: string;
  items?: readonly string[];
  /** For lists: 'pills' (rounded tags) or 'bullets' (classic list). */
  style?: 'pills' | 'bullets';
}

export interface Presentation {
  /** Page title; defaults to "Découvrir l’<name>". */
  title?: string;
  tagline: readonly string[];
  left: readonly PresentationBlock[];
  right: readonly PresentationBlock[];
}

export const activityPages = [
  {
    slug: 'aquabike', name: 'Aquabike', id: 1,
    summary: 'Du vélo dans l’eau pour travailler l’endurance.',
    presentation: {
      tagline: [
        'Tonifiez votre corps sans douleur, dans la bonne humeur.',
        'Découvrez nos cours d’aquabike à Tubize !'
      ],
      left: [
        { kind: 'p', text: 'Marre des salles de sport classiques ? Essayez l’aquabike à Tubize et transformez votre silhouette dans l’eau. L’aquabike, c’est le sport parfait pour tonifier vos jambes, activer la circulation et brûler des calories — sans impact sur vos articulations.' },
        { kind: 'p', text: 'Chez Kineline, nous proposons des cours d’aquabike à Tubize depuis plus de 10 ans, dans une ambiance dynamique et motivante. Que vous soyez débutant·e ou sportif·ve confirmé·e, nos séances vous font bouger, transpirer et… sourire !' },
        { kind: 'divider' },
        { kind: 'h2', text: 'Pourquoi choisir nos cours d’aquabike à Tubize' },
        { kind: 'p', text: 'Chez Kineline, nous vous proposons des séances dynamiques, accessibles à tous et encadrées par des coachs en forme et motivants. L’aquabike est l’une des disciplines aquatiques les plus efficaces pour retrouver la forme. Ses nombreux avantages séduisent aussi bien les sportifs que les personnes souhaitant reprendre une activité physique en douceur.' }
      ],
      right: [
        { kind: 'eyebrow', text: 'La séance • 45 min' },
        { kind: 'h2', text: 'À quoi ressemble une séance ?' },
        { kind: 'p', text: 'Enfilez votre maillot, plongez dans notre bassin chauffé, installez-vous sur le vélo… et laissez-vous porter par le rythme !' },
        { kind: 'lead', text: 'Chaque séance dure 45 minutes et comprend :' },
        { kind: 'list', style: 'pills', items: ['Échauffement progressif', 'Séquences cardio et renfo musculaire', 'Étirements doux pour finir'] },
        { kind: 'quote', text: 'Vous ressortez revigoré·e, léger·e et fier·e de vous être bougé·e !' }
      ]
    }
  },
  {
    slug: 'aquapower', name: 'Aquapower', id: 3,
    summary: 'Des mouvements dynamiques contre la résistance de l’eau.',
    // Text supplied by Kineline, used word for word.
    presentation: {
      tagline: [
        'Repoussez vos limites dans l’eau.',
        'L’Aquapower, c’est la version dynamique et tonique de l’aquagym !'
      ],
      left: [
        { kind: 'p', text: 'Chez Kineline, à Tubize, les séances d’aquapower de notre espace aquatique sont encadrées par une coach formée aux activités aquatiques et au mouvement, afin de vous permettre de vous dépasser tout en préservant vos articulations.' },
        { kind: 'p', text: 'Résultat : un entraînement complet, alliant cardio, renforcement musculaire et endurance, dans une ambiance motivante et conviviale.' },
        { kind: 'divider' },
        { kind: 'h2', text: 'L\'AQUAPOWER, POUR QUI?' },
        { kind: 'p', text: 'L’Aquapower s’adresse à toutes les personnes souhaitant :' },
        { kind: 'list', style: 'bullets', items: [
          'améliorer leur condition physique,',
          'renforcer leur tonicité musculaire,',
          'perdre du poids de manière douce,',
          'ou compléter une préparation sportive.'
        ] },
        { kind: 'p', text: 'Les séances sont accessibles à tous, quel que soit le niveau, grâce à une intensité modulable selon vos capacités.' }
      ],
      right: [
        { kind: 'h2', text: 'Un entraînement intense… tout en douceur' },
        { kind: 'p', text: 'L’eau offre une résistance naturelle qui sollicite les muscles en profondeur tout en amortissant les chocs.' },
        { kind: 'lead', text: 'Chaque séance d’aquapower combine :' },
        { kind: 'list', style: 'bullets', items: [
          'des exercices de cardio-training pour stimuler le cœur,',
          'du renforcement musculaire ciblé (jambes, abdos, bras, fessiers),',
          'des séquences de gainage et de coordination,',
          'et des moments de récupération active pour favoriser la détente musculaire.'
        ] },
        { kind: 'quote', text: 'Une heure d’aquapower, c’est jusqu’à 600 calories brûlées… sans jamais malmener vos articulations.' }
      ]
    }
  },
  {
    slug: 'aquagym', name: 'Aquagym', id: 2,
    summary: 'De la gymnastique dans l’eau pour mobiliser tout le corps.',
    // Text supplied by Kineline, used word for word.
    presentation: {
      tagline: [
        'Garder la forme tout en douceur.',
        'Un sport adapté aux seniors!'
      ],
      left: [
        { kind: 'p', text: 'Les séances d’Aquagym seniors s’adressent aux personnes de 60 ans et plus. Elles proposent des exercices doux visant l’entretien musculaire général ainsi que l’amélioration de la souplesse.' },
        { kind: 'p', text: 'Dans l’eau, le corps ne supporte qu’environ 30 % de son poids. Cette diminution de la charge facilite les mouvements, réduit les impacts sur les articulations et limite considérablement le risque de blessures.' },
        { kind: 'p', text: 'Il n’est pas nécessaire de savoir nager : les séances se déroulent dans un bassin d’une profondeur de 1m35, chauffé à minimum 30°C.' },
        { kind: 'p', text: 'L’aquagym est idéale pour prévenir des douleurs liées à l’âge tout en restant actif en douceur.' },
        { kind: 'divider' },
        { kind: 'h2', text: 'Bougez en douceur, à votre rythme' },
        { kind: 'p', text: 'L’Aquagym Senior est une activité douce et complète qui permet de renforcer le corps sans douleur, tout en entretenant la mobilité et la vitalité.' },
        { kind: 'p', text: 'Accessible à tous, même sans expérience sportive, nos séances se déroulent dans une ambiance conviviale et bienveillante. Encadrées par une coach certifiée, elles sont adaptées aux capacités de chacun afin de garantir une pratique progressive, confortable et sécurisée.' }
      ],
      right: [
        { kind: 'h2', text: 'Prenez soin de votre corps' },
        { kind: 'p', text: 'Les mouvements sont facilités grâce aux propriétés de l’eau, qui offre à la fois une résistance naturelle et un effet porteur. Ainsi, les impacts sont également réduits.' },
        { kind: 'lead', text: 'Chaque séance d’aquagym senior permet :' },
        { kind: 'list', style: 'bullets', items: [
          'd’entretenir la mobilité articulaire,',
          'de renforcer les muscles en douceur,',
          'd’améliorer la circulation sanguine,',
          'de travailler l’équilibre et la coordination,',
          'de prévenir les chutes et de maintenir l’autonomie.'
        ] },
        { kind: 'quote', text: 'Grâce à une intensité adaptée, chacun progresse à son rythme, sans douleur ni essoufflement.' },
        { kind: 'divider' },
        { kind: 'h2', text: 'Gardez énergie et tonus au quotidien' },
        { kind: 'p', text: 'Les exercices sollicitent l’ensemble du corps en douceur et contribuent à maintenir la souplesse ainsi que la stabilité.' },
        { kind: 'p', text: 'Adaptées au rythme de chacun, les séances permettent de rester actif, d’entretenir sa condition physique et de préserver son énergie au quotidien, en toute sécurité.' }
      ]
    }
  }
] as const;

export type ActivityPage = (typeof activityPages)[number] & {
  photo?: { src: string; alt: string };
};
