using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Troupes face aux remparts, sur une vraie grille avec le calcul de trajet :
/// contournement quand un passage existe, percée d'un seul rempart quand la cible est encerclée,
/// tir à distance par-dessus les remparts, et l'Ogre qui abat les remparts d'un coup chargé.
/// </summary>
public class WallPathingTest
{
    private const int Size = 20;
    private const int WallHp = 40;
    private const int HouseHp = 1000;

    private readonly List<GameObject> created = new List<GameObject>();
    private readonly List<WallBuilding> walls = new List<WallBuilding>();
    private GridManager manager;
    private bool previousCombatState;

    [SetUp]
    public void SetUp()
    {
        previousCombatState = CombatState.IsActive;
        CombatState.IsActive = true;

        GameObject gridObject = new GameObject("Grid");
        created.Add(gridObject);
        Grid grid = gridObject.AddComponent<Grid>();

        GameObject managerObject = new GameObject("GridManager");
        created.Add(managerObject);
        manager = managerObject.AddComponent<GridManager>();
        Assume.That(GridManager.Instance, Is.SameAs(manager), "Une autre grille est déjà chargée.");
        manager.Initialize(Size, Size, Vector2Int.zero, grid);
        managerObject.AddComponent<HybridPathfinder>();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created)
            if (go != null) Object.DestroyImmediate(go);
        created.Clear();
        walls.Clear();
        foreach (Projectile projectile in Object.FindObjectsByType<Projectile>())
            Object.DestroyImmediate(projectile.gameObject);
        CombatState.IsActive = previousCombatState;
    }

    // ------------------------------------------------------------------
    // Construction de la carte
    // ------------------------------------------------------------------

    private T AddBuilding<T>(int x, int y, int hp) where T : BuildingObject
    {
        GameObject go = new GameObject(typeof(T).Name + " " + x + "," + y);
        go.transform.position = new Vector3(x, y, 0f);
        created.Add(go);
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = Vector2.one;
        box.offset = new Vector2(0.5f, 0.5f);
        T building = go.AddComponent<T>();
        building.SetTeamId(1);
        building.SetSize(Vector2Int.one);
        building.SetHpMax(hp);
        building.SetHp(hp);
        manager.RegisterBuilding(building, new Vector3Int(x, y, 0));
        if (building is WallBuilding wall) walls.Add(wall);
        return building;
    }

    private void AddWall(int x, int y) => AddBuilding<WallBuilding>(x, y, WallHp);

    /// <summary>Anneau de remparts autour de la case (cx, cy).</summary>
    private void Encircle(int cx, int cy)
    {
        for (int x = cx - 1; x <= cx + 1; x++)
        for (int y = cy - 1; y <= cy + 1; y++)
            if (x != cx || y != cy) AddWall(x, y);
    }

    private T AddUnit<T>(int x, int y) where T : UnitObject
    {
        GameObject go = new GameObject(typeof(T).Name);
        go.transform.position = new Vector3(x + 0.5f, y + 0.5f, 0f);
        created.Add(go);
        T unit = go.AddComponent<T>();
        unit.SetTeamId(2);
        unit.SetHpMax(500);
        unit.SetHp(500);
        unit.SetTargetType(TargetType.Both);
        unit.SetSpeed(8f);
        unit.SetAtkOnBuilding(20);
        unit.SetAtkSpeed(0.1f);
        return unit;
    }

    private int RuinedWalls()
    {
        int count = 0;
        foreach (WallBuilding wall in walls)
            if (!wall.IsAlive) count++;
        return count;
    }

    private int DamagedWalls()
    {
        int count = 0;
        foreach (WallBuilding wall in walls)
            if (wall.GetHp() < WallHp) count++;
        return count;
    }

    /// <summary>Laisse tourner le combat ; s'arrête dès que la Maison est touchée. Signale si un rempart a été visé.</summary>
    private IEnumerator RunUntilHit(UnitObject unit, BuildingObject house, float seconds, bool[] targetedWall)
    {
        for (float time = 0f; time < seconds && house.GetHp() == HouseHp; time += Time.deltaTime)
        {
            if (unit.Target is WallBuilding) targetedWall[0] = true;
            yield return null;
        }
    }

    // ------------------------------------------------------------------
    // Tests
    // ------------------------------------------------------------------

    [UnityTest]
    public IEnumerator MeleeUnitWalksAroundWallsWhenThereIsAGap()
    {
        BaseBuilding house = AddBuilding<BaseBuilding>(15, 10, HouseHp);
        // Mur vertical entre l'unité et la Maison, ouvert en bas et en haut.
        for (int y = 4; y <= 16; y++) AddWall(12, y);
        Paladin paladin = AddUnit<Paladin>(3, 10);
        paladin.SetRange(1f);

        bool[] targetedWall = { false };
        yield return RunUntilHit(paladin, house, 10f, targetedWall);

        Assert.Less(house.GetHp(), HouseHp, "La Maison n'a pas été atteinte.");
        Assert.IsFalse(targetedWall[0], "L'unité a visé un rempart alors qu'un passage existait.");
        Assert.AreEqual(0, DamagedWalls());
        Assert.Greater(paladin.transform.position.x, 12f, "L'unité n'est pas passée de l'autre côté du mur.");
    }

    [UnityTest]
    public IEnumerator MeleeUnitBreaksOneWallWhenTheTargetIsEncircled()
    {
        BaseBuilding house = AddBuilding<BaseBuilding>(10, 10, HouseHp);
        Encircle(10, 10);
        Paladin paladin = AddUnit<Paladin>(3, 10);
        paladin.SetRange(1f);

        yield return null;
        yield return null;
        Assert.IsInstanceOf<WallBuilding>(paladin.Target, "La Maison est encerclée : il faut percer un rempart.");

        bool[] targetedWall = { false };
        yield return RunUntilHit(paladin, house, 10f, targetedWall);

        Assert.Less(house.GetHp(), HouseHp, "La Maison n'a pas été atteinte après la percée.");
        Assert.AreEqual(1, RuinedWalls(), "Un seul rempart doit être détruit.");
        Assert.AreEqual(1, DamagedWalls(), "Les autres remparts ne doivent pas être touchés.");
        // Le rempart percé est celui du chemin le plus court : le côté gauche, face à l'unité.
        foreach (WallBuilding wall in walls)
            if (!wall.IsAlive) Assert.AreEqual(9f, wall.transform.position.x, 0.01f);
    }

    [UnityTest]
    public IEnumerator RangedUnitShootsOverWallsWhenInRange()
    {
        BaseBuilding house = AddBuilding<BaseBuilding>(12, 10, HouseHp);
        Encircle(12, 10);
        Archer archer = AddUnit<Archer>(2, 10);
        archer.SetRange(5f);

        bool[] targetedWall = { false };
        yield return RunUntilHit(archer, house, 10f, targetedWall);

        Assert.Less(house.GetHp(), HouseHp, "L'Archer n'a pas tiré sur la Maison par-dessus les remparts.");
        Assert.IsFalse(targetedWall[0], "L'Archer a visé un rempart alors que la Maison était à sa portée.");
        Assert.AreEqual(0, DamagedWalls());
        Assert.Less(archer.transform.position.x, 11f, "L'Archer ne doit pas traverser les remparts.");
    }

    [UnityTest]
    public IEnumerator UnitIgnoresWallsWhenAReachableBuildingExists()
    {
        // Maison encerclée tout près, ferme accessible plus loin : on va à la ferme, sans toucher aux remparts.
        BaseBuilding enclosed = AddBuilding<BaseBuilding>(6, 10, HouseHp);
        Encircle(6, 10);
        BaseBuilding farm = AddBuilding<BaseBuilding>(16, 3, HouseHp);
        Paladin paladin = AddUnit<Paladin>(2, 10);
        paladin.SetRange(1f);

        yield return null;
        yield return null;
        Assert.AreSame(farm, paladin.Target);
        Assert.AreEqual(HouseHp, enclosed.GetHp());
    }

    /// <summary>Anneau de remparts à <paramref name="radius"/> cases de (cx, cy) (2 = 5x5 sans l'intérieur).</summary>
    private void Ring(int cx, int cy, int radius)
    {
        for (int x = cx - radius; x <= cx + radius; x++)
        for (int y = cy - radius; y <= cy + radius; y++)
            if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(y - cy)) == radius) AddWall(x, y);
    }

    private Ogre AddOgre(int x, int y)
    {
        Ogre ogre = AddUnit<Ogre>(x, y);
        ogre.SetTargetType(TargetType.Building);
        ogre.SetRange(1f);
        ogre.SetChargeDuration(2f);
        return ogre;
    }

    [UnityTest]
    public IEnumerator OgreChargesTwoSecondsThenSmashesTheWall()
    {
        BaseBuilding house = AddBuilding<BaseBuilding>(10, 10, HouseHp);
        Encircle(10, 10);
        Ogre ogre = AddOgre(3, 10);

        for (float time = 0f; time < 5f && !ogre.IsCharging; time += Time.deltaTime)
            yield return null;
        Assert.IsTrue(ogre.IsCharging, "L'Ogre doit charger devant le rempart qui encercle la Maison.");
        float start = Time.time;
        Vector3 chargePosition = ogre.transform.position;

        yield return new WaitForSeconds(1.5f);
        Assert.IsTrue(ogre.IsCharging, "La charge dure 2 s.");
        Assert.AreEqual(0, DamagedWalls(), "Pendant la charge, le rempart n'est pas touché.");
        Assert.Less(Vector3.Distance(chargePosition, ogre.transform.position), 0.01f, "L'Ogre ne bouge pas pendant la charge.");

        while (Time.time - start < 3f && RuinedWalls() == 0)
            yield return null;
        Assert.AreEqual(1, RuinedWalls(), "Le rempart doit tomber d'un seul coup à la fin de la charge.");
        Assert.AreEqual(2f, Time.time - start, 0.3f);
        Assert.AreEqual(1, DamagedWalls(), "Les autres remparts ne doivent pas être touchés.");

        bool[] targetedWall = { false };
        yield return RunUntilHit(ogre, house, 10f, targetedWall);
        Assert.Less(house.GetHp(), HouseHp, "La Maison n'a pas été atteinte après la percée.");
    }

    [UnityTest]
    public IEnumerator OgreKeepsBreakingWallsUntilTheTargetIsReachable()
    {
        BaseBuilding house = AddBuilding<BaseBuilding>(10, 10, HouseHp);
        Ring(10, 10, 1);
        Ring(10, 10, 2);
        Ogre ogre = AddOgre(3, 10);

        bool[] targetedWall = { false };
        yield return RunUntilHit(ogre, house, 15f, targetedWall);

        Assert.Less(house.GetHp(), HouseHp, "La Maison n'a pas été atteinte derrière deux anneaux de remparts.");
        Assert.AreEqual(2, RuinedWalls(), "Un rempart abattu par anneau.");
        Assert.AreEqual(2, DamagedWalls(), "L'Ogre ne frappe pas les remparts sans les abattre.");
    }
}
