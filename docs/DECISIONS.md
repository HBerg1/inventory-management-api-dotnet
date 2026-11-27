# DECISIONS

Format : contexte, options (dont « ne rien ajouter »), pour/contre, choix, coût en complexité, condition de révision.
Statut : **validée** = appliquée après accord de l'utilisateur (D1 à D6 validées le 2026-11-25).

## D0 : outillage (validée)
- **Contexte** : ni .NET 11 ni `gh` sur la machine ; apt n'a que `dotnet-sdk-8.0` et `dotnet-sdk-10.0` (Ubuntu 24.04).
- **Options** : (a) paquet apt .NET 10 : hors cible, (b) script officiel `dotnet-install` canal 11.0, (c) Docker uniquement.
- **Choix** : (b), installé dans `~/.dotnet` sans sudo (SDK 11.0.100 vérifié). `gh` 2.105.0 en binaire dans `~/.local/bin`, checksum SHA256 vérifié.
- **Coût** : mises à jour manuelles. **Révision** : si Microsoft publie un paquet apt 11.0.

## D1 : base de données (validée)
- **Contexte** : petite entreprise, volumes faibles, une seule instance de l'API.
- **Options** :
  - **SQLite** : + zéro service supplémentaire, un seul fichier, tests identiques à la prod, écritures sérialisées (R8 simple) ; − une seule instance d'API, pas de scalabilité horizontale, types limités.
  - **PostgreSQL** : + standard de production, concurrence fine, évolutif ; − un conteneur de plus, tests plus lourds (conteneur de test), configuration plus longue.
  - Ne rien ajouter : pas applicable (une base est nécessaire).
- **Choix proposé** : SQLite. **Coût** : faible.
- **Révision** : plusieurs instances d'API, forte charge d'écriture ou besoin de sauvegardes à chaud. Migration EF vers Npgsql, car le code passe par EF.

## D2 : style d'API et structure (validée)
- **Options** :
  - **Minimal APIs + groupes, un seul projet, dossiers par fonctionnalité, services pour la logique** : + peu de cérémonie, lisible ; − moins de conventions que les controllers.
  - **Controllers** : + conventions connues, filtres ; − plus de code et de fichiers pour un petit périmètre.
  - **Couches (Domain/Application/Infrastructure en projets séparés)** : + isolation stricte ; − 3 à 4 projets et du mapping pour ~8 endpoints.
  - Ne rien ajouter : une seule couche « tout dans Program.cs » rendrait les tests difficiles.
- **Choix proposé** : minimal APIs, un projet, dossiers par fonctionnalité.
- **Révision** : l'équipe dépasse quelques développeurs, ou plusieurs applications réutilisent le domaine.

## D3 : documentation OpenAPI (validée)
- **Contexte** : ASP.NET Core 11 génère OpenAPI 3.2 par défaut (changement cassant).
- **Options** :
  - **Générateur intégré seul, JSON sur `/openapi/v1.json`** : + aucune dépendance tierce, 3.2 natif ; − pas d'interface de test intégrée.
  - Intégré + Scalar ou Swagger UI : + interface pour essayer l'API ; − dépendance dont la compatibilité 3.2 est à vérifier.
  - Swashbuckle : − hors du chemin officiel, risque de compatibilité 3.2.
- **Choix proposé** : intégré seul. **Coût** : nul. **Révision** : besoin d'une interface interactive, à vérifier alors qu'elle accepte OpenAPI 3.2.

## D4 : parallélisation et subagents (validée)
- **Options** : (a) séquentiel, un seul agent, une fenêtre tmux (b) worktree parallèle pour l'auth (T08) pendant T06 et T07.
- **Pour (b)** : gain de temps sur une tâche. **Contre (b)** : conflits sur `Program.cs` et les routes, coordination, tokens, worktree à nettoyer.
- **Choix proposé** : (a). Aucun subagent. **Révision** : si une tâche indépendante et grosse apparaît (ex. import CSV).

## D5 : concepts IA (validée)
| Concept | Verdict | Raison |
|---|---|---|
| Spec-driven (SPEC, PLAN, TASKS) | **retenu** | demandé, peu coûteux, évite les dérives |
| `CLAUDE.md` | **retenu** | court, évite de répéter commandes et conventions |
| Hook `dotnet format` après édition | **non retenu** | la CI et la vérification après chaque tâche suffisent ; un hook ralentit chaque édition |
| Skills | **non retenu** | aucune procédure répétitive à empaqueter |
| Subagents / équipes | **non retenu** | voir D4 |
| Composant d'IA dans le produit | **non** | hors besoin |

## D6 : authentification (validée)
- **Options** : (a) utilisateurs en base, `PasswordHasher`, JWT HS256, admin initial via variables d'environnement ; (b) ASP.NET Core Identity complet ; (c) utilisateurs figés en configuration.
- **Choix proposé** : (a). (b) apporte tables, e-mails, verrouillage dont on n'a pas besoin ; (c) empêche de créer des utilisateurs sans redéployer.
- **Révision** : besoin de SSO, de refresh token ou de réinitialisation de mot de passe.

## D7 : versions des paquets NuGet (appliquée)
- **Contexte** : cible .NET 11 ; il fallait vérifier la compatibilité des dépendances.
- **Options** : (a) dernière version stable de chaque paquet, (b) repli sur .NET 10 si incompatible.
- **Constat (commandes réelles)** : `Microsoft.EntityFrameworkCore.Sqlite`, `.Design`, `Microsoft.AspNetCore.Authentication.JwtBearer` et `Microsoft.AspNetCore.OpenApi` existent en **11.0.0** et fonctionnent. Aucun repli. `dotnet-ef` 11.0.0 installé en outil global (`~/.dotnet/tools`) pour créer les migrations. Il n'est pas nécessaire à l'exécution.
- **Choix** : (a). **Révision** : à chaque `dotnet list package --outdated`.

## D8 : écritures de stock par UPDATE conditionnel (appliquée, précise D1)
- **Contexte** : R1 et R8 (jamais négatif, même en concurrence) avec SQLite.
- **Options** : (a) lire le stock puis écrire dans une transaction, (b) `UPDATE ... WHERE Quantity >= @q` atomique et upsert SQL, (c) jeton de concurrence optimiste EF avec nouvelle tentative.
- **Pour/contre** : (a) simple à lire, mais lecture puis écriture = risque de verrou ou de course sous SQLite ; (c) ajoute des tentatives à gérer ; (b) un peu de SQL à la main (un seul `INSERT ... ON CONFLICT`), sans fenêtre de course.
- **Choix** : (b), avec la contrainte `CHECK (Quantity >= 0)` comme filet. Prouvé par des tests de concurrence (20 sorties parallèles sur 5 unités : exactement 5 réussissent).
- **Révision** : passage à PostgreSQL (le SQL d'upsert reste valide, à retester).

## D9 : migrations au démarrage (appliquée, précise D1)
- **Options** : (a) `Database.MigrateAsync()` au démarrage, (b) étape ou conteneur de migration séparé, (c) ne rien automatiser.
- **Choix** : (a) : une seule instance, SQLite ; les tests exercent ainsi les vraies migrations. **Révision** : plusieurs instances d'API, où (b) devient nécessaire.

## D10 : clé de type en minuscules, enums en texte (appliquée)
- Les types de mouvement s'écrivent `in`, `out`, `transfer` dans le JSON et dans le filtre `?type=` (insensible à la casse), conformément à la SPEC. Les valeurs numériques sont refusées. Coût : un convertisseur JSON de 1 ligne.

## D11 : construire l'image Docker en CI (appliquée)
- **Contexte** : le premier `docker compose up --build` complet a échoué (`obj/` de la machine recopié dans l'image, faute de `.dockerignore`). La CI ne le voyait pas.
- **Options** : (a) ne rien ajouter, (b) étape `docker build` en CI, (c) pousser l'image sur un registre.
- **Pour/contre** : (a) gratuit mais l'erreur ne se verrait qu'au déploiement ; (b) une ligne, quelques dizaines de secondes ; (c) inutile ici (aucun déploiement).
- **Choix** : (b). Un `.dockerignore` exclut aussi `.env`, `.git`, `bin/` et `obj/`. **Révision** : si le build devient trop lent.

## D12 : ajout de Swagger UI (appliquée, révise D3 à ta demande)
- **Contexte** : D3 écartait l'interface pour éviter une dépendance. Tu as demandé de l'ajouter. Condition posée en D3 : vérifier qu'elle accepte OpenAPI 3.2.
- **Options** : (a) ne rien ajouter (JSON seul), (b) `Swashbuckle.AspNetCore.SwaggerUI` seul, sur le document du générateur intégré, (c) Scalar, (d) Swashbuckle complet (UI + générateur).
- **Pour/contre** : (b) interface connue, un seul paquet, pas de second générateur ; contre : version minimale à respecter (>= 10.1.5 d'après un article tiers, non recoupé) pour lire le 3.2 ; (c) interface moderne mais un autre outil à qualifier ; (d) double le générateur et risque d'incohérence.
- **Choix** : (b), version 11.0.1. Preuves : le bundle servi contient les types de média `version=3.2.0` (test automatique). Rendu dans un navigateur : non vérifié.
- **Coût** : 1 paquet, 3 lignes dans `Program.cs`, interface publique (comme le document OpenAPI). **Révision** : si l'interface ne s'affiche pas en 3.2, passer au document en 3.1 (`OpenApiVersion`) ou à Scalar.

## D13 : refus des secrets d'exemple et limitation des tentatives de login (appliquée, précise D6)
- **Contexte** : la clé d'exemple de `.env.example` (42 caractères) passait la règle « 32 minimum » ; `/auth/login` acceptait un nombre illimité d'essais.
- **Options** : (a) ne rien ajouter ; (b) refuser au démarrage les valeurs commençant par `change-me` + limiteur de débit intégré (`AddRateLimiter`) par IP ; (c) verrouillage de compte en base + paquet tiers de limitation.
- **Pour/contre** : (a) gratuit mais laisse une clé publique utilisable et la force brute ouverte ; (b) aucun paquet, quelques dizaines de lignes, testé ; contre : la limite est par IP, donc inefficace contre une attaque répartie, et derrière un proxy toutes les requêtes ont l'IP du proxy tant que les en-têtes `X-Forwarded-For` ne sont pas gérés (voir la discussion TLS) ; (c) plus complet mais ajoute état en base, déblocage et dépendance.
- **Choix** : (b). 5 essais par minute et par IP (réglable : `RateLimit__LoginPerMinute`), réponse 429 avec `Retry-After`. Le mot de passe admin initial doit faire 8 caractères au moins et ne pas être la valeur d'exemple. Vérifié aussi sur l'API réelle.
- **Limites** : pas de verrouillage par compte ; une valeur faible mais différente de l'exemple n'est pas détectée pour `JWT_KEY` (seule la longueur est contrôlée). **Révision** : déploiement derrière un proxy (gérer `X-Forwarded-For`), ou besoin de verrouillage par compte.
