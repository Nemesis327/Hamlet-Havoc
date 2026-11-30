# CLAUDE.md

Guide pour Claude Code (et tout assistant IA) sur ce dépôt. Répondre en **français**.

## Le jeu

Jeu Unity 2D multijoueur en ligne, 1v1 via matchmaking.

- Partie en **BO5** : le premier à **3 manches gagnées** l'emporte (`GameRules.maxRounds` = 5).
- **1 manche = 3 phases** :
  1. **Construction** : placement des bâtiments sur la grille avec l'**argent** (gardé d'une manche à l'autre).
  2. **Préparation des troupes** : achat des troupes avec la **nourriture** sur un écran gris qui cache le village adverse (ration de la manche, perdue si elle n'est pas utilisée). Les troupes ne sont pas encore posées.
  3. **Attaque** (90 s) : le joueur pose ses troupes achetées où il veut, sauf à 3 cases ou moins d'un bâtiment (cases éclaircies), puis elles attaquent seules. L'attaque se termine plus tôt s'il ne reste ni troupe à poser ni troupe en vie.
- Chaque action n'est possible que dans sa phase : construire / déplacer / revendre en construction, acheter les troupes en préparation (`RecruitmentScreen`, armée dans `UnitInventory`), les poser en attaque ; défenses, pièges et unités n'agissent qu'en attaque (`CombatState`). La Bombe est invisible pendant l'attaque, apparaît quand une unité la déclenche et explose 0,75 s plus tard. Durées par défaut 60 / 45 / 90 s, bouton « Prêt » pour écourter la construction et la préparation. Revente : 100 % si le bâtiment a été posé dans la phase, 50 % sinon.
- Un bâtiment détruit reste en ruine (inactif) jusqu'à la fin de la manche, puis tous les bâtiments et bombes sont restaurés (`BuildingObject.RestoreAll`). Un producteur détruit saute son prochain versement.
- Équilibrage : tableaux de `Assets/Editor/BalanceTool.cs` (menu SAE), PV de la Maison / Ferme / Banque dans `BuildingSetupTool`.
- Gagner la manche : détruire le bâtiment central (victoire immédiate), sinon le meilleur score (bâtiments détruits) à la fin du timer.
- Bâtiment principal : la **Maison** (1 par joueur, posée automatiquement au centre, non revendable). Bâtiments de production : **Banque** (argent) et **Ferme** (nourriture). Défenses : Canon, Bombe, Rempart. Unités avec leurs propres stats (Archer, Paladin…).
- Économie (modèle « ration par manche », chiffres dans `EconomySettings`) : argent de départ 1000, puis +300 par manche + 80 par banque (max 3) ; ration de nourriture 300 / 350 / 400 / 450 / 500 (plafond) + 50 par ferme (max 4) ; le perdant de la manche précédente reçoit +100 d'argent et +50 de nourriture.

> ⚠️ Le README parle encore de 2 phases : la référence est **3 phases**.

## Équipe et périmètres

| Personne | Rôle | Branche |
|---|---|---|
| Andy Hainaut | Dev Unity | `andy` |
| Ilyes Sandli | Dev Unity | `ilyes` |
| Théo Pasquier | Dev Unity | `theo` |
| Tarik Benrabah | BD (comptes, stats, pathfinding) | `db`, `pathfinding` |
| Noa Arnould | Réseau (serveur, Docker, matchmaking) | `network` |

Ne modifier que le périmètre demandé. Ne pas toucher au code d'un autre domaine sans le signaler.

## Git

- `develop` = branche d'intégration (PR vers `develop` sur `UserNem1/SAE-BUT3`). `main` = versions stables.
- Une branche par personne ; fusionner `develop` dans sa branche avant d'ouvrir une PR.
- Commits en français, préfixe libre (`feature :`, `fix :`…). Ne commiter / pousser que sur demande explicite.

## Stack technique

- Unity **6000.6.0f1**, URP 2D, **nouveau Input System** (`Assets/Scripts/InputSystem/PlayerInputs.inputactions`).
- Une seule scène : `Assets/Scenes/SampleScene.unity`.
- Réseau : **aucune lib réseau intégrée côté Unity pour l'instant**. Côté serveur : `nginx/` (reverse proxy, WebSocket matchmaking) et `redis/` (files de matchmaking). Les services `api` et `matchmaking` restent à écrire.

## Architecture du code (`Assets/Scripts/`)

Chaque dossier a son `.asmdef` : penser à ajouter la référence quand un assembly en utilise un autre (pas de dépendance cyclique).

Dépendances : `Buildings` ← `Unit` ← `PlayerResources` ← `Map` ← `UI`.

- `Buildings/` : `Combatant` (équipe, PV, armure, `TakeDamage`, événement `Died`, registre `Combatant.All`, `AimPoint` = centre visuel) → `BuildingObject` (abstrait : prix, taille, exclusion, score, limite par joueur, bâtiment central, événement `Destroyed`) → `BaseBuilding` (passif, argent / nourriture par manche), `DefenseBuilding` (tire sur les unités), `TrapBuilding` (bombe, non ciblable), `testBat`. `Projectile` (générique, part du tireur et suit sa cible, dégâts à l'arrivée, zone optionnelle), `HealthBar`, `ImpactEffect`, `SpriteFactory`, `CombatState` (combat actif ou non).
- `Unit/` : `UnitObject : Combatant` (abstrait : recherche de cible selon `TargetType`, déplacement, cadence) → `Archer` (flèches à effets), `Paladin` (mêlée). Chaque unité n'implémente que `Attack()`. `Arrow : Projectile` + `ArrowEffectHandler`.
- `Map/` : `GridManager` (singleton, grille logique de `Node`, terrain = case dans la grille ET tuile peinte), `PlacementSystem` (poser / déplacer / revendre des bâtiments, limites, pose auto du bâtiment principal), `UnitPlacementSystem` (poser les troupes de l'armée pendant l'attaque, zone interdite éclairée à 3 cases des bâtiments (bombes ignorées), fin anticipée de l'attaque, retrait des troupes en fin de manche), `PlacementCoordinator` (sélection unique partagée), `GridSurvole` (aperçu vert/rouge + fantôme).
- `UI/` : `SelectionBar` (barre du bas générée depuis des listes de prefabs, infobulle de caractéristiques, raccourcis 1-9), `SelectionButton`, `UIFactory`, `PhaseHud` (bandeau : manche, phase, chrono, score, bouton « Prêt »), `RecruitmentScreen` (écran gris d'achat des troupes en préparation).
- `GameRules/` : `GameRules` (manches, phases, victoires), `GameTimers` (durées des phases, chrono, bouton « Prêt »).
- `PlayerResources/` : `Money` (argent = bâtiments, nourriture = unités), `EconomySettings` (règles chiffrées), `PlayerEconomy` (applique les règles à chaque phase), `UnitInventory`.

Équipes (prototype local) : les bâtiments posés sont dans l'équipe 1, les unités déployées dans l'équipe 2 (réglable sur `PlacementSystem` / `UnitPlacementSystem`). Le terrain (40×40) utilise `Assets/Sprites/Terrain/Tiles.png` et les tuiles de `Assets/Tiles/Grass/`.
- `Village/` : sérialisation JSON du village (base de l'envoi à l'adversaire). Pas d'asmdef (Assembly-CSharp).
- `Assets/Editor/` : outils éditeur (menu **SAE**) : `BuildingSetupTool` câble prefabs et scène pour les bâtiments, `BuildingSpriteImporter` règle l'import des sprites de `Assets/Sprites/Buildings/` (pixel art, 64 px par case, pivot en bas à gauche).

Les managers se retrouvent par **tags** (`GameManager`, `InputManager`, `ResourcesManager`, `Building`).

## Règles de travail pour l'IA

- **Ne pas éditer à la main** les fichiers `.unity`, `.prefab`, `.asset` ni les `.meta` (risque de casser les GUID et de créer des conflits). Écrire le code, puis décrire le câblage à faire dans l'éditeur.
- Ne pas modifier `PlayerInputs.cs` (généré) : modifier le `.inputactions`.
- Un fichier par `MonoBehaviour`, nom de fichier = nom de classe.
- Conventions pour le nouveau code : méthodes et propriétés en `PascalCase`, champs privés en `camelCase` avec `[SerializeField]`, fichiers en **UTF-8**.
- Éviter `FindObjectsByType` / `FindGameObjectsWithTag` dans `Update`.
- Toute nouvelle logique de jeu testable doit avoir un test dans `Assets/Tests/EditMode` (ou `PlayMode` si elle a besoin de la boucle de jeu).

## Lancer les tests (ligne de commande)

Unity doit être **fermé** sur ce projet (sinon le batchmode échoue).

```bash
"/c/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Temp/editmode-results.xml -logFile Temp/editmode.log
```

Remplacer `EditMode` par `PlayMode` pour les tests PlayMode. Les résultats sont au format NUnit XML dans `Temp/`.
