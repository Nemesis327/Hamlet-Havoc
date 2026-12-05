using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Combat animé du menu principal : il démarre sur le menu avec ses propres équipes,
/// et disparaît entièrement quand une partie commence.
/// </summary>
public class MenuBattleTest
{
    private GameObject manager;
    private GameObject template;
    private MatchController match;
    private MenuBattle battle;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        template = new GameObject("Maison modèle");
        template.AddComponent<SpriteRenderer>().sprite = SpriteFactory.Square;
        BaseBuilding house = template.AddComponent<BaseBuilding>();
        house.SetHpMax(100);
        house.SetTeamId(0);

        manager = new GameObject("Game Manager");
        manager.AddComponent<GameRules>().setMaxRounds(5);
        manager.AddComponent<GameTimers>();
        match = manager.AddComponent<MatchController>();
        battle = manager.AddComponent<MenuBattle>();
        typeof(MenuBattle).GetField("house", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(battle, house);

        for (int frame = 0; frame < 6; frame++) yield return null;
    }

    [TearDown]
    public void TearDown()
    {
        battle.Stop();
        for (int id = 1; id <= 2; id++)
        {
            MatchController.Player player = match.GetPlayer(id);
            if (player == null) continue;
            if (player.Village != null) Object.DestroyImmediate(player.Village.gameObject);
            if (player.Money != null) Object.DestroyImmediate(player.Money.gameObject);
        }
        Object.DestroyImmediate(manager);
        Object.DestroyImmediate(template);
        Time.timeScale = 1f;
        CombatState.IsActive = true;
    }

    private static int VillageBuildings()
    {
        int count = 0;
        foreach (Combattant combatant in Combattant.All)
            if (combatant.TeamId == MenuBattle.VillageTeam) count++;
        return count;
    }

    [UnityTest]
    public IEnumerator CombatDuMenu_DemarreSurLeMenu()
    {
        Assert.AreEqual(MatchController.State.Menu, match.CurrentState);
        Assert.IsTrue(battle.IsRunning);
        yield return new WaitForSeconds(0.3f);
        Assert.Greater(VillageBuildings(), 0);
    }

    [UnityTest]
    public IEnumerator CombatDuMenu_DisparaitQuandLaPartieCommence()
    {
        yield return new WaitForSeconds(0.3f);

        match.StartMatch();
        for (int frame = 0; frame < 6; frame++) yield return null;

        Assert.IsFalse(battle.IsRunning);
        Assert.AreEqual(0, VillageBuildings());
        Assert.IsNull(GameObject.Find("Menu Battle"));
    }
}
