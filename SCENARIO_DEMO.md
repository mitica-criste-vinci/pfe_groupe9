# Scénario de démo Kineline

## Remplir la base

Arrêter l'API, puis :

```bash
cd backend
dotnet run -- --seed-demo
```

- La commande peut être relancée autant de fois que nécessaire : elle supprime d'abord les données de démo précédentes, puis elle les recrée. Pratique pour remettre la démo à zéro.
- Seuls les comptes en `@demo.kineline.be` et leurs données sont touchés.
- Toutes les dates sont calculées à partir du jour où la commande est lancée. Il faut donc la relancer le matin de la démo.

**Mot de passe de tous les comptes : `KinelineDemo2027`**

## Les personnages

| Compte | Rôle | Situation |
|---|---|---|
| `gestion@demo.kineline.be` | Gestionnaire | Sophie Martin |
| `etudiant@demo.kineline.be` | Étudiant | Lucas Dubois, il prend les présences |
| `marie.lambert@…` | Client | **Peut acheter un abonnement anticipé** |
| `jean.peeters@…` | Client | **A déjà un abonnement anticipé** |
| `claire.dumont@…` | Client | Historique avec absence et annulations |
| `thomas.leroy@…` | Client | Abonnement expiré, client inactif |
| `nadia.benali@…` | Client | Prolongation pour certificat médical, nouvelle demande en attente |
| `kevin.janssens@…` | Client | Pas d'abonnement, paie à la séance |
| `emma.claes@…` | Client | Séance annulée par Kinéline |

Il y a aussi :
- 22 clients « figurants », pour remplir le planning, la caisse et les présences ;
- un invité sans compte, Paul Renard, qui a réservé pour 2 personnes.

## Déroulé proposé

### 1. Marie : acheter un abonnement anticipé

- **Sa situation :** Aquabike 10 séances / 6 semaines. Il lui reste 12 jours, 6 séances sont faites, 2 sont réservées et 2 crédits sont libres.
- **Dans « Mes abonnements » :** les pastilles montrent 6 séances faites (vides), 2 réservées (bleues) et 2 crédits libres (blancs).
- **L'achat :** comme il reste moins de 14 jours, elle peut acheter le prochain abonnement dès maintenant. Elle l'achète en ligne, et il apparaît avec l'étiquette « Anticipé ».
- **À montrer ensuite :** elle ne peut pas réserver sur le nouvel abonnement tant que l'ancien a des crédits libres, sauf pour une séance après la fin de l'ancien.

### 2. Jean : abonnement anticipé déjà en place

- **Sa situation :** son abonnement actuel est entièrement utilisé, avec 8 séances faites et 2 réservées dans les prochains jours. Il a acheté le suivant hier, à l'accueil, par carte.
- **Le nouvel abonnement :** il commence à la date de sa dernière séance réservée sur l'ancien. Une réservation qui tombe plus tard est déjà comptée dessus.
- **À montrer :** côté gestionnaire, dans Abonnements, l'étiquette « Anticipé ».

### 3. Claire : annulations et absence

- **Son historique :** une absence (la séance est comptée), une annulation dans les délais (le crédit est rendu) et une annulation tardive (le crédit est perdu).
- **En direct :** elle a 2 séances à venir (Aquagym, le matin). Si on annule après la veille à 18h, l'avertissement rouge indique que le crédit sera perdu.

### 4. Emma : Kinéline annule une séance

- **Ce qui s'est déjà passé :** il y a environ deux semaines, la séance « Coach malade » a été annulée. Le crédit a été rendu, l'abonnement a été prolongé de 7 jours, et une notification a été envoyée. Le journal de l'abonnement montre la prolongation.
- **En direct :** Emma est inscrite au prochain Aquapower du jeudi à 19h15. Le gestionnaire annule cette séance depuis la liste des séances, avec un motif. Ensuite :
  - le crédit d'Emma revient ;
  - sa date de fin recule d'une semaine ;
  - elle reçoit une notification et un e-mail, visible dans Mailpit sur http://localhost:8025.

### 5. Nadia : prolongations

- **Déjà accordée :** une prolongation de 14 jours pour certificat médical, avec le PDF joint.
- **En attente :** une demande pour un déplacement professionnel. Le gestionnaire l'accepte ou la refuse en direct.

### 6. Accueil et caisse

- **Kevin :** il a une séance à venir avec un paiement en espèces **en attente**, à encaisser à l'accueil.
- **Paul Renard :** cet invité a réservé pour 2 personnes, à payer sur place.
- **Samedi prochain, Aquabike 10h30 :** la séance est **complète** (16/16). On peut montrer qu'on ne peut plus réserver.

### 7. Thomas : client inactif

- **Sa situation :** son abonnement Aquapower a expiré avec 3 séances non utilisées, qui sont perdues. Il n'est pas venu depuis plus de 60 jours, donc il fait partie des clients qui reçoivent le rappel d'inactivité.
- **L'achat :** pour lui, ce sera un achat normal, qui démarre immédiatement.
