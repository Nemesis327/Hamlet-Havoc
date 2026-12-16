# API comptes — Hamlet Havoc

ASP.NET Core (.NET 10), derrière le reverse proxy nginx de VM1. Base : schéma de Tarik (`sae_jeu`),
rôle limité `serveur_jeu`. Redis (VM2) : refresh tokens et verrouillage après échecs.

## Routes

| Méthode | Route | Jeton | Rôle |
|---|---|---|---|
| GET  | `/api/health` | — | État de l'API, de PostgreSQL et de Redis |
| POST | `/api/auth/inscription` | — | `{pseudo, email, motDePasse}` → 201 |
| POST | `/api/auth/connexion` | — | `{identifiant, motDePasse}` (pseudo ou email) → jetons |
| POST | `/api/auth/refresh` | — | `{refreshToken}` → nouveaux jetons (l'ancien est invalidé) |
| POST | `/api/auth/deconnexion` | — | `{refreshToken}` → 204 |
| POST | `/api/auth/deconnexion-partout` | oui | Révoque toutes les sessions du joueur |
| GET  | `/api/joueurs/moi` | oui | Profil : id, pseudo, email, mmr, date de création |
| GET  | `/api/joueurs/moi/donnees` | oui | RGPD : toutes les données du joueur en JSON (profil, parties, villages, armées, déploiements, résultats) |
| POST | `/api/joueurs/moi/suppression` | oui | RGPD : `{motDePasse}`, anonymise le compte et révoque ses sessions (204) |
| GET  | `/api/classement?limite=50` | — | Vue `v_classement` |
| GET  | `/api/catalogue` | — | Vue `v_catalogue_json` (stats des unités et bâtiments) |
| — | `/api/admin/…` | admin | Gestion des comptes, voir ci-dessous |

Réponse de connexion :
```json
{ "accessToken": "eyJ...", "tokenType": "Bearer", "expiresIn": 900,
  "refreshToken": "q3X...Zk.Hn7...pA", "joueur": { "id": 1, "pseudo": "Noa", "mmr": 1000 } }
```
Erreurs : `{ "erreur": "code", "message": "texte en français" }`.

## Sécurité

| Mesure | Détail |
|---|---|
| Mots de passe | Argon2id (19 Mio, 2 passes) au format PHC dans `joueur.hash_mdp`, 4 calculs simultanés max |
| Jeton d'accès | JWT HS256, 15 min, claims `sub` (id joueur) et `pseudo` ; le matchmaking utilisera le même secret |
| Refresh token | Opaque, 7 jours, stocké dans Redis (empreinte SHA-256 seulement), rotation à chaque usage |
| Vol de refresh token | Un jeton réutilisé révoque toute sa famille (détection de rejeu) |
| Brute force | nginx : 5 connexions/min par IP ; API : compte bloqué 15 min après 5 échecs, pseudo et email confondus |
| Énumération de comptes | Même réponse et même durée de calcul que le compte existe ou non |
| Base de données | Rôle `serveur_jeu` (pas de DELETE sur `joueur`, catalogue en lecture seule), requêtes paramétrées |
| Conteneur | Utilisateur non root, système de fichiers en lecture seule, aucun port publié |

## Administration des comptes

Page : `https://10.1.136.46/admin/` (fichiers dans `deploy/VM1/nginx/html/admin/`). On s'y connecte avec son compte de jeu.

Les administrateurs sont les ids de joueurs de la variable GitHub `ADMIN_JOUEURS` (ex. `1,4`), transmise par `deploy.yml`.
Elle est vide par défaut : personne n'a accès. Après l'avoir changée, relancer le workflow « Deploy VM1 ».
L'id d'un joueur est visible dans `/api/classement` (`joueurId`).

| Méthode | Route | Rôle |
|---|---|---|
| GET    | `/api/admin/joueurs?recherche=&page=1` | Comptes, 25 par page |
| PUT    | `/api/admin/joueurs/{id}` | `{pseudo, email, mmr}` |
| POST   | `/api/admin/joueurs/{id}/mot-de-passe` | Nouveau mot de passe aléatoire, montré une seule fois ; sessions révoquées |
| POST   | `/api/admin/joueurs/{id}/deconnexion` | Révoque toutes les sessions |
| POST   | `/api/admin/joueurs/{id}/deblocage` | Lève le blocage après 5 échecs |
| DELETE | `/api/admin/joueurs/{id}` | Anonymise le compte (définitif), les parties restent |

- Le droit d'administration n'est donné que par une connexion avec mot de passe, jamais par un refresh token :
  la session gardée par le jeu ne suffit pas. Il dure 15 min, puis il faut se reconnecter.
- Le compte d'un administrateur ne peut être modifié que par lui-même, et ne peut pas être supprimé.
- Un joueur déconnecté ou supprimé garde son jeton d'accès jusqu'à son expiration (15 min au plus).
- Chaque action est écrite dans les journaux de `sae-api` avec l'id de l'administrateur.

## Configuration (variables d'environnement)

`Db__Host`, `Db__Port`, `Db__Database`, `Db__Username`, `Db__PasswordFile`,
`Redis__Endpoint`, `Redis__PasswordFile`, `Jwt__SecretFile` (≥ 32 caractères),
`Jwt__AccessMinutes` (15), `Jwt__RefreshDays` (7), `Admin__Joueurs` (ids des administrateurs). En local, `Db__Password`, `Redis__Password`
et `Jwt__Secret` peuvent remplacer les fichiers.

## Lancer en local (PC de développement)

Avec la base de Tarik (`backend/db`) et un Redis local (`docker run -d -p 6379:6379 redis:7-alpine`) :
```powershell
cd backend/api
$env:Db__Password="change_moi_aussi"; $env:Jwt__Secret="un-secret-de-dev-d-au-moins-32-caracteres"
dotnet run
```

## Tester sur VM1
```bash
bash backend/api/tests/smoke.sh        # 18 vérifications à travers nginx et TLS
```

`tests/admin.sh` teste l'administration, aussi sur une pile jetable.

`tests/securite.sh` teste la concurrence et les contournements (blocage, rejeu de jeton, limite nginx).
À lancer sur une pile jetable, jamais en production : il bloque des comptes.
