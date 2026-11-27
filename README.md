# inventory-management-api-dotnet

API de gestion de stock en C# / .NET 11 : produits, entrepôts, mouvements (entrée, sortie, transfert), alerte de stock bas, authentification JWT (rôles `admin` et `lecteur`).

Documentation du projet : [`docs/SPEC.md`](docs/SPEC.md), [`docs/PLAN.md`](docs/PLAN.md), [`docs/TASKS.md`](docs/TASKS.md), [`docs/DECISIONS.md`](docs/DECISIONS.md).

## Méthode de développement
Projet développé avec Claude Code, en développement piloté par spécification : la spec, le plan, les tâches et les décisions sont dans `docs/`, relus et validés par l'auteur.

## Prérequis
- SDK .NET 11 (`dotnet --version` doit commencer par 11)
- Docker (optionnel)

## Installation
```bash
git clone https://github.com/HBerg1/inventory-management-api-dotnet.git && cd inventory-management-api-dotnet
cp .env.example .env   # puis renseigner les valeurs
dotnet restore
```

## Commandes
```bash
dotnet build
dotnet test
dotnet format --verify-no-changes   # sans --verify-no-changes pour corriger
dotnet run --project src/StockApi
docker compose up --build            # API sur http://localhost:8080
```

## Utilisation
L'API **refuse de démarrer** si `JWT_KEY` ou `ADMIN_PASSWORD` gardent la valeur d'exemple (`change-me...`), ou si le mot de passe admin fait moins de 8 caractères. `POST /auth/login` est limité à 5 essais par minute et par IP (429 au-delà, réglable avec `RateLimit__LoginPerMinute`).

Variables d'environnement (voir `.env.example`) : `JWT_KEY` (32 caractères minimum, obligatoire), `ADMIN_USERNAME` et `ADMIN_PASSWORD` (créent le premier admin si la base est vide), `ConnectionStrings__Default`.

```bash
# connexion, puis jeton dans l'en-tête Authorization: Bearer <jeton>
curl -s -X POST localhost:8080/auth/login -H 'content-type: application/json' \
  -d '{"username":"admin","password":"<ADMIN_PASSWORD>"}'
```

| Route | Accès |
|---|---|
| `POST /auth/login`, `GET /health`, `GET /openapi/v1.json`, `GET /swagger` (interface Swagger UI) | public |
| `GET /products`, `/warehouses`, `/movements`, `/stock`, `/alerts/low-stock` | admin et lecteur |
| `POST`, `PUT`, `DELETE` sur `/products`, `/warehouses` ; `POST /movements`, `POST /users` | admin |

Pour essayer l'API dans le navigateur : ouvrir `/swagger`, appeler `POST /auth/login`, puis cliquer sur **Authorize** et coller le jeton.

Listes paginées : `?page=1&pageSize=20` (100 maximum). Erreurs en `ProblemDetails`. Types de mouvement : `in`, `out`, `transfer`.

## Licence
MIT
