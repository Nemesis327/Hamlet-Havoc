# CLAUDE.md

Guide pour Claude Code (et tout assistant IA) sur ce dépôt. Répondre en **français**.

## Le jeu

Jeu Unity 2D multijoueur en ligne, 1v1 via matchmaking.

- Partie en **3 manches gagnantes** (Bo3 configurable via `GameRules.maxRounds`).
- **1 manche = 3 phases** :
  1. **Construction** : placement des bâtiments sur la grille avec `buildingMoney`.
  2. **Préparation des troupes** : achat des unités avec `unitMoney` (`UnitInventory`).
  3. **Attaque** : les unités attaquent le village adverse seules (aucun ordre du joueur). Les deux attaques sont simultanées et durent un temps limité.
- Gagner la manche : détruire le bâtiment central (victoire immédiate), sinon le meilleur score (bâtiments détruits) à la fin du timer.
- Bâtiments passifs (ex. Maison, Elixir) ou défensifs (ex. Canon, Bombe). Unités avec leurs propres stats (Archer, Paladin…).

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

- `Buildings/` : `Combatant` (équipe, PV, armure, `TakeDamage`, événement `Died`, registre `Combatant.All`, `AimPoint` = centre visuel) → `BuildingObject` (abstrait : prix, taille, exclusion, score, bâtiment central, événement `Destroyed`) → `BaseBuilding` (passif, revenus par manche), `DefenseBuilding` (tire sur les unités), `TrapBuilding` (bombe, non ciblable), `testBat`. `Projectile` (générique, part du tireur et suit sa cible, dégâts à l'arrivée, zone optionnelle), `HealthBar`, `ImpactEffect`, `SpriteFactory`.
- `Unit/` : `UnitObject : Combatant` (abstrait : recherche de cible selon `TargetType`, déplacement, cadence) → `Archer` (flèches à effets), `Paladin` (mêlée). Chaque unité n'implémente que `Attack()`. `Arrow : Projectile` + `ArrowEffectHandler`.
- `Map/` : `GridManager` (singleton, grille logique de `Node`, terrain = case dans la grille ET tuile peinte), `PlacementSystem` (poser / déplacer / revendre des bâtiments), `UnitPlacementSystem` (déployer des unités), `PlacementCoordinator` (sélection unique partagée), `GridSurvole` (aperçu vert/rouge + fantôme).
- `UI/` : `SelectionBar` (barre du bas générée depuis des listes de prefabs, infobulle de caractéristiques, raccourcis 1-9), `SelectionButton`, `UIFactory`.
- `GameRules/` : `GameRules` (manches, phases, victoires), `GameTimers` (durées des phases).
- `PlayerResources/` : `Money` (or = bâtiments, élixir = unités), `UnitInventory`.

- `Buildings/Visuals/` (purement visuel, ne change pas le gameplay) : `SpriteAnimator` + `FrameAnimation` (animations image par image), `CombatantVisual` (flash/tremblement au coup, teinte d'état) → `BuildingVisual` (stades de dégradation selon les PV, fuite, débris/ruines à la destruction), `CannonVisual` (tir), `TrapVisual` (mèche, explosion, cratère). `UnitVisual` (dans `Unit/`) : repos, marche, attaque, coup, mort. Les visuels écoutent les événements du gameplay (`Damaged`, `Died`, `Fired`, `Armed`, `Exploded`, `AttackStarted`).

Sprites : générés par `Tools/sprite_generator/generate.py` (pixel art, 16 px = 1 case) dans `Assets/Sprites/Redesign/` (une planche PNG + un JSON de découpe par entité). Pour modifier un dessin : éditer le script, le relancer (`python Tools/sprite_generator/generate.py`), puis réimporter/découper dans Unity (les noms de sprites `Entité_animation_index` doivent rester stables pour garder les références des prefabs). Le pivot des sprites de bâtiments est en bas au centre, sur un enfant `Visual` placé au centre de l'emprise.

Équipes (prototype local) : les bâtiments posés sont dans l'équipe 1, les unités déployées dans l'équipe 2 (réglable sur `PlacementSystem` / `UnitPlacementSystem`). Le terrain (40×40) utilise `Assets/Sprites/Terrain/Tiles.png` et les tuiles de `Assets/Tiles/Grass/`.
- `Village/` : sérialisation JSON du village (base de l'envoi à l'adversaire). Pas d'asmdef (Assembly-CSharp).
- `BuildingDestroyer/` : libère les cases d'un bâtiment détruit (fait doublon avec `GridManager` + `Destroyed`).
- `Assets/Editor/` : outils éditeur de réparation de scène.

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
