# Kineline

Application web Angular avec une API ASP.NET Core et PostgreSQL.

## Prérequis

- Docker Desktop
- .NET SDK 10
- Node.js et npm
- Le fichier `.env` à la racine du dépôt. L’API et EF Core le chargent automatiquement.

## Lancer le projet

### PostgreSQL

Depuis la racine du dépôt :

```bash
docker compose up -d
```

### API

Dans un terminal :

```bash
cd backend/Kineline.Api
dotnet tool restore
dotnet ef database update
dotnet run --urls http://localhost:5080
```

### Frontend

Dans un autre terminal :

```bash
cd frontend/kineline-web
npm install
npm start
```

Ouvrir `http://localhost:4200`. Pour arrêter l’API et le frontend, faire `Ctrl+C` dans leurs terminaux.
