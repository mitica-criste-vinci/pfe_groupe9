# Kineline

Application web Angular avec une API ASP.NET Core et PostgreSQL.

## Prérequis

- Docker Desktop
- .NET SDK 10
- Node.js et npm
- Un fichier `.env` à la racine du dépôt.

## Lancer le projet

### PostgreSQL

Depuis la racine du dépôt :

```bash
docker compose up -d
```

### API

Dans un terminal :

```bash
cd backend
dotnet tool restore
dotnet ef database update
dotnet run --urls http://localhost:5080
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

## Rôles d’authentification

Au démarrage, l’API initialise les rôles `Client`, `Etudiant` et `Gestionnaire` sans recréer ceux qui existent déjà. Une inscription publique attribue uniquement `Client`. Les réponses d’authentification et `GET /api/auth/me` renvoient les rôles du compte dans `user.roles`.

Le rôle `Etudiant` est préparé dans l’authentification. L’attribution de ce rôle par un gestionnaire et les fonctions de création de profils clients, d’aide aux inscriptions et paiements sur place et de prise des présences restent à développer.
