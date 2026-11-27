# SPEC : inventory-management-api-dotnet

Source de vérité fonctionnelle. Toute évolution passe d'abord par ce fichier.

## 1. But
Une petite entreprise gère ses **produits**, ses **entrepôts** et ses **mouvements de stock** (entrée, sortie, transfert) via une API HTTP, avec une **alerte de stock bas**.

## 2. Utilisateurs
| Rôle | Qui | Droits |
|---|---|---|
| `admin` | gérant, responsable stock | Tout : créer, modifier, supprimer, enregistrer des mouvements, gérer les utilisateurs |
| `lecteur` | comptable, commercial | Lecture seule : produits, entrepôts, stocks, mouvements, alertes |

## 3. Parcours principaux
1. **Connexion** : l'utilisateur envoie identifiant et mot de passe, reçoit un jeton JWT (durée limitée).
2. **Catalogue** : l'admin crée, modifie et supprime des produits (SKU unique, nom, seuil d'alerte) et des entrepôts (code unique, nom).
3. **Réception** : l'admin enregistre une **entrée** de N unités d'un produit dans un entrepôt.
4. **Expédition** : l'admin enregistre une **sortie**. Si le stock de l'entrepôt est insuffisant, la sortie est refusée.
5. **Réorganisation** : l'admin enregistre un **transfert** d'un entrepôt vers un autre. Il est atomique : tout ou rien.
6. **Consultation** : un lecteur ou un admin liste (paginé) produits, entrepôts, mouvements, et voit le stock par produit et par entrepôt.
7. **Alerte** : on peut lister les produits dont le stock total est **inférieur ou égal** à leur seuil.

## 4. Règles métier
- **R1** : le stock d'un produit dans un entrepôt n'est **jamais négatif**. Une sortie ou un transfert qui le rendrait négatif est refusé (HTTP 409, `ProblemDetails`).
- **R2** : quantité d'un mouvement : entier entre 1 et 1 000 000.
- **R3** : un transfert exige deux entrepôts différents. Le stock source est vérifié par R1.
- **R4** : SKU de produit et code d'entrepôt uniques (HTTP 409 en cas de doublon).
- **R5** : un mouvement est **immuable** : pas de modification ni de suppression (l'historique est la trace). Une correction se fait par un mouvement inverse.
- **R6** : un produit ou un entrepôt qui a des mouvements ne peut pas être supprimé (HTTP 409).
- **R7** : seuil d'alerte par produit, entier >= 0. Alerte si stock total (tous entrepôts) <= seuil. Un produit sans aucun stock et de seuil 0 est donc signalé.
- **R8** : deux mouvements simultanés sur le même stock ne peuvent pas contourner R1.

## 5. Endpoints (contrat fonctionnel, détail dans OpenAPI)
| Méthode | Route | Rôle |
|---|---|---|
| POST | `/auth/login` | public |
| POST | `/users` | admin (crée un utilisateur et son rôle) |
| GET, POST | `/products` | lecteur (GET), admin (POST) |
| GET, PUT, DELETE | `/products/{id}` | lecteur (GET), admin (PUT, DELETE) |
| GET, POST | `/warehouses` | idem |
| GET, PUT, DELETE | `/warehouses/{id}` | idem |
| GET | `/stock` | lecteur : stock par produit et entrepôt, filtrable |
| POST | `/movements` | admin : corps `{type: in/out/transfer, productId, warehouseId, toWarehouseId?, quantity}` |
| GET | `/movements` | lecteur : paginé, filtrable (produit, entrepôt, type) |
| GET | `/alerts/low-stock` | lecteur |
| GET | `/health` | public |
| GET | `/openapi/v1.json` | public |

Pagination : `?page=1&pageSize=20` (pageSize max 100). Réponse : `{items, page, pageSize, totalCount}`.
Erreurs : toutes en `ProblemDetails` (400 validation, 401, 403, 404, 409).

## 6. Hors périmètre (volontairement)
Multi-société, lots et numéros de série, prix et valorisation, interface web, import et export, notifications e-mail, refresh token, réinitialisation de mot de passe.

## 7. Critères de réussite
- **C1** : les 3 types de mouvement fonctionnent et R1 à R8 sont couvertes par des tests.
- **C2** : une sortie qui rendrait le stock négatif est refusée, y compris sous requêtes concurrentes (test dédié).
- **C3** : sans jeton : 401. Rôle `lecteur` sur une route admin : 403.
- **C4** : listes paginées avec `totalCount` correct.
- **C5** : le document OpenAPI 3.2 est servi et valide.
- **C6** : `dotnet build`, `dotnet test`, `dotnet format --verify-no-changes` verts en local et en CI ; `docker compose up` démarre l'API.
- **C7** : aucun secret dans le dépôt ; la clé JWT vient d'une variable d'environnement.
