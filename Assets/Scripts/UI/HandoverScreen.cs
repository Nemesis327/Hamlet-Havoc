using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PixelLayout;

/// <summary>
/// Annonce entre deux tours : qui joue, la manche, le score en coupes, les phases qui arrivent en images,
/// le résultat de la manche précédente et le bouton « Commencer ». Son fond est opaque pour cacher le jeu
/// jusqu'à ce que le bon joueur soit devant l'écran.
/// Créé par <see cref="MatchScreens"/> sur un écran plein ; reconstruit à chaque annonce.
/// </summary>
public class HandoverScreen : MonoBehaviour
{
    private const float Width = 1120f;

    private GameObject panel;

    /// <summary>Prépare l'annonce du tour qui va commencer.</summary>
    /// <param name="art">Fournit les prefabs illustrés (sans lui, les images sont absentes).</param>
    public void Show(MatchController match, MenuBattle art, UnityEngine.Events.UnityAction onReady)
    {
        if (panel != null)
        {
            panel.SetActive(false);
            Destroy(panel);
        }

        GameRules rules = match.Rules;
        int player = rules.ActivePlayer;
        int other = GameRules.Opponent(player);
        RoundScore last = match.Timers != null ? match.Timers.LastRoundScore : null;
        bool showResult = rules.TurnIndex == 0 && match.RoundHistory.Count > 0 && last != null;

        Image frame = PixelUI.CreateFrame("Panel", transform, PixelUI.PanelFill, PixelUI.GoldBorder);
        panel = frame.gameObject;
        RectTransform rect = frame.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(Width, showResult ? 980f : 780f);
        AddColumn(panel, 14f, new RectOffset(48, 48, 36, 36));

        Label(rect, "MANCHE " + Mathf.Max(1, rules.getRound()) + (rules.IsReplay ? "  (REJOUÉE)" : ""), 30f, PixelUI.Gold, -1f);
        Label(rect, "AU TOUR DU", 24f, PixelUI.Muted, -1f);
        Label(rect, "JOUEUR " + player, 78f, PhaseHud.ColorOf(player), -1f);
        BuildScore(rect, rules);

        if (rules.getPhase() == GameRules.AttackPhase) BuildAttack(rect, match, art, other);
        else BuildPreparation(rect, match, art);

        if (showResult) BuildResult(rect, last);

        RectTransform secret = Row(rect, 14f);
        UIFactory.SetSize(secret, -1f, 44f);
        Icon(secret, PixelUI.HiddenIcon, PhaseHud.ColorOf(other), 40f);
        Label(secret, "Joueur " + other + ", ne regardez pas !", 24f, PhaseHud.ColorOf(other), 380f);

        RectTransform footer = UIFactory.CreateRect("Footer", rect);
        UIFactory.SetSize(footer, -1f, 94f);
        Button ready = PixelUI.CreateButton(footer, "COMMENCER", new Color32(58, 128, 56, 255), PixelUI.GoldBorder,
            PixelUI.SwordIcon, 94f, 40f, onReady);
        RectTransform readyRect = (RectTransform)ready.transform;
        readyRect.anchorMin = readyRect.anchorMax = new Vector2(0.5f, 0.5f);
        readyRect.sizeDelta = new Vector2(480f, 94f);
    }

    /// <summary>Les deux joueurs et leurs manches gagnées.</summary>
    private static void BuildScore(Transform parent, GameRules rules)
    {
        RectTransform row = Row(parent, 12f);
        UIFactory.SetSize(row, -1f, 52f);
        for (int player = 1; player <= 2; player++)
        {
            if (player == 2) Label(row, "—", 30f, PixelUI.Muted, 80f);
            if (player == 1) Label(row, "JOUEUR 1", 24f, PhaseHud.ColorOf(1), 160f);
            for (int i = 0; i < rules.WinsNeeded; i++)
                Icon(row, PixelUI.CupIcon, i < rules.GetWins(player) ? PixelUI.Gold : new Color(1f, 1f, 1f, 0.14f), 36f);
            if (player == 2) Label(row, "JOUEUR 2", 24f, PhaseHud.ColorOf(2), 160f);
        }
    }

    private static void BuildPreparation(Transform parent, MatchController match, MenuBattle art)
    {
        RectTransform row = Row(parent, 26f);
        UIFactory.SetSize(row, -1f, 164f);
        Transform build = Step(row, "Construction  " + Duration(match, GameRules.ConstructionPhase));
        Picture(build, art?.House, 94f);
        Picture(build, art?.Cannon, 58f);
        Picture(build, art?.Farm, 70f);
        Icon(row, PixelUI.ArrowIcon, PixelUI.Gold, 40f);
        Transform recruit = Step(row, "Recrutement  " + Duration(match, GameRules.PreparationPhase));
        foreach (UnitObject unit in Troops(art, false)) Picture(recruit, unit, 90f);
    }

    private static void BuildAttack(Transform parent, MatchController match, MenuBattle art, int defender)
    {
        RectTransform row = Row(parent, 26f);
        UIFactory.SetSize(row, -1f, 164f);
        Transform army = Step(row, "Attaque  " + Duration(match, GameRules.AttackPhase));
        foreach (UnitObject unit in Troops(art, false)) Picture(army, unit, 90f);
        Picture(army, Troops(art, true).FirstOrDefault(), 90f);
        Icon(row, PixelUI.SwordIcon, PixelUI.Fire, 54f);
        Transform village = Step(row, "Village du " + PhaseHud.PlayerName(defender));
        Picture(village, art?.Bank, 78f);
        Picture(village, art?.House, 94f);
        Picture(village, art?.Cannon, 58f);
    }

    /// <summary>Résultat de la manche qui vient de se terminer : badges et pourcentage de chacun.</summary>
    private static void BuildResult(Transform parent, RoundScore score)
    {
        int winner = score.Winner;
        Image box = PixelUI.CreateFrame("Result", parent, PixelUI.CardFill, PixelUI.WoodBorder, false);
        UIFactory.SetSize(box, -1f, 186f);
        AddColumn(box.gameObject, 8f, new RectOffset(24, 24, 18, 18));

        Label(box.transform,
            winner == GameRules.Draw ? "ÉGALITÉ : LA MANCHE EST REJOUÉE" : "MANCHE REMPORTÉE PAR LE JOUEUR " + winner,
            25f, winner == GameRules.Draw ? PixelUI.Gold : PhaseHud.ColorOf(winner), -1f);

        for (int player = 1; player <= 2; player++)
        {
            RectTransform row = Row(box.transform, 12f);
            UIFactory.SetSize(row, -1f, 36f);
            Icon(row, PixelUI.CupIcon, player == winner ? PixelUI.Gold : Color.clear, 30f);
            Label(row, "Joueur " + player, 22f, PhaseHud.ColorOf(player), 130f);
            for (int i = 0; i < RoundScore.MaxBadges; i++)
                Icon(row, PixelUI.StarIcon, i < score.GetBadges(player) ? PixelUI.Gold : new Color(1f, 1f, 1f, 0.14f), 32f);
            Icon(row, PixelUI.FlameIcon, PixelUI.Fire, 30f);
            Label(row, score.GetPercent(player) + " %", 24f, PixelUI.Parchment, 90f);
            // À badges et pourcentage égaux, les temps expliquent le résultat.
            if (score.DecidedBySpeed)
                Label(row, score.GetDestructionTime(player).ToString("0.0") + " s", 22f, PixelUI.Muted, 100f);
        }
    }

    private static string Duration(MatchController match, int phase)
    {
        float duration = match.Timers != null ? match.Timers.GetPhaseDuration(phase) : 0f;
        return "<color=#F6BE4A>" + Mathf.RoundToInt(duration) + " s</color>";
    }
}
