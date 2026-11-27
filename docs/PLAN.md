# PLAN : architecture et stack

Les choix marqués **(à valider)** sont argumentés dans `DECISIONS.md` et ne sont appliqués qu'après accord.

## Stack
- .NET SDK 11.0.100, C# 15, ASP.NET Core 11, EF Core 11. xUnit pour les tests.
- Base de données : **SQLite (à valider, D1)**.
- API : **Minimal APIs avec groupes d'endpoints (à valider, D2)**.
- OpenAPI : générateur intégré `Microsoft.AspNetCore.OpenApi`, document 3.2 servi sur `/openapi/v1.json`, **sans interface Swagger UI (à valider, D3)**.
- Authentification : `Microsoft.AspNetCore.Authentication.JwtBearer`, mots de passe hachés avec `PasswordHasher` (ASP.NET Core Identity abstractions uniquement, pas le framework Identity complet).
- Conteneurs : images officielles `mcr.microsoft.com/dotnet/sdk:11.0` et `aspnet:11.0` (tags à vérifier à l'étape B).
- CI : GitHub Actions.

## Structure (D2 : un seul projet API, pas de couches)
```
inventory-management-api-dotnet/
  src/StockApi/
    Program.cs               # composition et configuration
    Domain/                  # entités (Product, Warehouse, StockLevel, Movement, User)
    Data/                    # AppDbContext, configuration EF, migrations
    Features/
      Products/              # endpoints + service + DTO (records)
      Warehouses/
      Movements/             # inclut les règles de stock (StockService)
      Stock/ Alerts/ Auth/
    Common/                  # pagination, ProblemDetails, validation
  tests/StockApi.Tests/      # tests unitaires et d'intégration (WebApplicationFactory)
  docs/  Dockerfile  docker-compose.yml  .github/workflows/ci.yml
```
Règle : les endpoints ne contiennent que du mapping HTTP ; la logique métier est dans les services (`Features/*/…Service.cs`).

## Modèle de données
- `Product(Id, Sku unique, Name, LowStockThreshold)`
- `Warehouse(Id, Code unique, Name)`
- `StockLevel(ProductId, WarehouseId, Quantity)`, clé (ProductId, WarehouseId), `CHECK (Quantity >= 0)`
- `Movement(Id, Type, ProductId, FromWarehouseId?, ToWarehouseId?, Quantity, CreatedAt, CreatedByUserId)`
- `User(Id, Username unique, PasswordHash, Role)`

## Règle « jamais de stock négatif » (R1, R8)
Défense en deux niveaux :
1. `StockService` vérifie le stock dans une **transaction** avant d'écrire.
2. La contrainte `CHECK (Quantity >= 0)` en base est le filet de sécurité. En cas de violation, l'API répond 409.

Avec SQLite, les écritures sont sérialisées, ce qui rend R8 simple. Un test de concurrence le prouve.

## Authentification
- `POST /auth/login` renvoie un JWT (HS256, 60 min) avec le claim de rôle.
- Politiques : `AdminOnly` et `Authenticated` (lecteur ou admin).
- Premier admin créé au démarrage depuis `ADMIN_USERNAME` et `ADMIN_PASSWORD` (variables d'environnement), seulement si la table des utilisateurs est vide.
- Clé : `JWT_KEY` (variable d'environnement, 32 caractères minimum). Refus de démarrer si elle est absente.

## Contraintes
- Aucun secret dans le dépôt (`.env` ignoré, `.env.example` fourni).
- Nullable activé, namespaces à portée de fichier, `CancellationToken` partout, DTO en `record`, erreurs en `ProblemDetails`.
- Aucun secret dans le dépôt ; publication seulement après validation de l'auteur.
- Les migrations EF sont appliquées au démarrage de l'API (une seule instance, SQLite : voir D1).

## Risques à vérifier tôt
- Compatibilité .NET 11 des paquets (EF Core SQLite, JwtBearer, OpenApi) : `dotnet list package --outdated` ; repli justifié dans DECISIONS.md.
- Les clients OpenAPI 3.2 : aucun outil tiers n'est ajouté, donc risque limité.
- Le scope `workflow` manque au token `gh` : `gh auth refresh -s workflow` avant de pousser la CI.
