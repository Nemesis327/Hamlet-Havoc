#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Remparts dans la vraie scène du jeu, avec les vrais prefabs :
/// - le calcul de trajet existe encore après un rechargement de la scène (« Rejouer », « Retour au menu »,
///   simulateur en ligne) ;
/// - le joueur 2, qui attaque après le joueur 1, perce un seul rempart pour atteindre une Maison encerclée
///   et son Archer tire par-dessus, dans le déroulé réel du MatchController ;
/// - dans le combat du menu, les remparts sont sur la grille et aucune troupe ne marche sur un rempart debout.
/// </summary>
public class WallSceneTest
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private const int TestWallHp = 40;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.timeScale = 1f;
        CombatState.IsActive = true;
        UnitPlacementSystem.RemoveAllTroops();
        Scene loaded = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("WallSceneTest"));
        yield return SceneManager.UnloadSceneAsync(loaded);
    }

    private static IEnumerator ReloadScene()
    {
        yield return MatchSimulator.ReloadScene();
    }

    // ------------------------------------------------------------------
    // Calcul de trajet après rechargement
    // ------------------------------------------------------------------

    [UnityTest]
    public IEnumerator PathfinderSurvivesSceneReloads()
    {
        for (int reload = 0; reload < 2; reload++)
        {
            yield return ReloadScene();
            Assert.IsNotNull(GridManager.Instance);
            Assert.IsNotNull(GridManager.Instance.GetComponent<HybridPathfinder>(), "Rechargement " + (reload + 1));
            Assert.AreSame(GridManager.Instance.GetComponent<HybridPathfinder>(), PathfinderLocator.Current);
        }
    }

    // ------------------------------------------------------------------
    // Joueur 2 dans le déroulé réel
    // ------------------------------------------------------------------

    /// <summary>Anneau de remparts à <paramref name="distance"/> cases autour de la Maison du joueur actif.</summary>
    private static List<WallBuilding> EncircleHouse(MatchController match, PlacementSystem placement, BuildingObject wallPrefab, int distance)
    {
        GridManager grid = GridManager.Instance;
        BuildingObject house = match.GetPlayer(match.Rules.ActivePlayer).Village.FindCentral();
        Assert.IsTrue(grid.TryGetBuildingCell(house, out Vector3Int cell));
        Vector2Int size = house.GetSize();
        List<WallBuilding> walls = new List<WallBuilding>();
        for (int x = cell.x - distance; x < cell.x + size.x + distance; x++)
        for (int y = cell.y - distance; y < cell.y + size.y + distance; y++)
        {
            bool edge = x == cell.x - distance || x == cell.x + size.x + distance - 1
                        || y == cell.y - distance || y == cell.y + size.y + distance - 1;
            if (!edge) continue;
            BuildingObject placed = placement.PlaceForFree(wallPrefab, new Vector3Int(x, y, 0));
            Assert.IsNotNull(placed, "Rempart en " + x + "," + y);
            walls.Add((WallBuilding)placed);
        }
        return walls;
    }

    private static T Prefab<T>(IEnumerable<T> prefabs, System.Type type) where T : Object
    {
        foreach (T prefab in prefabs)
            if (prefab != null && type.IsInstanceOfType(prefab)) return prefab;
        Assert.Fail("Prefab introuvable : " + type.Name);
        return null;
    }

    /// <summary>Pose une troupe de l'armée active comme le fait UnitPlacementSystem au clic.</summary>
    private static UnitObject Deploy(UnitPlacementSystem deploy, UnitObject prefab, Vector2 position)
    {
        Assert.AreEqual(UnitPlacementSystem.DeployResult.Valid, deploy.CheckDeploy(prefab, position));
        deploy.Army.RemoveUnitFromInventory(prefab);
        UnitObject unit = Object.Instantiate(prefab, new Vector3(position.x, position.y, 0f), Quaternion.identity);
        unit.name = prefab.name;
        unit.SetTeamId(deploy.UnitTeam);
        return unit;
    }

    private static IEnumerator WaitForHandover(GameRules rules, int player)
    {
        // La fin d'une attaque peut être annoncée quelques secondes avant la transition.
        for (float time = 0f; time < 10f && !(rules.IsAwaitingPlayer && rules.ActivePlayer == player); time += Time.deltaTime)
            yield return null;
        Assert.IsTrue(rules.IsAwaitingPlayer && rules.ActivePlayer == player,
            "Transition vers le joueur " + player + " (actif " + rules.ActivePlayer + ", phase " + rules.getPhase() + ", en attente " + rules.IsAwaitingPlayer + ")");
    }

    [UnityTest]
    public IEnumerator SecondPlayerBreaksOneWallAndShootsOverWallsAfterARematch()
    {
        // « Rejouer » recharge la scène : c'est là que le calcul de trajet disparaissait.
        yield return ReloadScene();

        MatchController match = Object.FindAnyObjectByType<MatchController>();
        PlacementSystem placement = Object.FindAnyObjectByType<PlacementSystem>();
        UnitPlacementSystem deploy = Object.FindAnyObjectByType<UnitPlacementSystem>();
        SelectionBar bar = Object.FindAnyObjectByType<SelectionBar>();
        BuildingObject wallPrefab = Prefab(bar.BuildingPrefabs, typeof(WallBuilding));
        UnitObject paladinPrefab = Prefab(bar.UnitPrefabs, typeof(Paladin));
        UnitObject archerPrefab = Prefab(bar.UnitPrefabs, typeof(Archer));
        GameRules rules = match.Rules;

        match.StartMatch();
        Dictionary<int, List<WallBuilding>> walls = new Dictionary<int, List<WallBuilding>>();
        for (int turn = 0; turn < 4; turn++)
        {
            if (rules.IsAwaitingPlayer) match.ConfirmHandover();
            int player = rules.ActivePlayer;
            if (rules.getPhase() == GameRules.ConstructionPhase)
            {
                walls[player] = EncircleHouse(match, placement, wallPrefab, 3);
                foreach (WallBuilding wall in walls[player]) { wall.SetHpMax(TestWallHp); wall.SetHp(TestWallHp); }
            }
            else
            {
                Money money = match.GetPlayer(player).Money;
                Assert.IsTrue(match.GetPlayer(player).Army.TryRecruit(paladinPrefab, money));
                Assert.IsTrue(match.GetPlayer(player).Army.TryRecruit(archerPrefab, money));
            }
            match.Timers.SkipPhase();
        }

        // Attaque du joueur 1 : on laisse filer le chrono jusqu'à la fin.
        if (rules.IsAwaitingPlayer) match.ConfirmHandover();
        Assert.AreEqual(1, rules.ActivePlayer);
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());
        match.Timers.Tick(1000f);

        // Attaque du joueur 2 sur le village du joueur 1.
        yield return WaitForHandover(rules, 2);
        match.ConfirmHandover();
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());
        Assert.AreEqual(1, match.ViewedPlayer);
        Assert.IsNotNull(PathfinderLocator.Current, "Pas de calcul de trajet pendant l'attaque du joueur 2.");

        BuildingObject house = match.GetPlayer(1).Village.FindCentral();
        int houseHp = house.GetHp();
        UnitObject paladin = Deploy(deploy, paladinPrefab, new Vector2(5.21f, 20.37f));
        UnitObject archer = Deploy(deploy, archerPrefab, new Vector2(5.21f, 21.47f));

        bool archerTargetedWall = false;
        bool paladinTargetedWall = false;
        for (float time = 0f; time < 12f && (paladin.Target != house || !paladin.IsInRange(house) || house.GetHp() == houseHp); time += Time.deltaTime)
        {
            if (archer.Target is WallBuilding) archerTargetedWall = true;
            if (paladin.Target is WallBuilding) paladinTargetedWall = true;
            yield return null;
        }

        int ruined = 0, damaged = 0;
        foreach (WallBuilding wall in walls[1])
        {
            if (!wall.IsAlive) ruined++;
            else if (wall.GetHp() < TestWallHp) damaged++;
        }

        Assert.IsTrue(paladinTargetedWall, "Le Paladin doit percer un rempart pour atteindre la Maison encerclée.");
        Assert.AreEqual(1, ruined, "Un seul rempart percé.");
        Assert.AreEqual(0, damaged, "Les autres remparts sont intacts.");
        Assert.Less(house.GetHp(), houseHp, "La Maison du joueur 1 n'a pas été touchée.");
        Assert.AreSame(house, paladin.Target);
        Assert.IsFalse(archerTargetedWall, "L'Archer a la portée : il tire par-dessus les remparts.");
        Assert.Less(archer.transform.position.x, 15f, "L'Archer ne traverse pas les remparts.");
    }

    // ------------------------------------------------------------------
    // Combat du menu
    // ------------------------------------------------------------------

    [UnityTest]
    public IEnumerator MenuTroopsNeverWalkThroughStandingWalls()
    {
        yield return ReloadScene(); // le menu après « Retour au menu »
        MenuBattle battle = Object.FindAnyObjectByType<MenuBattle>();
        Assert.IsNotNull(battle);
        GridManager grid = GridManager.Instance;
        Time.timeScale = 2f;

        for (int frame = 0; frame < 300 && !battle.IsRunning; frame++) yield return null;
        Assert.IsTrue(battle.IsRunning);
        Assert.IsNotNull(PathfinderLocator.Current);

        // Attend que le village soit construit et les premières troupes arrivées.
        List<WallBuilding> walls = new List<WallBuilding>();
        for (float time = 0f; time < 10f; time += Time.unscaledDeltaTime)
        {
            walls.Clear();
            int attackers = 0;
            foreach (Combattant combatant in Combattant.All)
            {
                if (combatant is WallBuilding wall && wall.TeamId == MenuBattle.VillageTeam) walls.Add(wall);
                if (combatant is UnitObject && combatant.TeamId == MenuBattle.AttackerTeam) attackers++;
            }
            if (walls.Count > 0 && attackers >= 6) break;
            yield return null;
        }
        Assert.Greater(walls.Count, 0);
        foreach (WallBuilding wall in walls)
            Assert.IsTrue(grid.TryGetBuildingCell(wall, out _), "Les remparts du menu doivent être sur la grille.");

        // Pendant la première vague, aucune troupe ne se tient sur la case d'un rempart debout.
        int checks = 0;
        for (float time = 0f; time < 8f; time += Time.unscaledDeltaTime)
        {
            HashSet<Vector3Int> standing = new HashSet<Vector3Int>();
            foreach (WallBuilding wall in walls)
                if (wall != null && wall.IsAlive && grid.TryGetBuildingCell(wall, out Vector3Int cell)) standing.Add(cell);

            foreach (Combattant combatant in Combattant.All)
            {
                if (!(combatant is UnitObject unit) || unit.TeamId != MenuBattle.AttackerTeam || unit.IsDead()) continue;
                Vector3Int cell = grid.Grid.WorldToCell(unit.transform.position);
                Assert.IsFalse(standing.Contains(cell), unit.name + " marche sur un rempart en " + cell);
                checks++;
            }
            yield return null;
        }
        Assert.Greater(checks, 0);

        // Lancer la partie libère la grille : la Maison du joueur 1 est posée.
        Time.timeScale = 1f;
        MatchController match = Object.FindAnyObjectByType<MatchController>();
        match.StartMatch();
        Assert.IsFalse(battle.IsRunning);
        Assert.IsNotNull(match.GetPlayer(1).Village.FindCentral());
        Assert.IsNotNull(match.GetPlayer(2).Village.FindCentral());
    }
}
#endif
