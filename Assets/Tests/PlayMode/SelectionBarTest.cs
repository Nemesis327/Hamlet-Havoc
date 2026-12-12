using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>Onglets de la barre de sélection : classement des prefabs et onglets proposés selon la phase.</summary>
public class SelectionBarTest
{
    private GameObject manager;
    private GameObject barObject;
    private GameObject prefabs;
    private GameRules rules;
    private GameTimers timers;
    private SelectionBar bar;
    private DefenseBuilding cannon;
    private WallBuilding wall;
    private TrapBuilding bomb;
    private BaseBuilding farm;
    private TrainingBuilding dojo;
    private Paladin paladin;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        manager = new GameObject("Game Manager");
        rules = manager.AddComponent<GameRules>();
        timers = manager.AddComponent<GameTimers>();
        rules.setMaxRounds(5);

        // Modèles inactifs : ils ne participent pas au combat.
        prefabs = new GameObject("Prefabs");
        prefabs.SetActive(false);
        cannon = Create<DefenseBuilding>("Canon");
        wall = Create<WallBuilding>("Rempart");
        bomb = Create<TrapBuilding>("Bombe");
        farm = Create<BaseBuilding>("Ferme");
        // Un onglet vide est caché : il faut un bâtiment de troupe pour l'onglet « Casernes ».
        dojo = Create<TrainingBuilding>("Dojo");
        paladin = Create<Paladin>("Paladin");

        barObject = new GameObject("Bar", typeof(RectTransform), typeof(Canvas));
        barObject.SetActive(false);
        bar = barObject.AddComponent<SelectionBar>();
        SetField("buildingPrefabs", new BuildingObject[] { cannon, bomb, wall, farm, dojo });
        SetField("unitPrefabs", new UnitObject[] { paladin });
        barObject.SetActive(true);
        yield return null;
        rules.StartGame();
        yield return null;
    }

    [TearDown]
    public void TearDown()
    {
        PlacementCoordinator.Clear();
        Object.DestroyImmediate(barObject);
        Object.DestroyImmediate(prefabs);
        Object.DestroyImmediate(manager);
        CombatState.IsActive = true;
    }

    private T Create<T>(string name) where T : Component
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(prefabs.transform);
        return go.AddComponent<T>();
    }

    private void SetField(string name, object value)
    {
        typeof(SelectionBar).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(bar, value);
    }

    [Test]
    public void EachPrefabGoesToItsTab()
    {
        Assert.AreEqual(SelectionCategory.Defense, SelectionCategories.Of(cannon));
        Assert.AreEqual(SelectionCategory.Defense, SelectionCategories.Of(wall));
        Assert.AreEqual(SelectionCategory.Trap, SelectionCategories.Of(bomb));
        Assert.AreEqual(SelectionCategory.Utility, SelectionCategories.Of(farm));
        Assert.AreEqual(SelectionCategory.Unit, SelectionCategories.Of(paladin));
    }

    [UnityTest]
    public IEnumerator ConstructionShowsEveryTabAndAttackOnlyUnits()
    {
        foreach (SelectionCategory category in System.Enum.GetValues(typeof(SelectionCategory)))
            Assert.IsTrue(bar.IsTabVisible(category), "Construction : " + category);
        Assert.AreEqual(SelectionCategory.Defense, bar.ActiveCategory);

        bar.ShowCategory(SelectionCategory.Utility);
        Assert.AreEqual(SelectionCategory.Utility, bar.ActiveCategory);

        TestTurns.SkipToAttack(rules, timers);
        yield return null;
        Assert.IsTrue(bar.IsTabVisible(SelectionCategory.Unit));
        Assert.IsFalse(bar.IsTabVisible(SelectionCategory.Defense));
        Assert.IsFalse(bar.IsTabVisible(SelectionCategory.Trap));
        Assert.IsFalse(bar.IsTabVisible(SelectionCategory.Utility));
        Assert.AreEqual(SelectionCategory.Unit, bar.ActiveCategory);

        bar.ShowCategory(SelectionCategory.Defense);
        Assert.AreEqual(SelectionCategory.Unit, bar.ActiveCategory, "Onglet caché : non sélectionnable.");

        // Fin des deux attaques : la manche suivante commence en construction.
        timers.Tick(1000f);
        rules.ConfirmPlayerReady();
        timers.Tick(1000f);
        yield return null;
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        Assert.IsTrue(bar.IsTabVisible(SelectionCategory.Trap));
        Assert.AreEqual(SelectionCategory.Defense, bar.ActiveCategory);
    }

    [Test]
    public void ChangingTabDropsAHiddenSelection()
    {
        PlacementCoordinator.SelectBuilding(cannon);
        bar.ShowCategory(SelectionCategory.Trap);
        Assert.IsNull(PlacementCoordinator.SelectedBuilding);
    }
}
