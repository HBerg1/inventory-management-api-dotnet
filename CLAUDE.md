# inventory-management-api-dotnet

API de gestion de stock (produits, entrepôts, mouvements) en C# / .NET 11, ASP.NET Core Minimal APIs, EF Core + SQLite, JWT. La spec est dans `docs/SPEC.md` (source de vérité), le plan dans `docs/PLAN.md`, les tâches dans `docs/TASKS.md`, les choix dans `docs/DECISIONS.md`.

## Structure
- `src/StockApi/` : l'API (`Domain/`, `Data/`, `Features/<nom>/`, `Common/`)
- `tests/StockApi.Tests/` : xUnit, tests d'intégration via `WebApplicationFactory`
- `docs/` : spec, plan, tâches, décisions

## Commandes
- Si `dotnet` est introuvable : `export DOTNET_ROOT=$HOME/.dotnet PATH="$PATH:$HOME/.dotnet:$HOME/.local/bin"`
- `dotnet build` / `dotnet test` / `dotnet format --verify-no-changes`
- Lancer : `dotnet run --project src/StockApi` (variables : `JWT_KEY`, `ADMIN_USERNAME`, `ADMIN_PASSWORD`, voir `.env.example`)
- Nouvelle migration : `dotnet ef migrations add <Nom> --project src/StockApi --output-dir Data/Migrations` (outil `dotnet-ef` global, `~/.dotnet/tools` dans le PATH ; migrations appliquées au démarrage)
- Docker : `docker compose up --build` (API sur le port 8080)

## Conventions C#
- Namespaces à portée de fichier, nullable activé.
- `async/await` avec `CancellationToken` partout.
- Injection de dépendances ; DTO en `record`.
- Erreurs en `ProblemDetails`. Aucune logique métier dans les endpoints : elle va dans les services.
- Les tests s'écrivent avec le code.
- Build, tests et format verts avant de passer à la tâche suivante.

## Git
- Branche `main` + branches `feat/...`. Un commit par changement logique.
- Messages courts, à l'impératif (ex : « Ajoute la route des mouvements de stock »).
- Pas de commit ni de push sans demande.

## Interdits
- Aucun secret dans le dépôt (`.env` ignoré, clé JWT via `JWT_KEY`).
- Dépôt privé tant que l'auteur n'a pas validé la publication. Pas de suppression, force push ou `reset --hard` sans confirmation.
- Ne rien ajouter (bibliothèque, couche, outil) sans entrée dans `docs/DECISIONS.md`.
