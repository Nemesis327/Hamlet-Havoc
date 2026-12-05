# API comptes — SAE BUT3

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
| GET  | `/api/classement?limite=50` | — | Vue `v_classement` |
| GET  | `/api/catalogue` | — | Vue `v_catalogue_json` (stats des unités et bâtiments) |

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

## Configuration (variables d'environnement)

`Db__Host`, `Db__Port`, `Db__Database`, `Db__Username`, `Db__PasswordFile`,
`Redis__Endpoint`, `Redis__PasswordFile`, `Jwt__SecretFile` (≥ 32 caractères),
`Jwt__AccessMinutes` (15), `Jwt__RefreshDays` (7). En local, `Db__Password`, `Redis__Password`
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

`tests/securite.sh` teste la concurrence et les contournements (blocage, rejeu de jeton, limite nginx).
À lancer sur une pile jetable, jamais en production : il bloque des comptes.
