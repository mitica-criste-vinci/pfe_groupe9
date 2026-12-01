# Kineline

Application web de démonstration pour consulter les cours du Centre Kineline. Le frontend Angular communique avec une API ASP.NET Core.

## Prérequis

Installez :

- **.NET SDK 10**
- **Node.js** compatible avec Angular 22, avec **npm**

Aucune base de données n’est nécessaire pour lancer cette version : les séances de démonstration sont stockées temporairement dans l’API.

## Lancer l’application

Ouvrez deux terminaux dans le dossier du projet.

### 1. Démarrer l’API

Dans le premier terminal :

```bash
cd backend/Kineline.Api
dotnet run --urls http://localhost:5080
```

Laissez ce terminal ouvert. L’API tourne sur `http://localhost:5080`.

Pour vérifier qu’elle fonctionne, ouvrez `http://localhost:5080/api/health` dans un navigateur. Vous devez voir une réponse indiquant que l’API répond.

### 2. Démarrer le frontend

Dans le second terminal, depuis le dossier du projet :

```bash
cd frontend/kineline-web
npm install
npm start
```

Laissez également ce terminal ouvert, puis ouvrez `http://localhost:4200` dans votre navigateur.

## Arrêter l’application

Dans chaque terminal, appuyez sur `Ctrl+C`.

## Routes de l’API

- `GET http://localhost:5080/api/health` : vérifie que l’API est disponible.
- `GET http://localhost:5080/api/courses` : affiche les séances de démonstration au format JSON.

## Dépannage

- **La page ne s’ouvre pas :** vérifiez que le frontend est lancé et utilisez `http://localhost:4200`.
- **Les séances ne s’affichent pas ou l’API est indisponible :** vérifiez que le backend tourne sur `http://localhost:5080`.
- **Une erreur indique que `dotnet` est introuvable :** installez le SDK .NET 10.
- **Une erreur indique que `npm` est introuvable :** installez Node.js et npm.
- **Les dépendances Angular ne sont pas installées :** relancez `npm install` dans `frontend/kineline-web`.

## État actuel

Cette version est un socle de démonstration. Les séances sont définies dans l’API et réinitialisées à son redémarrage. La base de données, les comptes utilisateurs, les réservations et les paiements ne sont pas encore configurés.
