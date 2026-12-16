# CLAUDE.md

Guide pour Claude Code (et tout assistant IA) sur ce dépôt. Répondre en **français**.

## Le jeu

**Hamlet Havoc**, jeu Unity 2D 1v1. Deux modes : **en ligne** par matchmaking (compte et serveur VM1) et **local** au tour par tour sur la même machine. Sauf mention contraire, les règles ci-dessous décrivent le mode local.

- Menu principal : logo et boutons Combat / En ligne / Règles / Quitter à gauche, combat animé en fond (`MenuBattle` : village complet attaqué par 3 vagues, puis reconstruit).
- Parcours : menu principal → manches → écran de victoire → rejouer ou revenir au menu (les deux rechargent la scène : remise à zéro complète). Pause (Échap) avec abandon.
- Chaque joueur a son village, son argent et son armée.
- Partie en **BO5** : le premier à **3 manches gagnées** l'emporte (`GameRules.maxRounds` = 5).
- **Ordre d'une manche en local** (`GameRules.GetTurn`, 6 tours), A étant le joueur qui commence : A construit puis recrute → B construit puis recrute → A attaque B → B attaque A. A change à chaque manche, manche rejouée comprise. Quand le joueur actif change, un **écran de transition** cache le jeu et arrête le chrono jusqu'à confirmation.
- Un joueur ne voit pas les choix secrets de l'autre : seul son village est affiché en construction et en préparation, celui du défenseur en attaque, avec les bombes cachées (y compris pendant la transition).
- **En ligne** (`backend/matchmaking/Partie.cs`) : les deux joueurs jouent **en même temps** construction (60 s), armée (30 s) et attaque (90 s), sans écran de transition. Le serveur tient les chronos et ne fait confiance à aucun calcul du client : le simulateur valide villages et armées, puis rejoue les attaques. Déconnexion : 30 s pour revenir. Le jeu et le serveur doivent avoir la même version (`Application.version`). Partie **classée** ou **amicale** (deux files séparées) : une partie classée gagnée ou perdue (abandon et déconnexion compris) change le MMR (Elo, K = 32, calculé par l'API, `backend/api/Donnees/Elo.cs`) ; le palier (Bronze, Argent, Or, Platine, Diamant) est calculé par l'API et seulement colorié par le jeu (`OnlineRank`) et le site.
- **1 manche = 3 phases** (par joueur) :
  1. **Construction** : placement des bâtiments sur la grille avec l'**argent** (gardé d'une manche à l'autre).
  2. **Préparation des troupes** : achat des troupes avec la **nourriture** sur un écran plein qui cache le village adverse (ration de la manche, perdue si elle n'est pas utilisée). Les troupes ne sont pas encore posées.
  3. **Attaque** (90 s) : le joueur pose ses troupes achetées où il veut, sauf à 3 cases ou moins d'un bâtiment (cases éclaircies), puis elles attaquent seules. L'attaque se termine plus tôt s'il ne reste ni troupe à poser ni troupe en vie.
- Chaque action n'est possible que dans sa phase : construire / déplacer / revendre en construction, acheter les troupes en préparation (`RecruitmentScreen`, armée dans `UnitInventory`), les poser en attaque ; défenses, pièges et unités n'agissent qu'en attaque (`CombatState`). La Bombe est invisible pendant l'attaque, apparaît quand une unité la déclenche et explose 0,75 s plus tard. Durées par défaut 60 / 45 / 90 s, bouton « Prêt » pour écourter la construction et la préparation. Revente : 100 % si le bâtiment a été posé dans la phase, 50 % sinon.
- Un bâtiment détruit reste en ruine (inactif) jusqu'à la fin de la manche, puis tous les bâtiments et bombes sont restaurés (`BuildingObject.RestoreAll`). Un producteur détruit ne verse que 50 % la fois suivante.
- Équilibrage : tableaux de `Assets/Editor/BalanceTool.cs` (unités, bonus du Médecin, Canon, Mortier, Baliste, Arène, Rempart, Bombe, Brasero), Maison / Ferme / Banque / bâtiments de troupe dans `BuildingSetupTool`, économie dans `EconomySettings`. Les prefabs et la scène gardent leurs propres valeurs : après une modification, lancer le menu SAE (ou `BalanceTool.ApplyAllAndSaveScene`).
- Gagner la manche (décidé après les **deux** attaques, `RoundScore`) : chaque attaque rapporte **0 à 3 badges**.
  - 1 badge pour au moins 50 % des bâtiments détruits, 1 pour la Maison, 1 pour tout détruire. Remparts et pièges ne comptent pas (`BuildingObject.CountsForScore`) ; la Maison compte dans le pourcentage. `scoreValue` ne sert plus à la victoire.
  - Le plus de badges gagne ; à égalité, le meilleur pourcentage détruit ; à pourcentage égal, le plus rapide à l'atteindre (instant de la dernière destruction comptée).
  - Égalité parfaite : la manche est **rejouée** — villages restaurés, argent restant gardé, même nourriture qu'à la manche nulle (plus celle des fermes achetées depuis), ni dotation ni bonus.
  - Détruire la Maison ne termine pas l'attaque ; elle se termine au chrono, quand il n'y a plus de troupes, ou quand tout est détruit.
- Remparts (`HybridPathfinder`) : ils bloquent la marche et ne sont jamais une cible en soi. Une troupe **contourne** les remparts si un chemin mène à sa cible ; si la cible est encerclée, elle **perce** le rempart du chemin qui en traverse le moins, puis le plus court, et reprend sa route. Une troupe à distance (portée ≥ 1,5 : Archer, Ninja, Clown) **tire par-dessus** si elle peut s'approcher à portée. L'**Ogre** (bâtiments seulement) ne frappe pas les remparts : devant le rempart à percer, il **charge 2 s** sur place (masse levée, `UnitObject.IsCharging`, état d'animation `Charge`), puis l'abat d'un coup quels que soient ses PV ; il recommence tant qu'un rempart le sépare de sa cible. La charge est perdue s'il meurt, ralentie par le givre, accélérée par le Médecin. Une ruine ne bloque plus le passage. Les bombes ne créent pas de zone interdite et ne bloquent pas.
- Bâtiment principal : la **Maison** (1 par joueur, 1500 PV, posée automatiquement au centre, non revendable). Bâtiments de production : **Banque** (argent) et **Ferme** (nourriture). Défenses : Canon, Mortier mystique, Baliste magique, Arène, Bombe, Brasero de givre, Rempart. Unités avec leurs propres stats (Archer, Paladin…). Sprites des bâtiments générés par `Tools/ArtGen/buildings.py` (même style que les unités : 64 pixels par case, contour noir, pièces cernées de noir, volumes ombrés), y compris le Mortier mystique (violet, runes), la Baliste magique, le Brasero de givre et l'Arène (colisée).
- **Bâtiments de troupe** (`TrainingBuilding`, 1 maximum chacun, onglet « Casernes ») : chacun débloque sa troupe au recrutement. Archer et Paladin sont disponibles d'office ; Chapiteau (250) → Clown, Laboratoire (250) → Médecin de peste, Atelier (250) → Ogre, Dojo (350) → Ninja, Chapelle (350) → Prêtre. Le lien se fait par le nom du bâtiment (`UnitObject.RequiredBuilding`, tableau de `BalanceTool`). Le détruire n'a pas d'effet sur les troupes ; le revendre reverrouille sa troupe. Survoler sa carte ou un bâtiment posé affiche « DÉBLOQUE : » et le sprite de la troupe (`UnitPreviewStrip`, `TrainingHoverPreview`). Le simulateur en ligne (`MatchSimulator`) applique la même règle.
- Économie (modèle « ration par manche », chiffres dans `EconomySettings`) : argent de départ 1000, puis +400 par manche + 120 par banque (prix 150, max 3) ; ration de nourriture 400 / 450 / 500 / 550 (plafond) + 70 par ferme (prix 120, max 3) ; le perdant de la manche précédente reçoit +150 d'argent et +50 de nourriture. Les troupes non posées sont perdues après son attaque.
- **Mortier mystique** (`MortarBuilding`, 2×2, 300, max 2) : tir en cloche lent (4 s) d'une orbe violette, 45 dégâts à toutes les troupes dans 1,5 case autour de l'impact, portée 7, **angle mort** : ne vise jamais une troupe à moins de 2,5 cases (elle peut seulement être touchée par la zone d'un tir sur une autre).
- **Arène** (`ArenaBuilding`, 3×3, 400, max 1) : ne tire pas ; quand une troupe ennemie est à 6 cases ou moins, invoque un **Paladin** devant sa porte, puis un toutes les **30 s**, avec au plus **2 Paladins invoqués en vie**. Le Paladin invoqué est de l'équipe du défenseur, n'attaque que les troupes (`ISummonable`, `UnitObject.IsSummoned`), ne compte pas pour la fin anticipée de l'attaque et est retiré avec les autres troupes. L'Arène en ruine n'invoque plus.
- **Baliste magique** (`BallistaBuilding`, 2×2, 350, max 2) : portée 9, un tir toutes les 3 s, 55 dégâts ; son carreau (`PiercingBolt`) file en ligne droite vers la troupe visée et continue sa course : il blesse une fois chaque troupe ennemie qu'il traverse.
- **Brasero de givre** (`FrostBrazierBuilding`, piège 1×1, 150, max 2) : invisible comme la Bombe ; déclenché par une troupe proche, il s'embrase (15 dégâts) puis reste allumé 6 s : les troupes à 2,5 cases ou moins sont ralenties (vitesse ×0,5, attaques 50 % plus lentes, `ISlowable`), 1 s encore après en être sorties. Usage unique par manche.
- Défenses limitées à 6 Canons, 2 Mortiers, 2 Balistes, 1 Arène, 4 Bombes et 2 Brasero par joueur.
- **Animation des bâtiments** (`BuildingVisual`, visuel seul) : repos en boucle (drapeaux, flammes, fumées, lueurs) ; 4 états selon les PV : 75 % ou plus = bon état, 25 à 75 % = abîmé (fissures, suie), moins de 25 % = sur le point de s'effondrer (trous, pans effondrés, fumée et flammes), détruit = ruine opaque (gravats) ; effondrement à la destruction (le bâtiment s'écrase dans la poussière, une défense explose). Canon, Mortier et Baliste ont une tourelle en 16 directions tournée vers leur cible, avec recul, éclair et fumée au tir (le tir part de la bouche) ; la Baliste et le Mortier montrent le rechargement. La herse de l'Arène se lève à chaque invocation, le Brasero s'embrase, la Bombe explose. Planches générées par `Tools/ArtGen/building_anim.py` (`Assets/Sprites/Buildings/Anim/`, effets dans `Assets/Sprites/Effects/`), câblées par le menu SAE « Animer les bâtiments » (`BuildingAnimationTool`, aussi lancé par « Mettre à jour la scène ») ; le sprite fixe du prefab reste celui des icônes et de l'aperçu de pose. Les Remparts sont illimités (équilibrage volontairement laissé tel quel pour l'instant).

## Équipe et périmètres

| Personne | Rôle | Branche |
|---|---|---|
| Andy Hainaut | Dev Unity | `andy` |
| Ilyes Sandli | Dev Unity | `ilyes` |
| Théo Pasquier | Dev Unity | `theo` |
| Tarik Benrabah | BD (`backend/db`), pathfinding | `db`, `pathfinding` |
| Noa Arnould | Réseau (`backend/api`, `backend/matchmaking`, `deploy/`, CI, site web) | `network` |

Ne modifier que le périmètre demandé. Ne pas toucher au code d'un autre domaine sans le signaler.

## Git

- Dépôt : `Nemesis327/Hamlet-Havoc`, **public** : ne jamais commiter de secret, de clé ni de certificat.
- `main` = version en ligne. `develop` = intégration des développeurs Unity.
- **Développeurs** (`andy`, `ilyes`, `theo`…) : fusionner `develop` dans sa branche, puis PR vers `develop`. Ils récupèrent eux-mêmes les changements de `main`.
- **Réseau** (`network`) : PR directement vers `main`, jamais vers `develop`.
- Une fusion dans `main` qui touche `deploy/VM1/`, `backend/api/`, `backend/matchmaking/`, `backend/db/init/` ou `deploy.yml` **redéploie VM1 et coupe les parties en cours**, et passe les nouveaux scripts SQL sur la base de VM2 (rôle `sae_migrations`). Demander l'accord avant.
- Commits en français, préfixe libre (`feature :`, `fix :`…). Ne commiter / pousser que sur demande explicite.

## Stack technique

- Unity **6000.6.0f1**, URP 2D, **nouveau Input System** (`Assets/Scripts/InputSystem/PlayerInputs.inputactions`).
- Une seule scène : `Assets/Scenes/SampleScene.unity`.
- Réseau côté Unity : aucune lib, `ClientWebSocket` et `HttpClient` de .NET (`Assets/Scripts/Online/`).
- Serveur : .NET 10, PostgreSQL, Redis, nginx, Docker.

## Serveur, site et CI

Détails dans les `README.md` de `backend/`, `backend/api`, `backend/matchmaking` et `deploy/VM1`.

- `backend/api` : comptes, jetons, classement et administration (`/api/admin/`, réservée aux ids de la variable GitHub `ADMIN_JOUEURS`). Tests dans `tests/*.sh`, qui prennent l'adresse de l'API : à lancer sur une pile jetable, jamais sur VM1.
- `backend/matchmaking` : file d'attente et parties en ligne (WebSocket `/ws/jeu`), tests xUnit dans `tests/`.
- `backend/db` : schéma PostgreSQL et données de test.
- `deploy/VM1` : `compose.yml` (nginx, API, matchmaking, simulateur), `nginx/nginx.conf` et le site dans `nginx/html/` : accueil (`index.html`, `site/`) et administration des comptes (`admin/`). HTML, CSS et JS sans framework. CSP stricte : ni script ni style en ligne, aucune ressource externe.
- Images du site : générées par `Tools/ArtGen/web.py`, hors Git LFS (`.gitattributes` local), car VM1 se déploie sans LFS.
- Simulateur : build Linux du jeu de la **dernière release GitHub**, lancé avec `-simulateur`.
- `.github/workflows/` :
  - `unity.yml` : contrôles du dépôt, tests et builds, sur les PR vers `main` et `develop`, les push sur `main` et les tags `v*`. Un tag `v*` publie la release, puis redéploie VM1.
  - `backend.yml` : tests du matchmaking.
  - `deploy.yml` : déploiement par le runner auto-hébergé de VM1, qui n'accepte que ce workflow sur `main`.
  - `vm1-status.yml` : surveillance de VM1.

## Architecture du code (`Assets/Scripts/`)

Chaque dossier a son `.asmdef` : penser à ajouter la référence quand un assembly en utilise un autre (pas de dépendance cyclique).

Chaque assembly n'utilise que des assemblies placés avant lui (`InputSystem` est à part, utilisé par `Map`) : `Buildings` → `Unit`, `GameRules` → `PlayerResources` → `Map` → `Match`, `Pathfinding`, `Decor` → `UI` → `Online`.

- `Buildings/` : `Combattant` (équipe, PV, armure, `TakeDamage`, événement `Died`, registre `Combattant.All`, `AimPoint` = centre visuel) → `BuildingObject` (abstrait : prix, taille, exclusion, score, limite par joueur, bâtiment central, événement `Destroyed`) → `BaseBuilding` (passif, argent / nourriture par manche), `DefenseBuilding` (tire sur une seule unité à la fois ; zone et angle mort optionnels pour les classes filles, événement `Fired`, départ du tir donné par `MuzzleResolver`) → `MortarBuilding`, `BallistaBuilding` (+ `PiercingBolt`) ; `ArenaBuilding` (invoque un combattant par `ISummonable`), `BuildingVisual` + `EffectParticle` (animations et effets), `TrapBuilding` (bombe, non ciblable ; `ActiveDuration` pour un piège qui agit dans le temps) → `FrostBrazierBuilding`, `testBat`. `Projectile` (générique, part du tireur et suit sa cible, dégâts à l'arrivée, zone optionnelle), `HealthBar`, `ImpactEffect`, `SpriteFactory`, `CombatState` (combat actif ou non).
- `Unit/` : `UnitObject : Combattant` (abstrait : recherche de cible selon `TargetType`, déplacement, cadence) → `Archer` (flèches à effets), `Paladin` (mêlée), `Clown` (`Bombe` de zone), `Ninja` (`Shuriken`), `Ogre` (bâtiments seulement, abat les remparts d'un coup chargé), `MedecinDePeste` (bonus aux alliés), `Pretre` (soin, réanimation). Chaque unité n'implémente que `Attack()`. `Arrow : Projectile` + `ArrowEffectHandler`. `UnitAnimator` (visuel seul : état Idle / Marche / Attaque / Mort / Reanimation, temps passé dans l'état, sens du regard, dernier coup reçu via `Combattant.Damaged`), `UnitRig` + `RigPart` (animation par morceaux : l'image de l'unité est découpée sans retouche en corps, arme, bouclier, jambes, cape par `Tools/ArtGen/unit_rig.py`, puis les morceaux bougent autour de leurs articulations : marche, attaque avec traînée, dégâts (recul + teinte rouge), mort (chute, corps grisé), réanimation (halo doré)). Montage dans le prefab par le menu SAE « Animer les unités découpées » (`UnitRigTool`) ; l'image fixe reste dans le prefab, invisible. Le ciblage passe par le collider, l'animation ne change rien au combat. Les sept unités sont découpées ; chacune a son style d'attaque (`AttackStyle`) : Swing (coup circulaire : Paladin), Bow (Archer), Throw (Clown, Ninja, Ogre : coup de masse ; l'Ogre garde l'armé pendant sa charge), Thrust (Médecin de peste, lueur verte), Cast (Prêtre, lueur dorée). Les découpes et réglages propres à chaque unité sont dans `unit_rig.py` (un morceau peut réunir plusieurs polygones : `polys`) ; le sprite de l'Ogre (`Ogre.png`) est un dessin fourni, remis sur sa grille de gros pixels ; `UnitRigTool` corrige le décalage des sprites recadrés et les images réduites (`scale`).
- `Map/` : `GridManager` (singleton, grille logique de `Node`, terrain = case dans la grille ET tuile peinte), `PlacementSystem` (poser / déplacer / revendre des bâtiments, limites, pose auto du bâtiment principal), `UnitPlacementSystem` (poser les troupes de l'armée pendant l'attaque, zone interdite éclairée à 3 cases des bâtiments (bombes ignorées), fin anticipée de l'attaque, retrait des troupes à chaque tour), `CameraBounds` (caméra : centre sur la carte, vue jamais au-delà de la forêt de `ForestBorder` cases, appliqué par `CameraMovement`), `PlacementCoordinator` (sélection unique partagée, `InputLocked` pendant les menus et la pause), `GridSurvole` (aperçu vert/rouge + fantôme), `PlayerVillage` (racine des bâtiments d'un joueur, affichée ou cachée), `VillageSerializer` (village ↔ JSON), `Feedback` (explication d'une action refusée).
- `Pathfinding/` : `HybridPathfinder` (posé sur `GridManager` par `PathfindingBootstrap` à chaque chargement de scène, rechargements compris, accès par `PathfinderLocator` / `IPathfinder` dans l'assembly Unit) : `FlowField` partagé par équipe, type de cible et portée (vers le bâtiment le plus proche en marche), `AStar` pour les autres cibles. Les remparts sont franchissables à coût `WallPenalty` dans les champs ; `FindBuildingRoute` rend la cible et le rempart à percer, `UnitObject.FindBuildingTarget` s'en sert pour tous les types de cible.
- `Decor/` : `ForestBorder` (forêt animée autour de la carte, purement décorative : arbres de 3 tailles (les grands sont rares) en zones de sapins ou de feuillus qui se balancent au vent, mares aux reflets, fleurs, troncs, champignons, papillons, lucioles, bord extérieur assombri ; deux chemins de terre mènent aux entrées gauche et droite du village, avec panneau et lanternes ; hors grille, rien n'y est constructible ; pas créée en batchmode), `ForestLayout` (disposition déterministe, jamais sur la carte), `ForestPath`, `ForestPlant`, `ForestSprites`. Sprites générés par `Tools/ArtGen/forest.py` dans `Assets/Sprites/Forest/`, câblés par le menu SAE « Installer la forêt » (`ForestSetupTool`). `MapEdge` : lisière décorative juste hors de la grille (l'herbe déborde sur le sol de la forêt, une bande par côté et un coin par angle, entre les chemins et les mares de la forêt).
- `Match/` : `MenuBattle` (combat de fond du menu : équipes 8 et 9, bâtiments enregistrés sur la grille pendant le menu pour le calcul de trajet, retirés de la grille et de la scène sur `MatchStarting`), `MatchController` (les 2 joueurs et leurs villages, joueur actif, village affiché, menu / transition / jeu / fin, pause, abandon, rejouer).
- `UI/` : `SelectionBar` (barre du bas générée depuis des listes de prefabs, onglets Défenses / Pièges / Utilitaires / Casernes / Unités déduits du type du prefab par `SelectionCategories`, seul l'onglet Unités pendant l'attaque, infobulle de caractéristiques, raccourcis 1-9 sur l'onglet affiché), `SelectionButton`, `UIFactory`, `PhaseHud` (tableau des scores sans phrases : joueurs et joueur actif, manches gagnées, manche, chrono avec icône de phase, badges et % détruit pendant les attaques, message de refus, boutons « Prêt » et « Pause »), `RecruitmentScreen` (écran d'achat des troupes en préparation, fiche illustrée de la troupe survolée), `HandoverScreen` (annonce entre deux tours : joueur, score, phases en images, résultat de la manche), `GameOverScreen` (fin de partie : vainqueur ou abandon, tableau des manches depuis `MatchController.Rounds`), `PixelLayout` (briques de mise en page illustrée), `MatchScreens` (menu principal, règles, transition, pause, confirmation, fin de partie ; le texte des règles est dans `RulesView`), `MainMenuScreen` (menu principal), `PixelUI` (cadres, boutons et icônes pixel art générés en code, motif d'herbe aux couleurs du terrain pour les vignettes et cartes, fond de pierres sombres des écrans pleins et de la barre de sélection), `PhaseBanner` (annonce animée du début de chaque phase, créée par `PhaseHud`, ne bloque aucun clic), `InfoTooltip` (fiche de survol illustrée, sans description, dans la barre de sélection et le recrutement : portrait, nom, prix, grille « pictogramme + valeur » puis passifs en lignes courtes ; le contenu vient de `Combattant.FillStats` / `FillPassives`, redéfinis par chaque bâtiment et unité avec `InfoLine` et `InfoIcon` (assembly Buildings) ; armure à 0 et place à 1 cachées), `MenuButtonEffect`, `MenuEmbers`.
- `GameRules/` : `GameRules` (tours, manches, transitions, victoires, abandon), `GameTimers` (chrono de chaque tour, score des attaques, bouton « Prêt »), `RoundScore` (vainqueur d'une manche).
- `PlayerResources/` : `Money` (argent = bâtiments, nourriture = unités), `EconomySettings` (règles chiffrées), `PlayerEconomy` (applique les règles à chaque tour, un par joueur), `UnitInventory`.

Équipes : l'équipe est le numéro du joueur (1 ou 2), pour ses bâtiments comme pour ses troupes. Les deux villages partagent le même terrain (40×40, herbe raccordable `Assets/Sprites/Terrain/Grass.png` générée par `Tools/ArtGen/terrain.py` (10×10 cases, 64 px par case) : la case (x, y) reçoit la tuile `Assets/Tiles/Terrain/Grass_{x%10}_{y%10}` ; tuiles, lisière `MapEdge` et repeinte de la Tilemap par le menu SAE « Installer le terrain » (`TerrainSetupTool`), sans changer les cases constructibles) et un seul est actif à la fois. `MatchController` crée le joueur 2 en copiant le `ResourcesManager` de la scène.
- `Online/` : partie en ligne. Messages échangés dans `OnlineMessages` (avec `OnlineRank`, couleurs des paliers) et `OnlineProtocol`. Côté jeu : `OnlineScreens` (bouton « EN LIGNE », salon avec palier et boutons partie classée / amicale, préréglages, fin avec évolution du MMR), `OnlineMatch` (applique les messages du serveur à la scène, le joueur local est toujours le joueur 1), `OnlineClient` (API + WebSocket, reconnexion 30 s), `OnlineTls` (clé du serveur épinglée), `OnlinePresets`. Côté serveur : `MatchSimulator` et `SimulationServer` (lancé avec `-simulateur`), `OnlineRules`, `OnlineDeploy`.
- `Village/` : `Village` sauvegarde / charge le village du joueur actif en JSON (base de l'envoi à l'adversaire). Pas d'asmdef (Assembly-CSharp).
- `Assets/Editor/` : outils éditeur (menu **SAE**) : `BuildingSetupTool` câble prefabs et scène pour les bâtiments, `MatchSetupTool` configure la scène pour le 1v1 (relançable) et construit le jeu Windows dans `Builds/Windows/`, `BuildingSpriteImporter` règle l'import des sprites de `Assets/Sprites/Buildings/` (64 px par case, bilinéaire avec mipmaps comme les unités, pivot en bas à gauche).

Attention : un champ `[SerializeField]` d'un composant déjà dans la scène garde l'ancienne valeur enregistrée quand on change sa valeur par défaut dans le code.

Les managers se retrouvent par **tags** (`GameManager`, `GameRules`, `InputManager`, `ResourcesManager`, `Building`).

## Règles de travail pour l'IA

- **Ne pas éditer à la main** les fichiers `.unity`, `.prefab`, `.asset` ni les `.meta` (risque de casser les GUID et de créer des conflits). Écrire le code, puis décrire le câblage à faire dans l'éditeur.
- Ne pas modifier `PlayerInputs.cs` (généré) : modifier le `.inputactions`.
- Un fichier par `MonoBehaviour`, nom de fichier = nom de classe.
- Conventions pour le nouveau code : méthodes et propriétés en `PascalCase`, champs privés en `camelCase` avec `[SerializeField]`, fichiers en **UTF-8**.
- Éviter `FindObjectsByType` / `FindGameObjectsWithTag` dans `Update`.
- Toute nouvelle logique de jeu testable doit avoir un test dans `Assets/Tests/EditMode` (ou `PlayMode` si elle a besoin de la boucle de jeu).

## Lancer les tests (ligne de commande)

Unity doit être **fermé** sur ce projet (sinon le batchmode échoue). Le chemin ci-dessous est celui par défaut : l'adapter si Unity est installé ailleurs (Unity Hub > Installs).

```bash
"/c/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Temp/editmode-results.xml -logFile Temp/editmode.log
```

Remplacer `EditMode` par `PlayMode` pour les tests PlayMode. Les résultats sont au format NUnit XML. Unity vide `Temp/` en se fermant : si le fichier a disparu, donner à `-testResults` un chemin absolu hors du projet. Sous Windows, la commande peut rendre la main avant la fin des tests : attendre la fin du processus Unity.

`FullMatchTest` (PlayMode) déroule un BO5 complet avec `MatchController`.

Construire le jeu (Unity fermé) :

```bash
"/c/Program Files/Unity/Hub/Editor/6000.6.0f1/Editor/Unity.exe" -batchmode -quit -projectPath . -executeMethod MatchSetupTool.BuildWindows -logFile Temp/build.log
```
