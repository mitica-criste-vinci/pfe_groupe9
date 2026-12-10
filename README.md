# Kineline

Application web Angular avec une API ASP.NET Core et PostgreSQL.

## Prérequis

- Docker Desktop
- .NET SDK 10
- Node.js et npm
- Un fichier `.env` à la racine du dépôt.

## Lancer toute l’application avec Docker

Depuis la racine du dépôt :

```bash
docker compose up -d --build
```

Cette commande construit et démarre PostgreSQL, Mailpit, l’API et le frontend. Ouvrir `http://localhost:4200` (courriels de test : `http://localhost:8025`). L’API applique les migrations au démarrage (`Database__MigrateOnStartup=true`) et lit le fichier `.env` s’il existe ; sans `.env`, une clé JWT de développement est utilisée. Le frontend est servi par nginx, qui relaie `/api` vers l’API. Les ports peuvent être changés avec `WEB_HOST_PORT` et `API_HOST_PORT`.

Pour remplir la base avec les comptes de démonstration :

```bash
docker compose run --rm api --seed-demo
```

Arrêter : `docker compose down` (ajouter `-v` pour effacer aussi la base).

## Lancer le projet en développement

### PostgreSQL

Depuis la racine du dépôt, démarrer seulement la base et Mailpit :

```bash
docker compose up -d postgres mailpit
```

Cette commande démarre aussi Mailpit pour les courriels de test. Consulte-les sur `http://localhost:8025`. L'API envoie les messages à `localhost:1025`; Mailpit les conserve localement et ne les transmet pas aux vraies adresses e-mail.

### API

Dans un terminal :

```bash
cd backend
dotnet tool restore
dotnet ef database update
dotnet run --urls http://localhost:5000
```

### Frontend

Dans un autre terminal :

```bash
cd frontend
npm install
npm start
```

Ouvrir `http://localhost:4200`. Pour arrêter l’API et le frontend, faire `Ctrl+C` dans leurs terminaux.

## Base de données

Le schéma métier est géré par les migrations EF Core dans `backend/Migrations`. Pour appliquer les migrations existantes à la base de données, lance `dotnet ef database update` depuis le dossier `backend`. La commande `dotnet build` compile le projet, mais ne modifie pas la base de données.

La migration du système de courriels ajoute un marqueur nullable au compte pour éviter de répéter un rappel d'inactivité avant qu'une nouvelle présence soit enregistrée. Applique-la avec la même commande `dotnet ef database update`.

### Tester les listes d’attente

Après les migrations, lance la commande depuis la racine du dépôt.

```bash
dotnet run --project backend -- --seed-waitlists
```

La commande affiche le lien de la séance et les cinq comptes clients de test ainsi que le compte gestionnaire `gestion@waitlist.example.test`. Connecte-toi sur `/connexion` avec, par exemple, `chloe@waitlist.example.test` et le mot de passe commun `KinelineDemo2027`. Alice et Ben occupent chacun une place. Chloé attend deux places avec son abonnement, David attend une place en espèces et Emma peut réactiver son inscription. Relancer la commande conserve les changements effectués sur la séance en cours.

## Rôles d’authentification

Au démarrage, l’API initialise les rôles `Client`, `Etudiant` et `Gestionnaire` sans recréer ceux qui existent déjà. Une inscription publique attribue uniquement `Client`. Les réponses d’authentification et `GET /api/auth/me` renvoient les rôles du compte dans `user.roles`.

Le rôle `Etudiant` est préparé dans l’authentification. L’attribution de ce rôle par un gestionnaire et les fonctions de création de profils clients, d’aide aux inscriptions et paiements sur place et de prise des présences restent à développer.

## Paiements (démonstration)

Le prestataire de paiement est simulé (`Payments__Provider=Fake`) : la page `/paiement/{session}` imite une page de paiement en ligne et aucun argent n’est débité. Brancher Stripe revient à ajouter une implémentation de `IPaymentProvider` et un webhook qui appelle `CompleteCheckout`.

Au premier démarrage, l’API insère les activités, les horaires et la grille tarifaire 2027 si ces tables sont vides.

- Client : **Abonnements** pour acheter une formule (au moins 2 séances), puis **Mes abonnements**. Une séance isolée se réserve dans le calendrier et se paie à l’unité.
- Étudiant / gestionnaire : leurs outils sont sur la page d’accueil (les fonctions client leur sont fermées). **Caisse** (`/caisse`) pour encaisser en espèces, par carte ou par QR code. Le gestionnaire voit aussi la **caisse du jour**.

Donner un rôle à un compte existant (depuis la racine du dépôt) :

```bash
docker exec kineline-postgres psql -U kineline -d kineline -c "insert into \"AspNetUserRoles\" select u.\"Id\", r.\"Id\" from \"AspNetUsers\" u, \"AspNetRoles\" r where u.\"Email\" = 'prenom.nom@exemple.be' and r.\"Name\" = 'Etudiant' on conflict do nothing"
```

Pour scanner le QR code avec un vrai téléphone, le téléphone doit pouvoir joindre le PC : définir `Payments__PublicAppUrl=http://<ip-du-pc>:4200` dans `.env`, lancer `npm start -- --host 0.0.0.0` et adapter `frontend/src/app/config/api-url.ts`. Sinon, le bouton **Simuler le téléphone** ouvre la page de paiement sur le PC.
