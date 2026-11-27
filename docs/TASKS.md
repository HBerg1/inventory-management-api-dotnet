# TASKS

**Statut (2026-11-25)** : toutes les tâches (B1 à B5, T01 à T09, D1 à D3) sont réalisées. Preuves : build, tests et format verts en local, CI verte sur `main`, parcours complet testé dans Docker et dans Swagger UI (voir l'historique git).

**Ajouts hors plan initial** (décisions dans `DECISIONS.md`) : étape `docker build` en CI et `.dockerignore` (D11), interface Swagger UI (D12), tag « Santé » sur `/health` (cosmétique, sans décision associée).

**Réserves** : le `docker compose` a été testé avec le plugin Compose d'Ubuntu, pas celui de Docker Desktop. Pas de test de charge ni de revue de sécurité approfondie.

**Écart par rapport au plan initial** : T08 (authentification) a été faite **avant** T06, car `POST /movements` a besoin de l'identifiant de l'utilisateur connecté (clé étrangère `CreatedByUserId`). Pas de changement de périmètre.

Légende : « Paral. » = parallélisable. Par défaut, tout est **séquentiel** : les tâches sont petites, partagent le même projet et le même `Program.cs` (risque de conflits de fusion supérieur au gain). Chaque tâche : build + tests + format verts avant la suivante. Les tests s'écrivent avec le code.

## Étape B : fondations
| Id | Tâche | Dép. | Paral. | Validation |
|---|---|---|---|---|
| B1 | Dépôt privé GitHub, README, licence MIT, `.gitignore`, `.editorconfig`, `.env.example` | – | non : base de tout | `gh repo view` privé |
| B2 | Solution `StockApi` + projet de tests, endpoint `/health` + test | B1 | non | `dotnet build` et `dotnet test` verts |
| B3 | `CLAUDE.md` court | B2 | non : dépend de la structure réelle | relu |
| B4 | Dockerfile + docker-compose | B2 | non | `docker compose up`, `/health` répond |
| B5 | CI GitHub Actions (restore, build, test, format) | B2 | non | `gh run list` : succès |

## Étape C : exécution
| Id | Tâche | Dép. | Paral. | Validation |
|---|---|---|---|---|
| T01 | Entités + `AppDbContext` + première migration SQLite + contraintes (uniques, CHECK) | B2 | non | test d'intégration : doublon SKU rejeté, CHECK actif |
| T02 | Pagination et `ProblemDetails` communs | B2 | non : utilisés par tout | tests unitaires |
| T03 | CRUD produits (+ R4, R6) | T01, T02 | non : même fichiers de composition | tests : CRUD, 409 doublon, pagination |
| T04 | CRUD entrepôts (+ R4, R6) | T01, T02 | non : même raison | idem |
| T05 | `StockService` : entrée, sortie, transfert, R1 à R3, R5, R8 | T03, T04 | non : cœur métier | tests unitaires + test de concurrence (C2) |
| T06 | Endpoints `/movements` (POST, GET filtrable et paginé) et `/stock` | T05 | non | tests d'intégration |
| T07 | `/alerts/low-stock` (R7) | T05 | non : très petit | test : seuil atteint et non atteint |
| T08 | Authentification JWT, `/auth/login`, `/users`, admin initial, politiques sur toutes les routes | T06 | **à décider** (voir ci-dessous) | tests C3 : 401, 403, 200 |
| T09 | Document OpenAPI 3.2 (`/openapi/v1.json`), schémas de sécurité | T08 | non | test : document servi et parsable, version `3.2.x` |

### Parallélisation de T08
Seule candidate : T08 (auth) en parallèle de T06 et T07 (endpoints), une fois le contrat figé. **Recommandation : non.** T08 touche à toutes les routes (attributs d'autorisation) et à `Program.cs`, donc conflits de fusion certains. Le gain est faible (une tâche), et le coût de coordination dépasse l'économie. Pas de subagent. Voir DECISIONS.md D4.

## Étape D : vérification finale
| Id | Tâche | Dép. | Validation |
|---|---|---|---|
| D1 | build, test, format en local ; push ; CI verte | T09 | sorties réelles montrées |
| D2 | Revue du diff global (secrets, TODO, code mort), README et CLAUDE.md à jour | D1 | checklist |
| D3 | Rapport final (10 lignes max) | D2 | – |
