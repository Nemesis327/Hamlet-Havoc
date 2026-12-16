using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PixelLayout;

/// <summary>
/// Fin de partie, par victoire ou par abandon : le vainqueur, le score final en coupes et un tableau
/// des manches (qui a gagné chacune, avec les badges et le pourcentage détruit des deux joueurs),
/// puis les boutons « Rejouer » et « Menu principal ».
/// Créé par <see cref="MatchScreens"/> sur un écran plein ; reconstruit à chaque fin de partie.
/// En ligne, OnlineScreens l'affiche avec son propre titre (victoire ou défaite), la raison et le MMR, sans « Rejouer ».
/// </summary>
public class GameOverScreen : MonoBehaviour
{
    private const float Width = 1240f;
    private const float Height = 1030f;
    private const float RowWidth = 1120f;
    private const float RowHeight = 68f;
    private const float RowSpacing = 8f;
    private const float TableHeight = 450f;
    private const float SideWidth = 440f;
    private const float MiddleWidth = 220f;

    private static readonly Color EmptySlot = new Color(1f, 1f, 1f, 0.14f);
    private static readonly Color PlayerOneFill = new Color32(34, 66, 112, 255);
    private static readonly Color PlayerTwoFill = new Color32(112, 48, 40, 255);

    private GameObject panel;

    /// <param name="onRematch">Null : pas de bouton « Rejouer ».</param>
    /// <param name="title">Remplace « VICTOIRE » si non nul.</param>
    /// <param name="subtitle">Remplace la ligne d'abandon si non nul (raison de la fin, MMR…).</param>
    public void Show(MatchController match, UnityEngine.Events.UnityAction onRematch, UnityEngine.Events.UnityAction onMenu,
        string title = null, string subtitle = null)
    {
        if (panel != null)
        {
            panel.SetActive(false);
            Destroy(panel);
        }

        GameRules rules = match.Rules;
        int winner = rules.GameWinner;

        Image frame = PixelUI.CreateFrame("Panel", transform, PixelUI.PanelFill, PixelUI.GoldBorder);
        panel = frame.gameObject;
        RectTransform rect = frame.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(Width, Height);
        AddColumn(panel, 10f, new RectOffset(48, 48, 30, 32));

        BuildWinner(rect, rules, winner, title, subtitle);
        BuildTable(rect, match);

        RectTransform footer = Row(rect, 30f);
        UIFactory.SetSize(footer, -1f, 90f);
        if (onRematch != null)
        {
            Button rematch = PixelUI.CreateButton(footer, "REJOUER", new Color32(58, 128, 56, 255), PixelUI.GoldBorder,
                PixelUI.SwordIcon, 90f, 36f, onRematch);
            UIFactory.SetSize(rematch, 430f, 90f);
        }
        Button menu = PixelUI.CreateButton(footer, "MENU PRINCIPAL", PixelUI.SlateFill, PixelUI.WoodBorder,
            PixelUI.DoorIcon, 90f, 32f, onMenu);
        UIFactory.SetSize(menu, 430f, 90f);
    }

    /// <summary>« VICTOIRE », le nom du vainqueur, l'abandon éventuel et le score final.</summary>
    private static void BuildWinner(Transform parent, GameRules rules, int winner, string titleText, string subtitle)
    {
        RectTransform title = Row(parent, 22f);
        UIFactory.SetSize(title, -1f, 54f);
        Icon(title, PixelUI.CupIcon, PixelUI.Gold, 50f);
        Label(title, titleText ?? "VICTOIRE", 42f, PixelUI.Gold, 420f);
        Icon(title, PixelUI.CupIcon, PixelUI.Gold, 50f);

        // Partie en ligne interrompue par le serveur : pas de vainqueur.
        if (winner == 1 || winner == 2)
            Label(parent, PhaseHud.RawName(winner).ToUpperInvariant(), 76f, PhaseHud.ColorOf(winner), -1f);

        if (subtitle != null)
        {
            TextMeshProUGUI text = UIFactory.CreateText("Subtitle", parent, subtitle, 26f, PixelUI.Parchment);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.Normal;
            UIFactory.SetSize(text, -1f, 72f);
        }
        else if (rules.EndedByForfeit)
        {
            int loser = GameRules.Opponent(winner);
            RectTransform forfeit = Row(parent, 12f);
            UIFactory.SetSize(forfeit, -1f, 36f);
            Icon(forfeit, PixelUI.DoorIcon, PhaseHud.ColorOf(loser), 34f);
            Label(forfeit, PhaseHud.RawName(loser) + " a abandonné", 26f, PhaseHud.ColorOf(loser), 420f);
        }

        RectTransform score = Row(parent, 10f);
        UIFactory.SetSize(score, -1f, 62f);
        for (int i = 0; i < rules.WinsNeeded; i++)
            Icon(score, PixelUI.CupIcon, i < rules.GetWins(1) ? PixelUI.Gold : EmptySlot, 38f);
        Label(score, "<color=#" + ColorUtility.ToHtmlStringRGB(PhaseHud.PlayerOneColor) + ">" + rules.GetWins(1)
            + "</color>  —  <color=#" + ColorUtility.ToHtmlStringRGB(PhaseHud.PlayerTwoColor) + ">" + rules.GetWins(2)
            + "</color>", 52f, PixelUI.Parchment, 230f);
        for (int i = 0; i < rules.WinsNeeded; i++)
            Icon(score, PixelUI.CupIcon, i < rules.GetWins(2) ? PixelUI.Gold : EmptySlot, 38f);
    }

    /// <summary>Une ligne par manche ; le tableau rétrécit si les manches rejouées l'allongent trop.</summary>
    private static void BuildTable(Transform parent, MatchController match)
    {
        RectTransform header = Row(parent, 0f);
        UIFactory.SetSize(header, -1f, 34f);
        Label(header, PhaseHud.RawName(1).ToUpperInvariant(), 24f, PhaseHud.PlayerOneColor, SideWidth);
        Label(header, "MANCHES", 22f, PixelUI.Muted, MiddleWidth);
        Label(header, PhaseHud.RawName(2).ToUpperInvariant(), 24f, PhaseHud.PlayerTwoColor, SideWidth);

        RectTransform holder = UIFactory.CreateRect("Table", parent);
        LayoutElement size = holder.gameObject.AddComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = TableHeight;

        RectTransform list = UIFactory.CreateRect("Rows", holder);
        list.anchorMin = list.anchorMax = list.pivot = new Vector2(0.5f, 1f);
        VerticalLayoutGroup column = AddColumn(list.gameObject, RowSpacing, new RectOffset());
        column.childAlignment = TextAnchor.UpperCenter;
        column.childForceExpandWidth = false;

        foreach (MatchController.RoundRecord round in match.Rounds) BuildRound(list, round);
        GameRules rules = match.Rules;
        if (rules.EndedByForfeit) BuildForfeit(list, rules);

        int count = match.Rounds.Count + (rules.EndedByForfeit ? 1 : 0);
        float height = Mathf.Max(0, count) * (RowHeight + RowSpacing);
        list.sizeDelta = new Vector2(RowWidth, height);
        float scale = height > TableHeight ? TableHeight / height : 1f;
        list.localScale = new Vector3(scale, scale, 1f);
    }

    private static Transform CreateLine(Transform parent, string name, Color fill, Color border)
    {
        Image line = PixelUI.CreateSmallFrame(name, parent, fill, border);
        UIFactory.SetSize(line, RowWidth, RowHeight);
        AddRow(line.gameObject, 0f);
        return line.transform;
    }

    private static void BuildRound(Transform parent, MatchController.RoundRecord round)
    {
        bool draw = round.Winner == GameRules.Draw;
        Color fill = draw ? PixelUI.CardFill : round.Winner == 1 ? PlayerOneFill : PlayerTwoFill;
        Transform line = CreateLine(parent, "Round " + round.Number, fill, PixelUI.WoodBorder);

        BuildSide(line, round, 1);

        RectTransform middle = UIFactory.CreateRect("Round", line);
        UIFactory.SetSize(middle, MiddleWidth, RowHeight);
        AddColumn(middle.gameObject, 0f, new RectOffset());
        Label(middle, "MANCHE " + round.Number, 23f, PixelUI.Parchment, -1f);
        if (draw) Label(middle, "égalité, rejouée", 16f, PixelUI.Gold, -1f);
        else if (round.Replay) Label(middle, "rejouée", 16f, PixelUI.Muted, -1f);

        BuildSide(line, round, 2);
    }

    /// <summary>Résultat d'un joueur : coupe s'il a gagné la manche, badges et pourcentage (et temps si départage).</summary>
    private static void BuildSide(Transform line, MatchController.RoundRecord round, int player)
    {
        RectTransform side = Row(line, 8f);
        UIFactory.SetSize(side, SideWidth, RowHeight);
        bool won = round.Winner == player;

        // Les coupes sont aux extrémités de la ligne.
        if (player == 1) Icon(side, PixelUI.CupIcon, won ? PixelUI.Gold : Color.clear, 38f);
        for (int i = 0; i < RoundScore.MaxBadges; i++)
            Icon(side, PixelUI.StarIcon, i < round.Score.GetBadges(player) ? PixelUI.Gold : EmptySlot, 30f);
        Icon(side, PixelUI.FlameIcon, PixelUI.Fire, 28f);
        Label(side, round.Score.GetPercent(player) + " %", 24f, PixelUI.Parchment, 84f);
        if (round.Score.DecidedBySpeed)
            Label(side, round.Score.GetDestructionTime(player).ToString("0.0") + " s", 18f, PixelUI.Muted, 70f);
        if (player == 2) Icon(side, PixelUI.CupIcon, won ? PixelUI.Gold : Color.clear, 38f);
    }

    /// <summary>La manche interrompue par l'abandon.</summary>
    private static void BuildForfeit(Transform parent, GameRules rules)
    {
        int loser = GameRules.Opponent(rules.GameWinner);
        Transform line = CreateLine(parent, "Forfeit", PixelUI.DangerFill, PixelUI.WoodBorder);
        line.GetComponent<HorizontalLayoutGroup>().spacing = 16f;
        Icon(line, PixelUI.DoorIcon, PixelUI.Parchment, 34f);
        Label(line, "MANCHE " + Mathf.Max(1, rules.getRound()) + " : abandon de " + PhaseHud.RawName(loser), 24f, PixelUI.Parchment, 520f);
    }
}
