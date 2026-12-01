# Kineline — boilerplate Angular + ASP.NET Core

Petit socle de départ pour le projet PFE : une interface Angular appelle une API ASP.NET Core. **Aucune base de données n’est configurée** ; les séances sont des données de démonstration en mémoire.

## Prérequis

- Git
- .NET 10 SDK
- Node.js 22.22.3+, 24.15.0+ ou 26.x, et npm (versions compatibles Angular 22)

## Lancer le projet

Ouvrez deux terminaux à la racine du dépôt.

### Terminal 1 — API

```bash
cd backend/Kineline.Api
dotnet run --urls http://localhost:5080
```

L’API expose `GET http://localhost:5080/api/health` et `GET http://localhost:5080/api/courses`.

### Terminal 2 — Angular

```bash
cd frontend/kineline-web
npm install
npm start
```

Ouvrez `http://localhost:4200`. L’interface affiche l’état de l’API et les séances de démonstration.

## Structure

```text
backend/Kineline.Api/   API ASP.NET Core (C#)
frontend/kineline-web/  Application Angular
```

## Première mise sur GitHub

1. Sur GitHub, créez un dépôt vide nommé par exemple `kineline-pfe`. Choisissez **Private** pour limiter l’accès au groupe et ne cochez pas l’ajout automatique d’un README ou d’un `.gitignore` (ils sont déjà présents).
2. Dans un terminal, placez-vous dans le dossier du projet puis exécutez :

```bash
git init
git add .
git commit -m "Initialise le boilerplate Kineline"
git branch -M main
git remote add origin https://github.com/VOTRE-NOM/kineline-pfe.git
git push -u origin main
```

Remplacez l’adresse par celle affichée sur la page du dépôt GitHub. Si Git demande votre identité, configurez `git config --global user.name "Votre nom"` et `git config --global user.email "votre@email"`.

## Inviter les membres du groupe

1. Ouvrez le dépôt sur GitHub, puis **Settings → Collaborators** (ou **Collaborators and teams**).
2. Cliquez **Add people**, cherchez chaque membre avec son nom d’utilisateur ou son adresse e-mail GitHub, puis envoyez l’invitation.
3. Chaque membre accepte l’invitation reçue sur GitHub.
4. Ensuite, chacun copie l’URL du dépôt et lance :

```bash
git clone https://github.com/VOTRE-NOM/kineline-pfe.git
cd kineline-pfe
```

## Travailler sans écraser le travail des autres

Pour chaque tâche, créez une branche. Exemple :

```bash
git switch -c feature/planning
# modifiez les fichiers
git add .
git commit -m "Ajoute le planning des séances"
git push -u origin feature/planning
```

Puis, sur GitHub, ouvrez une **Pull request** de `feature/planning` vers `main`. Un autre membre relit et valide avant le **Merge**. Évitez de travailler directement sur `main`.

## Note

L’origine CORS de développement autorisée est `http://localhost:4200`. Si vous changez le port Angular, adaptez la règle dans `Program.cs`. Les données de démonstration seront perdues au redémarrage de l’API.
