using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Partie 1v1 complète avec le MatchController : un BO5 joué du début à la victoire, avec une manche nulle rejouée.
/// Vérifie à chaque tour le joueur actif, le village affiché (le sien en construction, celui du défenseur en attaque),
/// l'écran de transition, le combat, le retrait des troupes, la bombe cachée, l'économie et le résultat des manches.
/// </summary>
public class FullMatchTest
{
    private GameObject manager;
    private GameRules rules;
    private GameTimers timers;
    private MatchController match;
    private readonly List<GameObject> created = new List<GameObject>();

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        manager = new GameObject("Game Manager");
        rules = manager.AddComponent<GameRules>();
        timers = manager.AddComponent<GameTimers>();
        rules.setMaxRounds(5);
        match = manager.AddComponent<MatchController>();
        yield return null;
        yield return null; // Start du MatchController (menu)
    }

    [TearDown]
    public void TearDown()
    {
        UnitPlacementSystem.RemoveAllTroops();
        for (int id = 1; id <= 2; id++)
        {
            MatchController.Player player = match.GetPlayer(id);
            if (player == null) continue;
            if (player.Village != null) Object.DestroyImmediate(player.Village.gameObject);
            if (player.Money != null) Object.DestroyImmediate(player.Money.gameObject);
        }
        foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
        created.Clear();
        Object.DestroyImmediate(manager);
        Time.timeScale = 1f;
        CombatState.IsActive = true;
    }

    // ------------------------------------------------------------------
    // Villages de test
    // ------------------------------------------------------------------

    private T AddBuilding<T>(int player, string name, Vector3 position, bool central = false) where T : BuildingObject
    {
        GameObject go = new GameObject(name);
        go.SetActive(false); // le sprite doit exister avant l'Awake (bombe)
        go.transform.SetParent(match.GetPlayer(player).Village.transform, false);
        go.transform.position = position;
        go.AddComponent<SpriteRenderer>().sprite = SpriteFactory.Square;
        T building = go.AddComponent<T>();
        building.SetTeamId(player);
        building.SetHpMax(50);
        building.SetHp(50);
        building.SetCentral(central);
        building.SetSize(Vector2Int.one);
        go.SetActive(true);
        return building;
    }

    private BuildingObject House(int player) => match.GetPlayer(player).Village.FindCentral();

    private BuildingObject Farm(int player)
    {
        foreach (BuildingObject building in match.GetPlayer(player).Village.GetBuildings())
            if (building.name == "Ferme") return building;
        return null;
    }

    private void BuildVillages()
    {
        for (int id = 1; id <= 2; id++)
        {
            AddBuilding<BaseBuilding>(id, "Maison", new Vector3(0f, 0f, 0f), true);
            AddBuilding<BaseBuilding>(id, "Ferme", new Vector3(5f, 0f, 0f));
            AddBuilding<BaseBuilding>(id, "Atelier", new Vector3(-5f, 0f, 0f));
            AddBuilding<WallBuilding>(id, "Rempart", new Vector3(0f, 5f, 0f));
        }
        AddBuilding<TrapBuilding>(1, "Bombe", new Vector3(10f, 10f, 0f));
    }

    // ------------------------------------------------------------------
    // Déroulement
    // ------------------------------------------------------------------

    /// <summary>Vérifie l'affichage du tour en cours puis confirme la transition.</summary>
    private void CheckTurnAndConfirm()
    {
        int player = rules.ActivePlayer;
        bool attack = rules.getPhase() == GameRules.AttackPhase;
        int viewed = attack ? GameRules.Opponent(player) : player;

        Assert.AreEqual(MatchController.State.Handover, match.CurrentState, "Écran de transition avant le tour du joueur " + player);
        Assert.IsFalse(CombatState.IsActive, "Pas de combat pendant la transition.");
        Assert.AreEqual(viewed, match.ViewedPlayer, "Village affiché");
        Assert.IsTrue(match.GetPlayer(viewed).Village.IsShown);
        Assert.IsFalse(match.GetPlayer(GameRules.Opponent(viewed)).Village.IsShown, "L'autre village est caché.");

        match.ConfirmHandover();
        Assert.AreEqual(MatchController.State.Playing, match.CurrentState);
        Assert.AreEqual(attack, CombatState.IsActive, "Combat seulement pendant l'attaque.");
    }

    /// <summary>Construction et préparation des deux joueurs, jusqu'à la première attaque (confirmée).</summary>
    private IEnumerator PlayBuildAndPreparation(Dictionary<int, int> foodGiven)
    {
        for (int turn = 0; turn < 4; turn++)
        {
            if (rules.IsAwaitingPlayer) CheckTurnAndConfirm();
            Assert.AreEqual(rules.ActivePlayer, match.ViewedPlayer, "On voit son propre village pendant son tour.");
            if (rules.getPhase() == GameRules.PreparationPhase)
            {
                Money money = match.GetPlayer(rules.ActivePlayer).Money;
                foodGiven[rules.ActivePlayer] = money.GetFood();
                // Achète une troupe qui ne sera pas posée : elle doit être perdue.
                match.GetPlayer(rules.ActivePlayer).Army.TryRecruit(TroopPrefab(), money);
            }
            if (rules.getPhase() == GameRules.ConstructionPhase && rules.ActivePlayer == 1)
            {
                yield return null;
                TrapBuilding bomb = match.GetPlayer(1).Village.GetComponentInChildren<TrapBuilding>();
                Assert.IsTrue(bomb.IsVisible, "Le propriétaire voit sa bombe pendant sa construction.");
            }
            timers.SkipPhase();
        }
        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase());
        CheckTurnAndConfirm();
    }

    private Paladin troopPrefab;
    private Paladin TroopPrefab()
    {
        if (troopPrefab != null) return troopPrefab;
        GameObject go = new GameObject("Paladin Prefab");
        go.SetActive(false);
        created.Add(go);
        troopPrefab = go.AddComponent<Paladin>();
        troopPrefab.SetPrice(100);
        return troopPrefab;
    }

    /// <summary>
    /// Joue l'attaque en cours : <paramref name="houseAt"/> secondes avant de détruire la Maison (négatif : non détruite),
    /// <paramref name="extra"/> autres bâtiments détruits (et un rempart, qui ne compte pas).
    /// </summary>
    private IEnumerator PlayAttack(float houseAt, int extra)
    {
        int attacker = rules.ActivePlayer;
        int defender = rules.Defender;
        Assert.AreEqual(defender, match.ViewedPlayer, "Pendant l'attaque, on voit le village du défenseur.");

        // Une troupe posée par l'attaquant (elle sera retirée au tour suivant).
        Paladin troop = new GameObject("Paladin").AddComponent<Paladin>();
        troop.SetTeamId(attacker);
        troop.SetHpMax(10);
        troop.SetHp(10);
        troop.transform.position = new Vector3(30f, 30f, 0f);

        yield return null;
        if (defender == 1)
        {
            TrapBuilding bomb = match.GetPlayer(1).Village.GetComponentInChildren<TrapBuilding>();
            Assert.IsFalse(bomb.IsVisible, "La bombe adverse est cachée pendant l'attaque.");
        }

        if (extra > 0)
        {
            Farm(defender).TakeDamage(1000);
            if (extra > 1)
                foreach (BuildingObject building in match.GetPlayer(defender).Village.GetBuildings())
                    if (building.name == "Atelier") building.TakeDamage(1000);
            foreach (BuildingObject building in match.GetPlayer(defender).Village.GetBuildings())
                if (building is WallBuilding) building.TakeDamage(1000);
        }

        bool everything = false;
        if (houseAt >= 0f)
        {
            timers.Tick(houseAt);
            House(defender).TakeDamage(1000);
            everything = extra > 1;
        }
        // Tout détruit : l'attaque se termine tout de suite ; sinon à la fin du chrono.
        timers.Tick(everything ? 0f : 1000f);

        Assert.IsFalse(troop != null && troop.gameObject.activeInHierarchy, "Les troupes sont retirées à la fin de l'attaque.");
    }

    private IEnumerator PlayRound(float houseFirst, int extraFirst, float houseSecond, int extraSecond,
        Dictionary<int, int> foodGiven)
    {
        int starter = rules.StartingPlayer;
        yield return PlayBuildAndPreparation(foodGiven);
        Assert.AreEqual(starter, rules.ActivePlayer, "Le joueur qui commence attaque en premier.");
        yield return PlayAttack(houseFirst, extraFirst);

        Assert.AreEqual(GameRules.AttackPhase, rules.getPhase(), "La seconde attaque a lieu même si la Maison est tombée.");
        Assert.AreEqual(GameRules.Opponent(starter), rules.ActivePlayer);
        Assert.AreEqual(0, match.GetPlayer(starter).Army.getNumberOfUnitsInInventory(), "Troupes non posées perdues.");
        CheckTurnAndConfirm();
        yield return PlayAttack(houseSecond, extraSecond);
    }

    // ------------------------------------------------------------------
    // Tests
    // ------------------------------------------------------------------

    [UnityTest]
    public IEnumerator AFullBestOfFiveIsPlayedToTheEnd()
    {
        Assert.AreEqual(MatchController.State.Menu, match.CurrentState, "La partie commence au menu.");
        BuildVillages();
        match.StartMatch();
        Assert.AreEqual(1, rules.getRound());
        Assert.AreEqual(1000, match.GetPlayer(1).Money.getBuildingMoney());
        Assert.AreEqual(1000, match.GetPlayer(2).Money.getBuildingMoney());

        Dictionary<int, int> food = new Dictionary<int, int>();

        // Manche 1 (J1 commence) : J1 détruit la Maison en 10 s, J2 ne détruit rien → J1.
        yield return PlayRound(10f, 0, -1f, 0, food);
        Assert.AreEqual(1, rules.GetWins(1));
        Assert.AreEqual(2, rules.StartingPlayer, "Le premier attaquant change.");
        Assert.AreEqual(1400, match.GetPlayer(1).Money.getBuildingMoney(), "Dotation du gagnant.");
        Assert.AreEqual(1550, match.GetPlayer(2).Money.getBuildingMoney(), "Dotation + bonus du perdant.");
        Assert.IsFalse(House(2).IsRuined, "Les villages sont restaurés.");

        // Manche 2 (J2 commence) : les deux détruisent tout, J2 en 20 s, J1 en 15 s → J1, plus rapide.
        yield return PlayRound(20f, 2, 15f, 2, food);
        Assert.AreEqual(2, rules.GetWins(1));

        // Manche 3 (J1 commence) : personne ne détruit rien → tout est égal, manche rejouée.
        yield return PlayRound(-1f, 0, -1f, 0, food);
        Assert.AreEqual(2, rules.GetWins(1));
        Assert.AreEqual(0, rules.GetWins(2));
        Assert.IsTrue(rules.IsReplay);
        Assert.AreEqual(4, rules.getRound());
        int moneyP1 = match.GetPlayer(1).Money.getBuildingMoney();
        int moneyP2 = match.GetPlayer(2).Money.getBuildingMoney();
        Dictionary<int, int> foodOfTheDraw = new Dictionary<int, int>(food);
        Assert.AreEqual(1800, moneyP1, "1000 + 2 dotations de 400.");
        Assert.AreEqual(2100, moneyP2, "1000 + 2 dotations de 400 + 2 bonus de perdant.");

        // Manche 4 = manche 3 rejouée (J2 commence) : 1 badge chacun, J2 a 66 % et J1 33 % (Maison seule) → J2.
        yield return PlayRound(-1f, 2, 10f, 0, food);
        Assert.AreEqual(1, rules.GetWins(2));
        Assert.AreEqual(foodOfTheDraw[1], food[1], "Même ration de nourriture pour J1 dans la manche rejouée.");
        Assert.AreEqual(foodOfTheDraw[2], food[2], "Même ration de nourriture pour J2 dans la manche rejouée.");
        Assert.AreEqual(moneyP1 + 400 + 150, match.GetPlayer(1).Money.getBuildingMoney(),
            "Pas de dotation pendant la manche rejouée ; dotation + bonus du perdant ensuite.");
        Assert.AreEqual(moneyP2 + 400, match.GetPlayer(2).Money.getBuildingMoney());

        // Manche 5 (J1 commence) : seul J2 détruit la Maison → J2.
        yield return PlayRound(-1f, 0, 50f, 0, food);
        Assert.AreEqual(2, rules.GetWins(1));
        Assert.AreEqual(2, rules.GetWins(2));
        Assert.IsTrue(rules.isPlaying());

        // Manche 6 (J2 commence) : J1 détruit la Maison → J1 gagne la partie 3 – 2.
        yield return PlayRound(-1f, 0, 30f, 0, food);
        Assert.AreEqual(3, rules.GetWins(1));
        Assert.AreEqual(1, rules.GameWinner);
        Assert.IsFalse(rules.isPlaying());
        Assert.AreEqual(MatchController.State.GameOver, match.CurrentState);
        Assert.IsFalse(CombatState.IsActive);
        Assert.AreEqual(6, match.RoundHistory.Count, "Un résumé par manche.");
        StringAssert.Contains("tout détruit plus vite", match.RoundHistory[1]);
        StringAssert.Contains("rejouée", match.RoundHistory[2]);
        StringAssert.Contains("victoire du joueur 1", match.RoundHistory[5]);

        Assert.AreEqual(6, match.Rounds.Count, "Un détail par manche pour l'écran de fin.");
        int[] winners = { 1, 1, GameRules.Draw, 2, 2, 1 };
        for (int i = 0; i < winners.Length; i++) Assert.AreEqual(winners[i], match.Rounds[i].Winner, "Manche " + (i + 1));
        Assert.IsTrue(match.Rounds[3].Replay);
        Assert.AreEqual(1, match.Rounds[0].Score.GetBadges(1), "Le score de chaque manche est conservé.");
    }

    [UnityTest]
    public IEnumerator ForfeitEndsTheGameForTheOpponent()
    {
        BuildVillages();
        match.StartMatch();
        match.ConfirmHandover();
        match.SetPaused(true);
        Assert.AreEqual(0f, Time.timeScale, "La pause fige le jeu.");

        match.Forfeit();
        Assert.AreEqual(1f, Time.timeScale);
        Assert.AreEqual(2, rules.GameWinner, "Le joueur actif (1) abandonne.");
        Assert.IsTrue(rules.EndedByForfeit);
        Assert.AreEqual(MatchController.State.GameOver, match.CurrentState);
        yield return null;
    }

    [UnityTest]
    public IEnumerator StartingAgainResetsTheMatch()
    {
        BuildVillages();
        match.StartMatch();
        match.ConfirmHandover();
        match.GetPlayer(1).Money.LoseBuildingMoney(500);
        match.Forfeit();

        match.StartMatch();
        Assert.IsTrue(rules.isPlaying());
        Assert.AreEqual(1, rules.getRound());
        Assert.AreEqual(0, rules.GetWins(1) + rules.GetWins(2));
        Assert.AreEqual(1000, match.GetPlayer(1).Money.getBuildingMoney(), "Argent remis à zéro.");
        Assert.AreEqual(0, match.RoundHistory.Count);
        Assert.AreEqual(0, match.Rounds.Count);
        Assert.AreEqual(MatchController.State.Handover, match.CurrentState);
        yield return null;
    }
}
