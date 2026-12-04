# Base de données Kineline — version simple

Ce schéma couvre les fonctions principales : comptes, activités, séances, réservations, abonnements, paiements, présences, congés, liste d’attente et notifications.

## DSD classique

Le diagramme visuel classique est dans [DSD_Kineline.svg](DSD_Kineline.svg) (version image : [DSD_Kineline.png](DSD_Kineline.png)). Le fichier source modifiable Graphviz est [DSD_Kineline.dot](DSD_Kineline.dot). Il présente les tables sous forme de blocs, leurs clés `PK` / `FK` et leurs cardinalités.

## Tables

| Table | Champs principaux | Rôle |
|---|---|---|
| `ApplicationUser` | `Id` PK, `Email`, `FirstName`, `LastName`, `BirthDate`, `Address`, `IsActive` | Comptes clients et personnel. Étend `AspNetUsers` d’ASP.NET Identity. Les rôles `Client`, `Etudiant` et `Gestionnaire` restent gérés par Identity. |
| `Activity` | `Id` PK, `Name`, `IsActive` | Types de cours : Aquabike, Aquagym, Aquapower, etc. |
| `Session` | `Id` PK, `ActivityId` FK, `CoachName`, `StartsAtUtc`, `DurationMinutes`, `Capacity`, `Status`, `CancellationReason` | Une séance à une date précise. Le coach est un simple nom dans la séance, sans table séparée. |
| `ClosurePeriod` | `Id` PK, `StartsAtUtc`, `EndsAtUtc`, `Reason` | Périodes de congé ou fermeture du centre. |
| `SubscriptionPlan` | `Id` PK, `ActivityId` FK, `Name`, `CreditsGranted`, `ValidityDays`, `PriceCents`, `IsActive` | Formules proposées par activité. Une formule à la séance peut avoir un crédit. |
| `ClientSubscription` | `Id` PK, `UserId` FK, `SubscriptionPlanId` FK, `PurchasedAtUtc`, `StartsAtUtc`, `ExpiresAtUtc`, `CreditsRemaining`, `Status` | Abonnement acheté par un client et suivi de ses crédits. |
| `Reservation` | `Id` PK, `SessionId` FK, `UserId` FK, `ClientSubscriptionId` FK nullable, `ReservedAtUtc`, `Status`, `CancelledAtUtc`, `CancelledByUserId` FK nullable, `AttendanceStatus`, `AttendanceMarkedByUserId` FK nullable, `AttendanceMarkedAtUtc` nullable | Réservation, annulation et présence. Mettre la présence ici évite une table séparée. |
| `Payment` | `Id` PK, `ReservationId` FK nullable, `ClientSubscriptionId` FK nullable, `AmountCents`, `Method`, `Status`, `PaidAtUtc`, `RecordedByUserId` FK nullable | Paiement en ligne ou en espèces. Un paiement concerne soit une réservation, soit un abonnement. |
| `WaitlistEntry` | `Id` PK, `SessionId` FK, `UserId` FK, `CreatedAtUtc`, `Status` | Inscription simple à la liste d’attente d’une séance. |
| `Notification` | `Id` PK, `UserId` FK, `Title`, `Message`, `CreatedAtUtc`, `ReadAtUtc` nullable | Notification affichée dans l’application. Pas de table de suivi d’envoi séparée. |

## Relations et cardinalités

- Une activité possède plusieurs séances et plusieurs formules : `Activity 1 — 0..N Session` et `Activity 1 — 0..N SubscriptionPlan`.
- Un utilisateur peut effectuer plusieurs réservations : `ApplicationUser 1 — 0..N Reservation`.
- Une séance reçoit plusieurs réservations et entrées de liste d’attente : `Session 1 — 0..N Reservation` et `Session 1 — 0..N WaitlistEntry`.
- Un utilisateur possède plusieurs abonnements ; chaque abonnement correspond à une formule : `ApplicationUser 1 — 0..N ClientSubscription` et `SubscriptionPlan 1 — 0..N ClientSubscription`.
- Une réservation peut utiliser zéro ou un abonnement : `ClientSubscription 0..1 — 0..N Reservation`.
- Une réservation ou un abonnement peut avoir un ou plusieurs paiements (tentatives incluses). Chaque paiement est lié à une seule de ces deux cibles.
- Chaque notification appartient à un seul utilisateur ; un utilisateur peut en recevoir plusieurs.

## Règles à garder

- Les dates/heures d’événements sont stockées en UTC ; les horaires récurrents du centre sont interprétés dans le fuseau `Europe/Brussels`.
- Les montants sont des nombres entiers en centimes (`PriceCents`, `AmountCents`), pas des nombres à virgule.
- `Capacity` doit rester positive et le nombre de réservations confirmées ne peut pas dépasser cette capacité.
- Empêcher les doublons d’un utilisateur pour une même séance et les doublons dans une même liste d’attente.
- L’inscription publique donne uniquement le rôle `Client`. Les rôles `Etudiant` et `Gestionnaire` sont attribués par une personne autorisée.
- Garder les migrations EF Core dans Git. Ne pas mettre `.env` réel ou des secrets dans Git.

## Choix volontairement laissés simples

- Pas de table `Coach` : `CoachName` est dans `Session`.
- Pas de table `Attendance` : les champs de présence sont dans `Reservation`.
- Pas de table `NotificationDelivery` : la première version stocke les notifications dans l’application. L’e-mail pourra être ajouté ensuite.
- Pas de table de justificatifs médicaux ; le besoin et les règles RGPD doivent d’abord être confirmés.
- Pas de génération automatique des séances récurrentes : les séances peuvent être créées à l’avance. Ajouter un modèle de récurrence seulement si nécessaire.
