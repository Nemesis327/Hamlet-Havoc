#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Simulateur de la partie en ligne dans la vraie scène, avec les vrais prefabs :
/// vérification des villages et des armées, manche rejouée à l'identique, pose automatique, serveur HTTP.
/// </summary>
public class MatchSimulatorTest
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private MatchSimulator simulator;
    private int frameRate, vSync;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        // Comme SimulationServer : images aussi rapides que possible, sinon une manche dure son vrai temps.
        frameRate = Application.targetFrameRate;
        vSync = QualitySettings.vSyncCount;
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 0;
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        simulator = MatchSimulator.Find();
        Assert.IsNotNull(simulator);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        Time.captureDeltaTime = 0f;
        Application.targetFrameRate = frameRate;
        QualitySettings.vSyncCount = vSync;
        CombatState.IsActive = true;

        // La scène du jeu ne doit pas rester chargée : les tests suivants compteraient ses bâtiments.
        Scene loaded = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("MatchSimulatorTest"));
        yield return SceneManager.UnloadSceneAsync(loaded);
    }

    private IEnumerator Reload()
    {
        yield return MatchSimulator.ReloadScene();
        simulator = MatchSimulator.Find();
    }

    private static VillageBuildingData Entry(string name, int x, int y) =>
        new VillageBuildingData { prefabName = name, cell = new Vector2Int(x, y), hasCell = true };

    /// <summary>Village de test, loin du centre (où la Maison est posée d'office).</summary>
    private static VillageData TestVillage()
    {
        GridManager grid = GridManager.Instance;
        int x = grid.Origin.x, y = grid.Origin.y;
        return new VillageData
        {
            buildings = new[]
            {
                Entry("Canon", x + 4, y + 4), Entry("Ferme", x + 4, y + 12),
                Entry("Banque", x + 12, y + 4), Entry("Canon", x + 30, y + 30)
            }
        };
    }

    private int Price(string name) => simulator.Building(name).GetPrice();

    // ------------------------------------------------------------------ village

    [UnityTest]
    public IEnumerator AValidVillageGetsItsHouseItsCostAndItsFood()
    {
        yield return Reload();
        ResultatVillage result = simulator.Village(new DemandeVillage { argent = 1000, nouveau = TestVillage() });

        Assert.IsTrue(result.ok, result.raison);
        Assert.AreEqual(2 * Price("Canon") + Price("Ferme") + Price("Banque"), result.cout);
        Assert.AreEqual(5, result.village.buildings.Length, "La Maison est ajoutée.");
        int farmFood = ((BaseBuilding)simulator.Building("Ferme")).GetFoodPerRound();
        Assert.AreEqual(simulator.Settings.GetPreparationFood(1, farmFood, false), result.nourriture);
        Assert.AreEqual(farmFood, result.capaciteFermes);
    }

    [UnityTest]
    public IEnumerator SendingTheSameVillageAgainCostsNothing()
    {
        yield return Reload();
        VillageData first = simulator.Village(new DemandeVillage { argent = 1000, nouveau = TestVillage() }).village;
        yield return Reload();
        ResultatVillage again = simulator.Village(new DemandeVillage { argent = 0, ancien = first, nouveau = first });
        Assert.IsTrue(again.ok, again.raison);
        Assert.AreEqual(0, again.cout);
    }

    [UnityTest]
    public IEnumerator InvalidVillagesAreRefused()
    {
        GridManager grid = GridManager.Instance;
        VillageData overlapping = new VillageData { buildings = new[] { Entry("Canon", grid.Origin.x + 4, grid.Origin.y + 4), Entry("Ferme", grid.Origin.x + 4, grid.Origin.y + 4) } };
        VillageData unknown = new VillageData { buildings = new[] { Entry("Château", grid.Origin.x + 4, grid.Origin.y + 4) } };
        VillageData outside = new VillageData { buildings = new[] { Entry("Canon", grid.Origin.x - 10, grid.Origin.y) } };

        foreach (VillageData village in new[] { overlapping, unknown, outside })
        {
            yield return Reload();
            Assert.IsFalse(simulator.Village(new DemandeVillage { argent = 100000, nouveau = village }).ok);
        }

        yield return Reload();
        ResultatVillage tooExpensive = simulator.Village(new DemandeVillage { argent = 10, nouveau = TestVillage() });
        Assert.IsFalse(tooExpensive.ok);
        StringAssert.Contains("argent", tooExpensive.raison);
    }

    // ------------------------------------------------------------------ armée

    [UnityTest]
    public IEnumerator AnArmyMustBeKnownAndAffordable()
    {
        yield return null;
        int archer = simulator.Unit("Archer Variant").GetPrice();
        Assert.IsTrue(simulator.Army(new DemandeArmee { nourriture = 2 * archer, unites = new[] { "Archer Variant", "Archer Variant" } }).ok);
        Assert.IsFalse(simulator.Army(new DemandeArmee { nourriture = 2 * archer - 1, unites = new[] { "Archer Variant", "Archer Variant" } }).ok);
        Assert.IsFalse(simulator.Army(new DemandeArmee { nourriture = 10000, unites = new[] { "Dragon" } }).ok);
    }

    [UnityTest]
    public IEnumerator LockedUnitsNeedTheArenasOfTheVillage()
    {
        yield return null;
        UnitObject ninja = simulator.Unit("Ninja Variant");
        Assert.IsNotNull(ninja);
        Assert.Greater(ninja.RequiredArenas, 0);
        VillageData arenas = new VillageData { buildings = new VillageBuildingData[ninja.RequiredArenas] };
        for (int i = 0; i < arenas.buildings.Length; i++) arenas.buildings[i] = Entry("Arene", 4 + 8 * i, 4);
        VillageData missingOne = new VillageData { buildings = new VillageBuildingData[ninja.RequiredArenas - 1] };
        System.Array.Copy(arenas.buildings, missingOne.buildings, missingOne.buildings.Length);

        string[] army = { "Ninja Variant" };
        Assert.IsFalse(simulator.Army(new DemandeArmee { nourriture = 10000, unites = army }).ok, "Sans village : aucune arène.");
        ResultatArmee refused = simulator.Army(new DemandeArmee { nourriture = 10000, unites = army, village = missingOne });
        Assert.IsFalse(refused.ok);
        StringAssert.Contains("arène", refused.raison);
        Assert.IsTrue(simulator.Army(new DemandeArmee { nourriture = 10000, unites = army, village = arenas }).ok);
    }

    // ------------------------------------------------------------------ manche

    private DemandeManche Round(string[] army1, Pose[] poses1, string[] army2)
    {
        VillageData village = simulator.Village(new DemandeVillage { argent = 100000, nouveau = TestVillage() }).village;
        return new DemandeManche
        {
            graine = 1234, dureeAttaque = 90f, dureePoses = 30f,
            joueurs = new[]
            {
                new JoueurManche { village = village, armee = army1, poses = poses1 },
                new JoueurManche { village = village, armee = army2, poses = new Pose[0] }
            }
        };
    }

    private static string[] StrongArmy()
    {
        List<string> army = new List<string>();
        for (int i = 0; i < 6; i++) army.Add("Paladin Variant");
        for (int i = 0; i < 6; i++) army.Add("Archer Variant");
        return army.ToArray();
    }

    private IEnumerator Simulate(DemandeManche request, ResultatManche result)
    {
        yield return Reload();
        IEnumerator steps = simulator.Round(request, result);
        while (steps.MoveNext()) yield return steps.Current;
    }

    [UnityTest]
    public IEnumerator TheSameRoundGivesTheSameResult()
    {
        yield return Reload();
        GridManager grid = GridManager.Instance;
        Vector3 corner = grid.Grid.GetCellCenterWorld(new Vector3Int(grid.Origin.x + 1, grid.Origin.y + 1, 0));
        Pose[] poses = { new Pose { unite = "Paladin Variant", x = corner.x, y = corner.y, t = 0f }, new Pose { unite = "Archer Variant", x = corner.x, y = corner.y, t = 2.5f } };
        DemandeManche request = Round(StrongArmy(), poses, new string[0]);

        ResultatManche first = new ResultatManche();
        yield return Simulate(request, first);
        ResultatManche second = new ResultatManche();
        yield return Simulate(request, second);

        Assert.AreEqual(1, first.vainqueur, "Le joueur 2 n'a pas d'armée.");
        Assert.Greater(first.attaques[0].detruits, 0);
        Assert.AreEqual(0, first.attaques[1].detruits);
        Assert.AreEqual(JsonUtility.ToJson(first), JsonUtility.ToJson(second), "Même entrée, même résultat.");
        int bank = ((BaseBuilding)simulator.Building("Banque")).GetMoneyPerRound();
        Assert.AreEqual(simulator.Settings.GetRoundMoney(bank, false), first.economie[0].argentGagne,
            "Le vainqueur, jamais attaqué, touche sa banque entière.");
    }

    [UnityTest]
    public IEnumerator TroopsNotPlacedInTimeArePlacedAutomatically()
    {
        yield return Reload();
        ResultatManche result = new ResultatManche();
        yield return Simulate(Round(StrongArmy(), new Pose[0], new string[0]), result);
        Assert.Greater(result.attaques[0].detruits, 0, "Les troupes posées d'office attaquent.");
    }

    [UnityTest]
    public IEnumerator PosesInTheForbiddenZoneAreIgnored()
    {
        yield return Reload();
        DemandeManche request = Round(new[] { "Paladin Variant" }, new Pose[0], new string[0]);
        VillageBuildingData canon = request.joueurs[1].village.buildings[0];
        Vector3 onCanon = GridManager.Instance.Grid.GetCellCenterWorld(new Vector3Int(canon.cell.x, canon.cell.y, 0));
        request.joueurs[0].poses = new[] { new Pose { unite = "Paladin Variant", x = onCanon.x, y = onCanon.y, t = 0f } };
        request.dureePoses = 30f;
        request.dureeAttaque = 1f; // l'attaque se termine avant la pose automatique

        ResultatManche result = new ResultatManche();
        yield return Simulate(request, result);
        Assert.AreEqual(0, result.attaques[0].detruits, "La troupe posée sur un Canon est refusée.");
    }

    // ------------------------------------------------------------------ serveur HTTP

    [UnityTest]
    public IEnumerator TheHttpServerAnswersWithTheServiceJsonNames()
    {
        GameObject go = new GameObject("Simulation Server (test)");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<SimulationServer>();
        yield return null;
        try
        {
            using (UnityWebRequest version = UnityWebRequest.Get("http://127.0.0.1:8082/version"))
            {
                yield return version.SendWebRequest();
                Assert.AreEqual(UnityWebRequest.Result.Success, version.result, version.error);
                StringAssert.Contains("\"argentDepart\":", version.downloadHandler.text);
            }

            // JSON écrit comme le service .NET (camelCase, raison à null).
            const string army = "{\"nourriture\":10,\"unites\":[\"Dragon\"]}";
            using (UnityWebRequest request = new UnityWebRequest("http://127.0.0.1:8082/armee", "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(army));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                yield return request.SendWebRequest();
                Assert.AreEqual(200, request.responseCode);
                ResultatArmee result = JsonUtility.FromJson<ResultatArmee>(request.downloadHandler.text);
                Assert.IsFalse(result.ok);
                StringAssert.Contains("Dragon", result.raison);
            }
        }
        finally
        {
            Object.Destroy(go);
        }
    }
}
#endif
