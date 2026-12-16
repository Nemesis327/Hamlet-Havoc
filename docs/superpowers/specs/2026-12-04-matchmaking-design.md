# Matchmaking et parties en ligne : design

Date : 2026-12-04. Responsable : Noa (réseau). Statut : validé à l'oral, à relire.

## Intention

Le jeu se joue aujourd'hui en 1v1 sur une seule machine, au tour par tour. Le but est de jouer une partie complète
entre deux PC, trouvée par un matchmaking. Le serveur fait tous les calculs (économie, validation, combat), pour
empêcher la triche.

## Objectifs

- File d'attente, puis partie entre deux joueurs connectés avec leur compte (API existante, jeton JWT).
- Partie en BO5 (premier à 3 manches), règles actuelles.
- Une manche :
  1. **Construction, 60 s**, simultanée. On peut charger un preset de village.
  2. **Armée, 30 s**, simultanée. On peut charger un preset d'armée.
  3. **Attaque, 90 s**, simultanée : chacun attaque le village de l'autre sur son PC. Les troupes se posent pendant
     les 30 premières secondes. À 30 s, celles qui restent sont posées au hasard sur une case autorisée (zone
     interdite à 3 cases des bâtiments).
- Le serveur rejoue chaque attaque : son résultat est le seul qui compte. Le client affiche le sien pendant l'attaque,
  puis le résultat officiel.
- Déconnexion : 30 s pour revenir, sinon abandon.
- Le mode local (même machine) reste disponible dans le menu.

## Hors objectifs

- ~~Parties classées, MMR, classement par niveau~~ : faits en 1.4.0 (voir `backend/matchmaking/README.md`).
- Spectateur, rediffusion, discussion.
- Plusieurs instances du service de matchmaking.

## Anti-objectifs (échec même si ça marche)

- Un client modifié peut changer un résultat, dépenser plus que ce qu'il a, ou poser des troupes interdites.
- Réécrire ou dupliquer le code de combat, d'unités ou de pathfinding des autres membres.
- Dépasser les ressources des VM (4 CPU et 3,9 Go par VM, environ 3 Go libres, pas de VM3).

## Contraintes

- VM1 (10.1.136.46) : nginx (seul port publié, 443), API. VM2 (10.1.136.61) : PostgreSQL et Redis.
- nginx envoie déjà `/ws/` vers `matchmaking:8081` en gardant le chemin (`proxy_pass $mm`), et journalise
  `$request` : aucun jeton dans l'URL.
- TLS avec une CA interne : le client vérifie l'empreinte (PIN) du certificat. Aucun certificat dans le dépôt.
- Le combat est du code Unity : il ne peut être simulé que par Unity.

## Approches étudiées

1. **Service .NET + simulateur Unity sans affichage (retenue).** Le service gère la file, les WebSockets, les
   chronos et le BO5. Une build Unity Linux lancée en `-batchmode -nographics` vérifie les villages, les armées et
   les poses, et simule les attaques avec le code et les prefabs actuels. Un seul processus pour toutes les parties.
2. **Serveur de jeu Unity complet, un processus par partie.** Aucun écart entre l'écran et le résultat, mais il
   faut répliquer chaque unité, revoir `MatchController`, et prévoir environ 300 Mo par partie. Écartée : trop de
   mémoire et trop de changements dans le code des autres.
3. **Faire confiance au résultat envoyé par le client** : contraire à l'anti-triche. **Réécrire le combat en .NET** :
   deux versions du jeu à garder identiques. Écartées.

Choix de l'utilisateur : approche 1, attaques simultanées (idée 2). Le tirage au sort « qui attaque en premier » n'a
plus d'effet et disparaît.

## Mesures (test jetable, éditeur Windows)

Scène réelle, 13 bâtiments, 12 troupes, pas fixe de 1/30 s :

- 41 s de combat simulées en 0,53 s.
- Même entrée, même résultat (badges, %, instant), sauf le premier lancement après le chargement (une image d'écart).
- À fréquence variable (client) : mêmes badges et même %, instant à ±0,4 s. Un combat serré peut donc afficher un
  autre % que le résultat officiel.
- Aucune fuite entre deux simulations (0 combattant restant, mémoire C# stable autour de 45 Mo).
- Build Windows du jeu en `-batchmode -nographics -simulateur` (requêtes HTTP réelles) : une manche (deux attaques
  d'environ 70 s de jeu) calculée en 0,4 s, trois envois identiques donnent le même résultat, pic à 179 Mo.
- Build Linux de la CI (commit `cec0968`) dans l'image `simulateur` (`read_only`, 1 Go, 2 cœurs) : healthcheck vert,
  116 Mo et 2,5 % de CPU au repos, pic à 129 Mo, une manche en 1 s. Trois envois identiques donnent le même
  résultat, identique à celui du build Windows.

## Architecture

```
Client Unity ──WSS /ws/jeu──► nginx ──► matchmaking (.NET, 8081) ──HTTP──► simulateur (Unity Linux, 8082)
            ──HTTPS /api/──►        └─► api (.NET, 8080)
```

Tout tourne sur VM1, dans le réseau Docker `sae-app`. Seul nginx publie un port.

### Service `backend/matchmaking` (.NET 10)

- `GET /ws/jeu` (WebSocket). Premier message obligatoire, sous 5 s :
  `{"type":"auth","jeton":"<JWT d'accès>","version":"<Application.version>"}`. Le jeton est vérifié avec le même
  secret, émetteur et audience que l'API (secret Docker `jwt_secret` partagé). Une version différente de celle du
  simulateur est refusée.
- Une seule session par compte : une nouvelle connexion remplace l'ancienne (c'est ainsi qu'on revient après une
  déconnexion).
- File d'attente en mémoire, premier arrivé premier servi. `shortcut:` une seule instance du service ; passer à une
  file Redis si on en lance plusieurs.
- Machine à états d'une partie : construction → armée → attaque → résultat, chronos tenus par le serveur, BO5,
  manche nulle rejouée, abandon, déconnexion 30 s.
- Garde par joueur : argent, village validé (JSON), producteurs détruits non encore repayés, nourriture de la
  dernière ration et capacité des fermes à ce moment (manche rejouée), victoires.
- Les instants des poses sont ceux de la **réception par le serveur**, jamais ceux annoncés par le client.

### Simulateur (build Linux du jeu, option `-simulateur`)

Même build que le jeu Linux de la CI, lancée en `-batchmode -nographics -simulateur`. Un composant
`SimulationServer` écoute en HTTP sur 8082 (`HttpListener`) et traite les requêtes une par une sur le thread
principal. Chaque requête recharge la scène (remet à zéro `Combattant.All`, `CombatState`, `TrapBuilding.HiddenTeam`).

| Route | Entrée | Sortie |
|---|---|---|
| `GET /version` | | version, argent de départ |
| `POST /village` | argent, village précédent, nouveau village, état de la ration | ok/raison, coût, nourriture de la manche, capacité des fermes, producteurs détruits restants |
| `POST /armee` | nourriture, unités | ok/raison, coût |
| `POST /manche` | pour chaque joueur : village, armée, poses (unité, x, y, t) ; graine | résultat des deux attaques (badges, %, détruits/total, Maison, instant), vainqueur (`RoundScore`), argent de la manche suivante, producteurs détruits |

Règles reprises du code existant :

- **Coût d'un village.** Pour chaque type de bâtiment : `nouveaux = max(0, après − avant)` sont payés plein tarif,
  `vendus = max(0, avant − après)` sont remboursés à 50 %. Le déplacement est gratuit, et acheter puis revendre dans
  la phase rapporte 100 %. C'est le meilleur cas des règles du `PlacementSystem`. La Maison est obligatoire, unique
  et gratuite. Chaque bâtiment doit passer `PlacementSystem.CheckPlacement` (terrain, chevauchement, exclusion,
  limite par joueur). Au plus 200 bâtiments.
- **Armée** : unités connues, coût total ≤ nourriture.
- **Attaque.** La simulation pousse `GameRules` dans un vrai tour d'attaque (sinon `CombatState` et le comptage de
  `GameTimers` restent inactifs). `Time.captureDeltaTime = 1/30` et `Random.InitState(graine)`. Chaque troupe
  apparaît à son instant ; les poses invalides sont ignorées. À 30 s, le reste est posé par `OnlineDeploy` (tirage
  déterministe avec la graine, partagé avec le client). Fin : tout détruit, plus de troupes, ou 90 s.
- **Économie** : `EconomySettings` et la production des prefabs (banques, fermes, versement réduit après
  destruction). Les durées 60 / 30 / 90 s sont fixées par `GameTimers.SetPhaseDurations`, pas par la scène.

### Client Unity (nouvel assembly `Online`)

- Menu : « Jouer en ligne » → connexion (`/api/auth/connexion`) → file d'attente → partie. Le jeu local reste.
- `OnlineClient` : `ClientWebSocket`, messages JSON, reconnexion automatique pendant 30 s.
- `OnlineMatch` pilote les systèmes existants (`PlacementSystem`, `RecruitmentScreen`, `UnitPlacementSystem`,
  `PhaseHud`) à partir des messages du serveur. Le client n'a qu'un village (le sien) et, en attaque, celui de
  l'adversaire.
- Les changements dans le code des autres doivent être des ajouts (par exemple un tour imposé de l'extérieur dans
  `GameRules`, un chrono sans passage automatique dans `GameTimers`). Ils sont listés dans la PR et relus par leur
  auteur.
- Presets : fichiers JSON dans `Application.persistentDataPath/presets` (village : `VillageSerializer` ; armée :
  liste d'unités). Charger un preset de village coûte ce que calcule la règle de coût ci-dessus.
- Les bombes du village adverse sont envoyées au client et restent cachées. Un client modifié pourrait les voir,
  sans changer le résultat (choix de l'utilisateur).

### Protocole (JSON, champ `type`)

Client → serveur : `auth`, `chercher`, `annuler`, `village` {village}, `pret`, `armee` {unites}, `pose`
{unite, x, y}, `fin_attaque`, `abandon`.

Serveur → client : `auth_ok` {joueur}, `erreur` {code, message}, `en_file`, `partie_trouvee` {adversaire, manche,
victoires}, `phase` {phase, manche, secondes, argent, nourriture, village, villageAdverse, armee, graine}, `refus`
{raison} (village ou armée refusés : on garde le précédent ou une armée vide), `manche_finie` {vainqueur, attaques,
victoires}, `partie_finie` {vainqueur, raison}, `adversaire_deconnecte` {secondes}, `adversaire_reconnecte`.

Le client envoie son village à la fin de la construction (ou sur « Prêt ») et son armée à la fin de la phase
armée. Sans envoi à temps (2 s de marge), le serveur garde le village précédent et une armée vide.

### Déploiement

- `deploy/VM1/compose.yml` : services `matchmaking` (environ 60 Mo) et `simulateur` (`mem_limit: 1g`, `cpus: 2`),
  sans port publié.
- La build Linux est celle de la dernière release GitHub (`Hamlet-Havoc-StandaloneLinux64-vX.Y.Z.zip`) : la même
  version que le jeu des joueurs. `deploy.yml` la télécharge à chaque déploiement, et se lance aussi quand la CI
  d'un tag `v*` réussit (`workflow_run`). Tant qu'aucune release ne contient le simulateur, son healthcheck échoue
  et le déploiement aussi. D'où deux PR : service et code Unity d'abord, puis une release, puis l'image
  `simulateur` et `deploy.yml`.
- Le hook du runner n'accepte que `deploy.yml@refs/heads/main` : la récupération se fait dans ce workflow.

### Base de données (dernière étape, séparée, avec Tarik)

Enregistrer `partie` et `manche` à la fin d'une partie. Points à régler avec Tarik avant d'écrire : `manche.numero`
est limité à 1–5 alors qu'une manche rejouée en ajoute une, et la grille par défaut fait 20 cases contre 40 dans le
jeu.

## Découpage en PR

1. Service `matchmaking` + faux simulateur, testés avec un client WebSocket scripté.
2. Simulateur Unity (`SimulationServer`, règle de coût, `OnlineDeploy`, tests EditMode et PlayMode) + image Docker
   + déploiement.
3. Client Unity (connexion, file, partie en ligne, presets).
4. Enregistrement des parties en base.

## Laissé au constructeur

Noms exacts des classes et des messages, mise en page des écrans, durée du délai avant une reconnexion, format
exact des presets.

## Risques

- `ClientWebSocket` de Mono et la vérification du PIN TLS : vérifié dans la PR 3 contre VM1 (`OnlineTlsLiveTest`).
  Avec un rappel de validation, Mono construit une chaîne X509 managée qui ne lit pas les clés ECDSA, et son WebSocket
  ignore `ServicePointManager`. `OnlineTls` règle donc `MonoTlsSettings.DefaultSettings` par réflexion (pas de chaîne,
  rappel global) et épingle la clé publique du serveur (« PIN Unity » de `make-certs.sh`) au lieu de l'autorité.
- Écart possible entre l'écran et le résultat officiel dans un combat serré (mesuré ci-dessus).
