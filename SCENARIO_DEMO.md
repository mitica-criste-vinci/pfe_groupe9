# Scénario de démo Kineline

**Le fil conducteur : « Une semaine chez Kineline, jusqu'au lancement du Pilates Reformer ».**

On suit le centre pendant une semaine ordinaire. Un visiteur découvre le site et devient client. Les abonnés vivent leurs cas particuliers. Lucas, l'étudiant, tient l'accueil. Sophie, la gestionnaire, pilote le centre, et la démo se termine sur le lancement en direct de la nouvelle activité : le **Pilates Reformer**.

Chaque étape dit **qui** joue, **ce qu'il faut faire** et **ce que le client doit voir**. Dans la colonne de droite, les phrases à dire pour garder le public avec nous.

Durée : environ 45 minutes. Les actes sont indépendants : on peut en sauter un si le temps manque, sauf l'acte 6 qui conclut.

---

## 0. Préparer la démo (le matin même)

1. Lancer toute l'application :
   ```bash
   docker compose up -d --build
   ```
2. Charger les données de démo :
   ```bash
   docker compose run --rm api --seed-demo
   ```
   - Toutes les dates sont calculées à partir d'aujourd'hui : **lancer la commande le jour de la démo**.
   - La commande peut être relancée autant de fois que nécessaire : elle remet la démo à zéro (voir la section 8).
   - Seuls les comptes en `@demo.kineline.be` et leurs données sont touchés.
3. Ouvrir :
   - le site : http://localhost:4200
   - les e-mails envoyés par l'application (Mailpit) : http://localhost:8025
4. **Un onglet par personnage.** La connexion est gardée par onglet : on peut avoir Sophie dans un onglet, Lucas dans un autre et un client dans un troisième, sans se déconnecter. Préparer à l'avance : Sophie, Lucas, Marie, Kevin. Attention : un lien ouvert dans un **nouvel** onglet n'est pas connecté.
5. Éviter un **dimanche** : il n'y a pas de cours, donc pas de présences à prendre.

**Mot de passe de tous les comptes : `KinelineDemo2027`**

---

## Les personnages

| Compte (`…@demo.kineline.be`) | Rôle | Ce qu'il permet de montrer |
|---|---|---|
| `gestion@` · **Sophie Martin** | Gestionnaire | Tout le pilotage : séances, catalogue, clients, statistiques, prolongations, fermetures |
| `etudiant@` · **Lucas Dubois** | Étudiant | L'accueil : caisse, inscription d'un client à une séance, présences |
| `marie.lambert@` | Cliente | Peut acheter **la suite de son abonnement à l'avance** ; rejoint une **liste d'attente** |
| `jean.peeters@` | Client | A **déjà** un abonnement anticipé, qui prendra le relais |
| `claire.dumont@` | Cliente | Historique varié : absence, annulation tardive, **séance annulée faute de participants** |
| `thomas.leroy@` | Client | **Inactif** : abonnement expiré avec 3 séances perdues, plus venu depuis 3 mois |
| `nadia.benali@` | Cliente | Prolongation acceptée (certificat médical) + **nouvelle demande en attente** |
| `kevin.janssens@` | Client | **Sans abonnement** : paie chaque séance en ligne, à l'unité (17 €) |
| `emma.claes@` | Cliente | Une séance déjà **annulée par Kinéline** (crédit rendu, +7 jours) |
| `antoine.collard@` | Client | **Formule combinée** Aquagym + Aquapower (5 + 5) |

Il y a aussi :
- 22 clients « figurants », pour remplir le planning, la caisse et les statistiques ;
- **Paul Renard**, un invité sans compte qui a réservé pour 2 personnes samedi à 9h45, à payer sur place ;
- **Pilates Reformer**, une activité **fermée** et en préparation : formule et horaires prêts, lancement dans 3 semaines, page de présentation en **brouillon**.

Les séances des 3 prochains jours ont toutes au moins 8 inscrits : le contrôle automatique « participants insuffisants » n'annulera rien pendant la démo.

---

## Acte 1 — Un visiteur découvre Kineline (5 min)

*Personne n'est connecté.*

| Faire | Ce qu'on voit / ce qu'on dit |
|---|---|
| Ouvrir l'**accueil**. | Les activités du centre et leurs accroches. « Tout est géré par Kineline lui-même : textes, tarifs, horaires. » |
| Menu **Activités ▾ → Aquabike**. | La page de présentation de l'activité. |
| **Calendrier des séances**. | Le planning de la semaine, avec les places restantes. Samedi **10h30 Aquabike : complet (16/16)**. Les séances qui commencent dans moins de 30 minutes affichent « Délai de réservation dépassé ». |
| **Abonnements**. | Toutes les formules et leurs tarifs, dont les **combinés**. Pas de formule « 1 séance » : la séance à l'unité se paie au moment de réserver. |
| Cliquer une séance → **Réserver** sans être connecté. | Un visiteur peut réserver sans compte (prénom, nom, e-mail), à payer en espèces à l'accueil. « C'est ce qu'a fait Paul Renard, on le retrouvera côté gestion. » Ne pas valider. |

## Acte 2 — Léa devient cliente (5 min)

*Une nouvelle cliente s'inscrit en direct.*

| Faire | Ce qu'on voit / ce qu'on dit |
|---|---|
| **Créer un compte** : Léa Collin, e-mail **`lea.collin@demo.kineline.be`**. | Utiliser une adresse en `@demo.kineline.be` : la remise à zéro la supprimera. |
| Calendrier → une séance dans quelques jours → **Réserver**. | Léa n'a pas d'abonnement : l'option **« Payer ma séance à l'unité · 17,00 € »** apparaît, avec l'encadré **« Non remboursable »**. Lien « Un abonnement revient moins cher ». |
| Ajouter 1 invité. | Le total passe à **34,00 €** ; la place de l'invité est aussi non remboursable si elle annule. |
| **Réserver et payer** → page de paiement → payer. | Paiement simulé. La note rappelle : remboursé seulement si Kinéline annule le cours. La place est gardée pendant le paiement. |
| Mailpit (http://localhost:8025). | L'e-mail de confirmation du paiement. |
| **Mes réservations** → **Annuler** sur la séance. | La fenêtre en rouge : « … les 34 € payés sont perdus si vous annulez ». Bouton **« Annuler sans remboursement »**. Cliquer **« Garder ma réservation »**. |

## Acte 3 — La vie des abonnés (10 min)

### Marie : acheter la suite à l'avance
- **Situation :** Aquabike 10 séances / 6 semaines, il reste 12 jours. 6 séances faites, 2 réservées, 2 libres.
- **Mes abonnements :** les pastilles « Faite / Réservée / Libre ». Moins de 14 jours restants : bouton **« Renouveler à l'avance → »**.
- **Abonnements :** le message « Vous pouvez déjà acheter la suite de votre abonnement en cours : elle commencera juste après ». L'acheter en ligne : il apparaît avec l'étiquette **« Anticipé »**.
- **Garder l'onglet de Marie :** elle revient à l'acte 5.

### Jean : la suite est déjà achetée
- Son abonnement actuel est entièrement utilisé ou réservé. Le suivant, acheté hier à l'accueil, est **« Anticipé »** : il commence juste après la dernière séance de l'ancien.

### Antoine : une formule combinée
- **Mes abonnements :** une seule carte **« Aquagym + Aquapower »**, badge **« Combiné »**. Le détail par activité : Aquagym 1 libre sur 5, Aquapower 1 libre sur 5.
- Deux boutons : **« Réserver une séance Aquagym → »** et **« Réserver une séance Aquapower → »**.

### Claire : les règles d'annulation
- **Mes réservations → Passées :** une absence (séance comptée), une annulation dans les délais (crédit rendu), une annulation **tardive** (crédit perdu).
- Le **jeudi 10h45 d'il y a deux semaines** : la séance a été **annulée automatiquement**, motif « Nombre de participants insuffisant (1 inscrit) ». Crédit rendu, abonnement prolongé d'une semaine, notification (🔔).
- **En direct :** **Annuler** une séance à venir. Avant la limite (la veille à 18h pour un cours du matin), le crédit est rendu ; après, l'avertissement rouge dit que la séance sera décomptée.

### Kevin : sans abonnement
- **Mes réservations :** chaque séance indique « Séance payée à l'unité : non remboursable si vous annulez ».
- **Annuler** la séance de vendredi : la fenêtre « non remboursable ». Ne pas confirmer : Kevin revient à l'acte 5.

### Nadia : demander une prolongation
- **Mes abonnements :** la prolongation déjà accordée (certificat médical, +14 jours) et une **demande en attente** (déplacement professionnel). Sophie la traitera à l'acte 5.

## Acte 4 — Lucas à l'accueil (8 min)

*Onglet de Lucas (étudiant).*

| Faire | Ce qu'on voit / ce qu'on dit |
|---|---|
| Accueil. | Lucas a ses propres outils : **Séances**, **Caisse**, **Calendrier**. Ni « Mon espace », ni statistiques, ni catalogue : réservés à la gestionnaire. |
| **Caisse** → chercher **Thomas Leroy**. | « Aucun abonnement valide » : son Aquapower a expiré. Il revient après 3 mois. |
| Choisir **Aquapower « 10 séances · 6 semaines » (105 €)**, payer en **espèces**, montant reçu 110 €. | « À rendre au client : 5 € ». **« Encaisser … et activer »** → « Abonnement activé ». |
| Cliquer **« Inscrire à une séance »**. | On arrive sur **Séances**. Choisir le prochain Aquapower → **« Ajouter un participant »** → Thomas. Il est inscrit, son crédit est décompté. |
| **Caisse du jour**. | La vente de Thomas, encaissée par Lucas, avec le total du jour. |
| **Calendrier** → une séance **d'aujourd'hui déjà commencée** → **« Prendre les présences »**. | Les inscrits de la séance : marquer présent / absent. Les présences ne se prennent que le jour même. |

## Acte 5 — Sophie pilote le centre (12 min)

*Onglet de Sophie (gestionnaire).* L'accueil regroupe tous ses outils : Séances, Caisse, Calendrier, Clients, Abonnements clients, Activités, formules & horaires, Demandes de prolongation, Fermetures, Statistiques.

### 5.1 La liste d'attente
1. **Onglet Marie :** calendrier → samedi **10h30 Aquabike** (complet) → **« Rejoindre la liste d'attente »**.
2. **Onglet Sophie :** **Séances** → la séance de samedi 10h30. Les 16 participants, avec leur moyen de paiement. **« Annuler la réservation »** d'un figurant.
3. **Onglet Marie**, une dizaine de secondes plus tard : notification 🔔, Marie a obtenu la place. Elle apparaît dans **Mes réservations**.
- Au passage, dans **Séances**, ouvrir **samedi 9h45** : la réservation de **Paul Renard** (invité, 2 personnes, à payer sur place).

### 5.2 Kinéline annule un cours
1. **Séances** → le prochain **jeudi Aquapower 19h15** → **« Annuler la séance »**, motif « Bassin indisponible ».
2. **Onglet Emma** (`emma.claes@`) : notification « … La séance vous est rendue et votre abonnement est prolongé d'une semaine ».
3. **Onglet Kevin :** notification « … Le montant payé (17,00 €) vous est remboursé ». Dans **Mes abonnements → Historique des paiements**, le paiement est **« Remboursé »**.
4. Mailpit : les e-mails d'annulation.
- À dire : « Abonné → séance rendue + une semaine. Séance payée à l'unité → remboursée. Si c'est le client qui annule, rien n'est remboursé. »

### 5.3 Les demandes de prolongation
- **Demandes de prolongation** : la demande de Nadia. L'accepter : sa date de fin recule. On peut aussi ouvrir l'ancienne demande et son **certificat médical PDF**.

### 5.4 Les clients
- **Clients** → **Thomas Leroy** : coordonnées avec le **téléphone cliquable** (appel direct), lien e-mail, ses abonnements (l'expiré avec 3 séances perdues, le nouveau acheté par Lucas).
- Lien **« Voir ses statistiques »**.

### 5.5 Les statistiques
- **Vue d'ensemble** : fréquentation semaine par semaine, présents / absents, affluence par jour de la semaine, remplissage par activité, revenus par mois, paiements par moyen, clients les plus assidus. Changer la période (30 jours, 90 jours, année…).
- Onglet **« Par client »** → rechercher **Claire Dumont** : taux de présence, d'absence et d'annulation, fréquence, jour et créneau préférés, historique des abonnements.
- Rechercher **Thomas Leroy** : l'alerte « pas venu depuis … » → client à relancer.

### 5.6 Le suivi des abonnements
- **Abonnements clients** : les abonnements en cours, ceux qui expirent bientôt, les anticipés (Jean, Marie).
- Le **journal des modifications** : la prolongation d'Emma (annulation Kinéline), celle de Nadia (certificat), celle de Claire (participants insuffisants).

### 5.7 Une fermeture du centre
- **Fermetures & jours fériés** → nouvelle fermeture d'**un jour dans deux semaines**, motif **exactement « Entretien du bassin »**.
- Les séances de ce jour sont annulées et les inscrits prévenus, avec les mêmes règles qu'en 5.2.
- ⚠️ Garder ce motif : la remise à zéro de la démo retire cette fermeture et rouvre ses séances.

## Acte 6 — Finale : lancement du Pilates Reformer (5 min)

*Onglet de Sophie.*

| Faire | Ce qu'on voit / ce qu'on dit |
|---|---|
| **Activités, formules & horaires** → **Pilates Reformer**. | « Fermée », « Lancement le … », « Page : brouillon non publié », 1 formule, 2 créneaux. « Sophie prépare l'activité tranquillement : les clients ne voient rien. » |
| Déplier → **📝 Page de présentation**. | L'éditeur : titre, accroche, deux colonnes de blocs. Modifier une phrase → **« Enregistrer le brouillon »**. |
| **« Aperçu »**. | La vraie page, avec le bandeau jaune « aperçu » : ce que verront les clients. |
| **« Publier ce brouillon »**. | La page est publiée, mais l'activité reste fermée. |
| Retour au catalogue → interrupteur **« Activité fermée » → « Activité ouverte »**. | Les séances sont créées automatiquement à partir de la date de lancement. |
| **Onglet Marie** → accueil (recharger). | Une carte **« Nouveau »** : Pilates Reformer, à partir du … La **croix ×** la ferme ; elle reviendra à la prochaine connexion. |
| Marie → **Abonnements** → Pilates Reformer. | **« Sortie le … : en prévente, l'abonnement commencera ce jour-là. »** L'acheter : dans **Mes abonnements**, il démarre à la date de lancement. |
| Calendrier. | Les séances du Pilates Reformer apparaissent à partir du lancement : mardi et jeudi 18h30, 8 places. |

**Pour conclure :** « De la page vitrine jusqu'à la caisse, Kineline gère tout lui-même, et tout tourne avec une seule commande : `docker compose up`. »

---

## 7. Aide-mémoire : où montrer chaque règle

| Règle | Où la montrer |
|---|---|
| Réservation fermée 30 min avant le cours | Calendrier : « Délai de réservation dépassé » (acte 1) |
| Annulation gratuite jusqu'à la veille 18h (cours du matin) / 12h le jour même (cours du soir) | Claire, acte 3 |
| Annulation tardive = séance décomptée | Historique de Claire, acte 3 |
| Séance à l'unité non remboursable si le client annule | Léa (acte 2), Kevin (acte 3) |
| Kinéline annule : abonné → séance rendue + 7 jours ; unité → remboursement | Acte 5.2 et 5.7 ; historique d'Emma et de Claire |
| Annulation automatique si 6 inscrits ou moins | Claire (acte 3), journal (5.6) |
| Achat anticipé possible dans les 14 derniers jours | Marie, Jean (acte 3) |
| Formule combinée : crédits par activité | Antoine (acte 3) |
| Liste d'attente et promotion automatique | Acte 5.1 |
| Prolongation sur demande (certificat médical) | Nadia (actes 3 et 5.3) |
| Abonnement expiré : séances perdues ; client inactif à relancer | Thomas (actes 4 et 5.5) ; e-mail de rappel après 60 jours d'absence |
| Présences le jour même uniquement | Lucas, acte 4 |
| Étudiant sans accès à la gestion | Acte 4 |
| Brouillon et aperçu de la page avant publication | Acte 6 |
| Prévente avant le lancement d'une activité | Acte 6 |

## 8. Remettre la démo à zéro

```bash
docker compose run --rm api --seed-demo
```

La commande :
- supprime tous les comptes `@demo.kineline.be` (dont Léa) et leurs réservations, paiements, abonnements et notifications ;
- rouvre les séances annulées pendant la démo (5.2) et retire la fermeture « Entretien du bassin » (5.7) ;
- remet Pilates Reformer **fermé**, page en brouillon, sans séances ;
- recrée tous les personnages, avec des dates calculées à partir d'aujourd'hui.

Les données qui ne sont pas de démo ne sont pas touchées.
