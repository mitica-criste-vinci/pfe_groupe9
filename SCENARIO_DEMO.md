# Scénario de démo Kineline

**Le fil conducteur : « Une semaine chez Kineline, jusqu'au lancement du Pilates Reformer ».**

Une nouvelle cliente découvre le site et réserve. Les abonnés vivent leurs cas particuliers. Lucas, l'étudiant, tient l'accueil. Sophie, la gestionnaire, pilote le centre, et la démo se termine sur le lancement en direct de la nouvelle activité : le **Pilates Reformer**.

**Durée : 20 minutes maximum.** Chaque acte a un temps fixé ; si un acte déborde, on coupe ses dernières lignes, jamais le final. Ce qui n'entre pas dans les 20 minutes est rangé dans la section « Si le client pose la question ».

| Acte | Qui | Durée | Cumul |
|---|---|---|---|
| 1. Léa découvre le site et réserve | Visiteuse → cliente | 3 min | 3 min |
| 2. Les abonnés : de l'abonnement actif à l'anticipé | Marie, Jean | 4 min | 7 min |
| 3. L'accueil | Lucas (étudiant) | 3 min | 10 min |
| 4. Le pilotage | Sophie (gestionnaire) | 7 min | 17 min |
| 5. Final : lancement du Pilates Reformer | Sophie, puis Marie | 3 min | **20 min** |

---

## 0. Préparer la démo (le matin même, hors chrono)

1. Lancer toute l'application :
   ```bash
   docker compose up -d --build
   ```
2. Charger les données de démo :
   ```bash
   docker compose run --rm api --seed-demo
   ```
   - Les dates sont calculées à partir d'aujourd'hui : **lancer la commande le jour de la démo, avant 12h30**. Le vendredi, le seul cours est l'Aquabike de 12h30 : c'est sur lui que Lucas prend les présences à l'acte 3. La commande le remplit (8 inscrits) seulement s'il n'a pas encore commencé.
   - Elle peut être relancée autant de fois que nécessaire pour remettre la démo à zéro (voir la dernière section).
3. **Ouvrir un onglet par personnage, déjà connecté**, dans cet ordre :
   - Léa : un onglet **non connecté** sur l'accueil ;
   - Marie, Jean ;
   - Lucas ;
   - Sophie ;
   - Thomas (il n'a rien à faire avant l'acte 4 : on y regarde ses notifications).

   La connexion est gardée par onglet, donc chacun reste connecté. Attention : un lien ouvert dans un **nouvel** onglet n'est pas connecté.
4. Garder Mailpit ouvert (http://localhost:8025) : les e-mails envoyés par l'application y arrivent.
5. Éviter un **dimanche** : il n'y a pas de cours, donc pas de présences à prendre.
6. Faire une répétition chronométrée, puis relancer `--seed-demo` juste avant la démo.

**Mot de passe de tous les comptes : `KinelineDemo2027`**

## Les personnages

| Compte (`…@demo.kineline.be`) | Rôle | Dans la démo |
|---|---|---|
| `gestion@` · **Sophie Martin** | Gestionnaire | Actes 4 et 5 |
| `etudiant@` · **Lucas Dubois** | Étudiant | Acte 3 : caisse, inscription, présences |
| `marie.lambert@` | Cliente | Achat de la suite à l'avance, liste d'attente, venue sans réserver (séance retirée à la main), prévente Pilates |
| `jean.peeters@` | Client | Combiné Aquabike + Aquapower suivi d'un **Aquabike anticipé** ; absence, annulations dans les délais et tardive, séance annulée faute de participants |
| `thomas.leroy@` | Client | Inactif : abonnement expiré, revient à l'accueil ; sa séance est ensuite annulée par Kinéline (séance rendue, +7 jours) |
| `nadia.benali@` | Cliente | Demande de prolongation en attente |

Il y a aussi :
- 22 clients « figurants », pour remplir le planning, la caisse et les statistiques ;
- **Paul Renard**, un invité sans compte.

Le **Pilates Reformer** n'existe pas : Sophie le crée en direct dans l'acte 5.

---

## Acte 1 — Léa découvre le site et réserve (3 min)

*Onglet non connecté.*

| Faire | Ce qu'on voit / ce qu'on dit |
|---|---|
| **Accueil**, puis **Calendrier des séances**. | Les activités et le planning, avec les places restantes. Samedi **10h30 Aquabike : complet**. « Kineline gère lui-même ses textes, ses tarifs et ses horaires. » |
| **Créer un compte** : Léa Collin, **`lea.collin@demo.kineline.be`**. | L'adresse doit être en `@demo.kineline.be` pour que la remise à zéro la supprime. |
| Une séance dans quelques jours → **Réserver**. | Léa n'a pas d'abonnement : l'option **« Payer ma séance à l'unité · 17,00 € »** apparaît, avec l'encadré **« Non remboursable »**. |
| **Réserver et payer** → payer. | Paiement simulé ; la place est gardée pendant le paiement. « Les abonnements, eux, s'achètent en ligne ou à l'accueil. » |
| **Mes réservations** → **Annuler**. | La fenêtre rouge : la séance payée est perdue si elle annule. Cliquer **« Garder ma réservation »**. |

## Acte 2 — Les abonnés : de l'abonnement actif à l'anticipé (4 min)

### Marie peut acheter la suite (20 s)
- **Mes abonnements :** sa carte numérique, avec les pastilles « Faite / Réservée / Libre ». Il lui reste 12 jours : le bouton **« Renouveler à l'avance → »** apparaît.
- À dire : « Un client peut acheter la suite de son abonnement à l'avance, dans ses 14 derniers jours ou quand il ne lui reste que 2 séances. Jean l'a fait : voyons ce qui se passe. »

### Jean : combiné, abonnement anticipé et règles d'annulation (3 min 30)

Un seul compte pour tous les cas particuliers des abonnés.

| Faire | Ce qu'on voit / ce qu'on dit |
|---|---|
| **Mes abonnements**. | Deux cartes côte à côte. **Combiné « Aquabike + Aquapower »** (badge « Combiné », 5 + 5), crédits suivis par activité : **Aquabike 3 comptées + 2 réservées, 0 libre** ; **Aquapower 5 faites**. **Aquabike anticipé** (10 séances · 6 semaines) : « **Commence le** [date de sa 2e séance Aquabike réservée] **(prévu)** », **1 réservée, 9 libres**. |
| *(expliquer)* | « Avec un combiné, chaque activité a ses propres séances. Les réservations sont réparties par date : les 2 premières remplissent la moitié Aquabike du combiné ; la 3e tombe donc sur l'Aquabike acheté à l'avance. Celui-ci ne démarre qu'à la séance qui remplit le combiné : aucune séance n'est perdue, et sa durée ne commence pas à courir trop tôt. » |
| **Mes réservations → Passées**. | Une **absence** (séance comptée), une annulation **dans les délais** (séance rendue), une annulation **tardive** (séance comptée), et un jeudi 18h30 Aquapower **annulé automatiquement : « Nombre de participants insuffisant »** : séance rendue et une semaine en plus. « Trop tard, c'est après la veille à 18h pour un cours du matin, après midi le jour même pour un cours du soir. » |
| **Mes réservations → À venir** → **Annuler** la **2e** séance Aquabike. | « La séance (1 place) sera rendue à votre abonnement. » → **« Annuler la réservation »**. |
| **Mes abonnements**. | Le combiné a toujours **0 libre** en Aquabike : la 3e réservation **est revenue sur le combiné**. L'anticipé repasse à **10 libres**, sa date de début **recule** à celle de la 3e séance, et sa fin recule d'autant. |
| *(dire)* | « Tout se recalcule automatiquement à chaque réservation ou annulation. Une annulation tardive, comme celle qu'on vient de voir, ne fait rien bouger : la séance reste décomptée. » |

## Acte 3 — Lucas à l'accueil (3 min)

*Onglet de Lucas.*

| Faire | Ce qu'on voit / ce qu'on dit |
|---|---|
| Accueil. | Ses outils : **Séances**, **Caisse**, **Calendrier**. Ni statistiques ni catalogue : ils sont réservés à la gestionnaire. |
| **Caisse** → **Thomas Leroy**. | « Aucun abonnement valide » : il ne vient plus depuis 3 mois. |
| Aquapower **« 10 séances · 6 semaines » (105 €)**, **espèces**, montant reçu 110 € → **Encaisser et activer**. | « À rendre au client : 5 € » → « Abonnement activé ». |
| **« Inscrire à une séance »** → la prochaine séance Aquapower **à partir de demain** → **« Ajouter un participant »** → Thomas. | Thomas est inscrit et son crédit est décompté. « Tout se fait au guichet en moins d'une minute. » **Retenir cette séance** : Sophie l'annulera à l'acte 4. |
| **Calendrier** → l'**Aquabike de 12h30 d'aujourd'hui** (le seul cours du vendredi) → **« Prendre les présences »**. | Marquer 2 personnes présentes. Les présences se prennent le jour même. À dire : « Marie est venue à ce cours sans réserver ; il restait de la place (8 / 16), Lucas l'a laissée faire la séance. Sophie la retirera de son abonnement. » |

## Acte 4 — Sophie pilote le centre (7 min)

*Onglet de Sophie.* L'accueil regroupe tous ses outils.

**La liste d'attente (1 min)**
1. **Marie :** samedi **10h30 Aquabike** (complet) → **« Rejoindre la liste d'attente »**.
2. **Sophie :** **Séances** → samedi 10h30 → **« Annuler la réservation »** d'un figurant.
3. **Marie**, environ 10 secondes plus tard : notification 🔔, elle a obtenu la place.

**Marie, venue sans réserver (1 min)**
1. **Sophie :** **Clients** → **Marie Lambert** → abonnement Aquabike → **« Ajuster les séances »**.
2. **« − Retirer »** 1 séance, motif **« Autre »**, commentaire « Venue sans réservation à l'Aquabike de 12h30 » → **« Retirer 1 séance »**. La fenêtre montre le nombre de séances avant et après.
3. **Marie** → Mes abonnements (actualiser) : une séance libre de moins. Le total affiché baisse aussi d'une séance (« … sur 9 ») : un retrait à la main est compté comme une séance en moins, pas comme une séance faite.
- À dire : « Le motif est enregistré dans le journal des modifications : on sait toujours qui a retiré une séance, et pourquoi. » Seule la gestionnaire peut ajuster les séances, pas l'étudiant.

**Kinéline annule un cours (1 min)**
1. **Sophie :** **Séances** → la séance Aquapower où Lucas a inscrit Thomas à l'acte 3 → **« Annuler la séance »**, motif « Bassin indisponible ».
2. **Thomas :** 🔔 « … La séance vous est rendue et votre abonnement est prolongé d'une semaine (jusqu'au …) ».
- À dire : « Tous les inscrits sont prévenus, par notification et par e-mail. Un abonné récupère sa séance et une semaine en plus ; une séance payée à l'unité serait remboursée. Si c'est le client qui annule, rien n'est remboursé. »

**Jours fériés et fermetures (1 min)**
1. **Sophie :** **Fermetures & jours fériés** : les jours fériés belges de l'année sont calculés automatiquement (dont ceux qui bougent, comme le lundi de Pâques), avec l'étiquette « Jour férié légal belge ». Le 25 décembre est dans la liste. Aucune séance n'est créée un jour férié.
2. Ajouter une période : du **24/12** au **24/12**, motif **exactement « Entretien du bassin »** (la remise à zéro la retire) → **« Ajouter la fermeture »**. Message : « 4 séances annulées avec la période de fermeture ». Les inscrits (2 à l'Aquapower de 18h30) sont prévenus, récupèrent leur séance et ont une semaine en plus, comme pour Thomas.
3. **Calendrier** → 24 et 25 décembre : « Centre fermé » avec le motif ; plus de réservation possible.

**La prolongation (30 s)**
- **Demandes de prolongation** → accepter la demande de Nadia : la date de fin de son abonnement recule.

**Les statistiques (2 min)**
- **Statistiques**, vue d'ensemble : fréquentation, présents / absents, affluence par jour, revenus, clients les plus assidus.
- Onglet **« Par client »** → **Jean Peeters** : taux de présence, d'absence et d'annulation, fréquence, créneau préféré.

## Acte 5 — Final : lancement du Pilates Reformer (3 min)

*Onglet de Sophie, puis de Marie.*

| Faire | Ce qu'on voit / ce qu'on dit |
|---|---|
| **Activités, formules & horaires** → **Nouvelle activité** : « Pilates Reformer » (ce nom exact : c'est lui qui déclenche la page préparée), une accroche, une date de lancement dans 3 semaines, une formule (10 séances · 15 semaines · 180 €) et deux créneaux (mardi et jeudi 18h30, 50 min, 8 places). | « Sophie lance une nouvelle activité en une minute, sans développeur. » |
| **📝 Page de présentation**. | Le brouillon est **déjà rédigé** (préparé pour la démo, à dire à l'oral : « pour gagner du temps, la page a été rédigée à l'avance ; Sophie la compose bloc par bloc : titre, accroche, paragraphes, listes, citation »). Changer une phrase pour montrer l'édition → **« Enregistrer le brouillon »**. |
| **« Aperçu »**. | La vraie page, avec le bandeau « aperçu ». Les clients ne voient pas encore le brouillon. |
| **« Publier ce brouillon »**. | La page est en ligne. Les séances seront créées automatiquement à partir du lancement. |
| **Marie** → accueil (recharger). | Une carte **« Nouveau » : Pilates Reformer**, qu'on peut fermer avec la croix ×. |
| **Abonnements** → Pilates Reformer. | **« Sortie le … : en prévente »**. Elle l'achète, et l'abonnement commencera le jour du lancement. |

**Pour conclure :** « De la page vitrine jusqu'à la caisse, Kineline gère tout lui-même, et tout démarre avec une seule commande : `docker compose up`. »

---

## Si le client pose la question (hors chrono)

| Question | Montrer |
|---|---|
| « Un client peut-il venir sans compte ? » | Calendrier → Réserver sans être connecté : le client paie en espèces à l'accueil. Sophie → Séances → samedi 9h45 : **Paul Renard**, 2 personnes. |
| « Et pour une absence médicale ? » | **Nadia** → Mes abonnements : l'ancienne prolongation, avec son certificat médical en PDF. |
| « Où voit-on l'historique d'un abonnement ? » | Sophie → **Abonnements clients** → journal des modifications : prolongations de Nadia, de Jean et de Thomas (après l'acte 4). |
| « Les clients reçoivent-ils des e-mails ? » | Mailpit (http://localhost:8025) : paiement, annulations, rappels. |
| « Peut-on modifier la page après l'avoir publiée ? » | Pilates : modifier une phrase → **« Enregistrer le brouillon »** → Aperçu : les clients gardent l'ancienne version jusqu'à la publication. |

## Aide-mémoire : où chaque règle est montrée

| Règle | Où |
|---|---|
| Séance à l'unité, non remboursable si le client annule | Acte 1 |
| Achat de la suite à l'avance (14 derniers jours ou 2 séances restantes) | Acte 2, Marie |
| Abonnement anticipé : démarre quand l'actif est plein ; une annulation à temps fait revenir la réservation suivante sur l'actif | Acte 2, Jean |
| Formule combinée, crédits par activité | Acte 2, Jean |
| Absence, annulation tardive, annulation automatique si 6 inscrits ou moins | Acte 2, Jean |
| Vente à l'accueil et inscription à une séance | Acte 3 |
| Présences le jour même ; étudiant sans accès à la gestion | Acte 3 |
| Liste d'attente et promotion automatique | Acte 4 |
| Client venu sans réserver : séance retirée à la main, avec motif dans le journal | Acte 4, Marie |
| Kinéline annule : séance rendue + 7 jours (remboursement pour une séance à l'unité, dit à l'oral) | Acte 4, Thomas |
| Jours fériés belges automatiques ; fermeture du centre : séances annulées et inscrits prévenus | Acte 4, Sophie |
| Prolongation sur demande | Acte 4 |
| Statistiques globales et par client ; client à relancer | Acte 4 |
| Création d'une activité, brouillon, aperçu et prévente | Acte 5 |

## Remettre la démo à zéro

```bash
docker compose run --rm api --seed-demo
```

La commande :
- supprime tous les comptes `@demo.kineline.be` (dont Léa) et leurs données ;
- rouvre les séances annulées pendant la démo ;
- retire la fermeture « Entretien du bassin » et rouvre ses séances ;
- supprime les formules combinées créées à la main (le catalogue de départ est gardé) ;
- efface les séances retirées à la main (journal des modifications des comptes de démo) ;
- supprime le Pilates Reformer (avec ses formules, horaires, séances et abonnements), pour pouvoir le recréer ;
- recrée tous les personnages.

Les données qui ne sont pas de démo ne sont pas touchées.
