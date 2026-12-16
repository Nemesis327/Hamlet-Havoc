#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Client de la partie en ligne dans la vraie scène : les messages du serveur sont appliqués (village, argent, armée,
/// tour), les choix du joueur partent au serveur, la pose automatique et la fin de partie suivent le serveur.
/// Le serveur est remplacé par une liste des messages envoyés.
/// </summary>
public class OnlineMatchTest
{
    private const string ScenePath = "Assets/Scenes/SampleScene.unity";
    private MatchSimulator scene;
    private OnlineMatch online;
    private readonly List<object> sent = new List<object>();

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;
        yield return null;
        scene = MatchSimulator.Find();
        Assert.IsNotNull(scene);
        sent.Clear();
        online = new OnlineMatch(scene, sent.Add);
        online.Handle(new ServerMessage { type = "partie_trouvee", numero = 2, adversaire = new JoueurPublic { pseudo = "Bob" } });
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        online.Dispose();
        Time.timeScale = 1f;
        Scene loaded = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(SceneManager.CreateScene("OnlineMatchTest"));
        yield return SceneManager.UnloadSceneAsync(loaded);
    }

    private static VillageBuildingData Entry(string name, int x, int y) =>
        new VillageBuildingData { prefabName = name, cell = new Vector2Int(x, y), hasCell = true };

    private static VillageData Village(params VillageBuildingData[] buildings) => new VillageData { buildings = buildings };

    private static VillageData TestVillage()
    {
        GridManager grid = GridManager.Instance;
        return Village(Entry("Canon", grid.Origin.x + 4, grid.Origin.y + 4), Entry("Ferme", grid.Origin.x + 4, grid.Origin.y + 12));
    }

    private static ServerMessage Phase(string phase, float seconds = 60f) => new ServerMessage
    {
        type = "phase", phase = phase, manche = 2, secondes = seconds, victoires = new[] { 1, 0 }
    };

    private MatchController.Player Me => scene.Match.GetPlayer(1);

    private static List<string> Names(PlayerVillage village) =>
        village.GetBuildings().Select(b => VillageSerializer.CleanName(b.name)).OrderBy(n => n).ToList();

    [UnityTest]
    public IEnumerator ConstructionShowsTheServerVillageAndSendsItWhenReady()
    {
        ServerMessage phase = Phase(OnlineMatch.Construction);
        phase.argent = 700;
        phase.village = TestVillage();
        online.Handle(phase);
        yield return null;

        GameRules rules = scene.Match.Rules;
        Assert.IsTrue(rules.isPlaying());
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase());
        Assert.AreEqual(MatchController.State.Playing, scene.Match.CurrentState, "Pas d'écran de transition en ligne.");
        Assert.AreEqual(2, rules.getRound());
        Assert.AreEqual(0, rules.GetWins(1), "Le joueur local est le joueur 2 du serveur.");
        Assert.AreEqual(1, rules.GetWins(2));
        Assert.AreEqual(700, Me.Money.getBuildingMoney());
        CollectionAssert.IsSubsetOf(new[] { "Canon", "Ferme" }, Names(Me.Village));
        Assert.IsNotNull(Me.Village.FindCentral(), "La Maison est ajoutée si elle manque.");

        scene.Match.Timers.SkipPhase(); // bouton « Prêt »
        MessageVillage message = sent.OfType<MessageVillage>().Single();
        CollectionAssert.AreEquivalent(Names(Me.Village), message.village.buildings.Select(b => b.prefabName).ToList());
        Assert.IsTrue(online.Waiting);

        scene.Match.Timers.SkipPhase();
        Assert.AreEqual(1, sent.OfType<MessageVillage>().Count(), "Envoyé une seule fois.");
        Assert.AreEqual(GameRules.ConstructionPhase, rules.getPhase(), "Le tour ne change que sur ordre du serveur.");
    }

    [UnityTest]
    public IEnumerator TheVillageIsSentByItselfWhenTimeRunsOut()
    {
        ServerMessage phase = Phase(OnlineMatch.Construction, 1f);
        phase.argent = 100;
        online.Handle(phase);
        for (float end = Time.realtimeSinceStartup + 5f; sent.Count == 0 && Time.realtimeSinceStartup < end;)
        {
            online.Update(); // appelée chaque image par OnlineScreens
            yield return null;
        }
        Assert.AreEqual(1, sent.OfType<MessageVillage>().Count());
    }

    [UnityTest]
    public IEnumerator TheArmyPhaseSetsFoodAndSendsTheBoughtTroops()
    {
        UnitObject archer = scene.Unit("Archer Variant");
        ServerMessage phase = Phase(OnlineMatch.Army);
        phase.argent = 50;
        phase.nourriture = 3 * archer.GetPrice();
        phase.village = TestVillage();
        online.Handle(phase);
        yield return null;

        Assert.AreEqual(GameRules.PreparationPhase, scene.Match.Rules.getPhase());
        Assert.AreEqual(3 * archer.GetPrice(), Me.Money.GetFood());
        Assert.AreEqual(50, Me.Money.getBuildingMoney());

        Assert.AreEqual(2, online.LoadArmyPreset(new[] { "Archer Variant", "Archer Variant" }));
        Assert.AreEqual(2, online.LoadArmyPreset(new[] { "Archer Variant", "Archer Variant" }), "Le préréglage remplace l'armée.");
        Assert.AreEqual(archer.GetPrice(), Me.Money.GetFood());

        online.EndPhase();
        CollectionAssert.AreEqual(new[] { "Archer Variant", "Archer Variant" }, sent.OfType<MessageArmee>().Single().unites);
    }

    [UnityTest]
    public IEnumerator TheAttackShowsTheHiddenEnemyVillageAndDeploysTheRestAtRandom()
    {
        ServerMessage phase = Phase(OnlineMatch.Attack, 90f);
        phase.villageAdverse = TestVillage();
        phase.armee = new[] { "Archer Variant", "Archer Variant", "Paladin Variant" };
        phase.poses = new[] { new Pose { unite = "Paladin Variant" } }; // déjà posé avant une coupure
        phase.secondesPoses = 0.2f;
        phase.graine = 42;
        online.Handle(phase);
        yield return null;

        Assert.AreEqual(GameRules.AttackPhase, scene.Match.Rules.getPhase());
        Assert.AreEqual(2, scene.Match.ViewedPlayer, "Le village de l'adversaire est affiché.");
        Assert.AreEqual(2, TrapBuilding.HiddenTeam, "Ses bombes sont cachées.");
        CollectionAssert.IsSubsetOf(new[] { "Canon", "Ferme" }, Names(scene.Match.GetPlayer(2).Village));
        Assert.AreEqual(2, Me.Army.getNumberOfUnitsInInventory(), "Le Paladin déjà posé n'est pas rendu.");

        for (float end = Time.realtimeSinceStartup + 5f; Me.Army.getNumberOfUnitsInInventory() > 0 && Time.realtimeSinceStartup < end;)
        {
            online.Update();
            yield return null;
        }
        Assert.AreEqual(0, Me.Army.getNumberOfUnitsInInventory());
        Assert.AreEqual(2, Combattant.All.OfType<UnitObject>().Count(u => u.TeamId == 1), "Troupes restantes posées au hasard.");
        Assert.IsFalse(sent.OfType<MessagePose>().Any(), "La pose automatique est refaite par le serveur, pas envoyée.");
    }

    [UnityTest]
    public IEnumerator AVillagePresetCostsWhatTheServerWillCount()
    {
        ServerMessage phase = Phase(OnlineMatch.Construction);
        phase.argent = 10;
        online.Handle(phase);
        yield return null;

        StringAssert.Contains("argent", online.LoadVillagePreset(TestVillage()));

        int cost = scene.Building("Canon").GetPrice() + scene.Building("Ferme").GetPrice();
        phase.argent = cost + 5;
        online.Handle(phase);
        yield return null;
        Assert.IsNull(online.LoadVillagePreset(TestVillage()));
        Assert.AreEqual(5, Me.Money.getBuildingMoney());
        CollectionAssert.IsSubsetOf(new[] { "Canon", "Ferme" }, Names(Me.Village));
    }

    [UnityTest]
    public IEnumerator ForfeitingFromThePauseTellsTheServerWhichEndsTheGame()
    {
        online.Handle(Phase(OnlineMatch.Construction));
        yield return null;

        scene.Match.Forfeit();
        Assert.AreEqual("abandon", sent.OfType<MessageSimple>().Single().type);

        online.Handle(new ServerMessage { type = "partie_finie", vainqueur = 1, raison = "abandon" });
        Assert.IsTrue(online.Finished);
        Assert.AreEqual(2, online.Winner, "Le joueur 1 du serveur est l'adversaire.");
        Assert.AreEqual(1, sent.Count, "Pas de second abandon.");
    }

    [UnityTest]
    public IEnumerator TheServerEndsTheGameAndRoundsAreSummed()
    {
        online.Handle(Phase(OnlineMatch.Construction));
        yield return null;

        online.Handle(new ServerMessage
        {
            type = "manche_finie", manche = 2, vainqueur = 2, victoires = new[] { 1, 3 },
            attaques = new[]
            {
                new ResultatAttaque { badges = 1, pourcent = 40, detruits = 2, total = 5, instant = 30f },
                new ResultatAttaque { badges = 3, pourcent = 100, detruits = 5, total = 5, maison = true, instant = 50f }
            }
        });
        StringAssert.Contains("gagnée", online.Rounds.Single());
        StringAssert.Contains("Vous 3 badges (100 %)", online.Rounds.Single());

        // Tableau de l'écran de fin (GameOverScreen), vu du joueur local (joueur 1).
        MatchController.RoundRecord round = scene.Match.Rounds.Single();
        Assert.AreEqual(2, round.Number);
        Assert.AreEqual(1, round.Winner);
        Assert.AreEqual(3, round.Score.GetBadges(1));
        Assert.AreEqual(40, round.Score.GetPercent(2));
        Assert.AreEqual(3, scene.Match.Rules.GetWins(1));
        Assert.AreEqual(1, scene.Match.Rules.GetWins(2));

        online.Handle(new ServerMessage { type = "partie_finie", vainqueur = 2, raison = "victoire" });
        Assert.IsTrue(online.Finished);
        Assert.AreEqual(1, online.Winner);
        Assert.IsFalse(scene.Match.Rules.isPlaying());
        Assert.AreEqual(MatchController.State.GameOver, scene.Match.CurrentState);
        Assert.IsFalse(sent.Any(), "Une fin décidée par le serveur ne lui renvoie rien.");
    }
}
#endif
