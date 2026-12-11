using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static PixelLayout;

/// <summary>
/// Écran des règles (menu et pause), pensé pour un nouveau joueur : quatre cases illustrées avec les
/// sprites du jeu (manche, victoire, troupes, économie), peu de texte et pas de valeurs chiffrées.
/// </summary>
public static class RulesView
{
    private static readonly Color Food = new Color32(150, 214, 96, 255);

    /// <summary>Remplit <paramref name="screen"/> (plein écran) avec le panneau des règles.</summary>
    /// <param name="art">Fournit les prefabs illustrés (sans lui, les images sont absentes).</param>
    public static void Build(Transform screen, MenuBattle art, UnityEngine.Events.UnityAction onClose)
    {
        Image panel = PixelUI.CreateFrame("Panel", screen, PixelUI.PanelFill, PixelUI.WoodBorder);
        RectTransform rect = panel.rectTransform;
        rect.anchorMin = new Vector2(0.05f, 0.03f);
        rect.anchorMax = new Vector2(0.95f, 0.97f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        AddColumn(rect.gameObject, 16f, new RectOffset(36, 36, 24, 26));

        TextMeshProUGUI title = PixelUI.CreateTitle("Title", rect, "COMMENT JOUER", 46f, PixelUI.Gold);
        UIFactory.SetSize(title, -1f, 58f);

        RectTransform top = CardRow(rect);
        RectTransform bottom = CardRow(rect);
        BuildRound(Card(top, "DÉROULEMENT D'UNE MANCHE"), art);
        BuildVictory(Card(top, "GAGNER UNE MANCHE"), art);
        BuildTroops(Card(bottom, "TROUPES ET CASERNES"), art);
        BuildEconomy(Card(bottom, "ÉCONOMIE"), art);

        RectTransform footer = UIFactory.CreateRect("Footer", rect);
        UIFactory.SetSize(footer, -1f, 72f);
        Button close = PixelUI.CreateButton(footer, "FERMER", PixelUI.SlateFill, PixelUI.GoldBorder, null, 72f, 30f, onClose);
        RectTransform closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = closeRect.anchorMax = new Vector2(0.5f, 0.5f);
        closeRect.sizeDelta = new Vector2(340f, 72f);
    }

    // ------------------------------------------------------------------
    // Les quatre cases
    // ------------------------------------------------------------------

    private static void BuildRound(Transform card, MenuBattle art)
    {
        RectTransform steps = Row(card, 8f);
        Transform build = Step(steps, "1. Construisez");
        Picture(build, art?.House, 86f);
        Picture(build, art?.Cannon, 54f);
        Icon(steps, PixelUI.ArrowIcon, PixelUI.Gold, 30f);
        Transform recruit = Step(steps, "2. Recrutez");
        foreach (UnitObject unit in Troops(art, false)) Picture(recruit, unit, 76f);
        Icon(steps, PixelUI.ArrowIcon, PixelUI.Gold, 30f);
        Transform attack = Step(steps, "3. Attaquez");
        Picture(attack, Troops(art, true).FirstOrDefault(u => u.name.StartsWith("Ninja")), 76f);
        Picture(attack, art?.Farm, 70f, true);

        RectTransform goal = Row(card, 10f);
        for (int i = 0; i < 3; i++) Icon(goal, PixelUI.CupIcon, PixelUI.Gold, 34f);
        Label(goal, "  3 manches gagnées = victoire !", 26f, PixelUI.Gold, 430f);

        Sentence(card, "Chacun votre tour, préparez votre village puis attaquez celui de l'adversaire.");
    }

    private static void BuildVictory(Transform card, MenuBattle art)
    {
        RectTransform goals = Row(card, 22f);

        Transform half = Badge(goals, "La moitié du village");
        Picture(half, art?.Farm, 66f, true);
        Picture(half, art?.Bank, 78f);

        Transform house = Badge(goals, "La Maison");
        Picture(house, art?.House, 100f, true);

        Transform all = Badge(goals, "Tout le village");
        Picture(all, art?.Bank, 62f, true);
        Picture(all, art?.House, 76f, true);
        Picture(all, art?.Farm, 54f, true);

        Sentence(card, "Chaque objectif donne un badge. Celui qui en gagne le plus remporte la manche ; "
                       + "à égalité, le plus destructeur puis le plus rapide.");
    }

    private static void BuildTroops(Transform card, MenuBattle art)
    {
        RectTransform row = Row(card, 12f);
        Transform free = Step(row, "Disponibles");
        foreach (UnitObject unit in Troops(art, false)) Picture(free, unit, 82f);
        Transform training = Step(row, "Son bâtiment");
        Picture(training, art?.Training, 100f);
        Icon(row, PixelUI.ArrowIcon, PixelUI.Gold, 30f);
        Transform locked = Step(row, "À débloquer");
        foreach (UnitObject unit in Troops(art, true)) Picture(locked, unit, 76f);

        Sentence(card, "L'Archer et le Paladin sont disponibles d'office. Chaque autre troupe se débloque en achetant "
                       + "son bâtiment : Chapiteau, Laboratoire, Atelier, Dojo ou Chapelle. "
                       + "Posez-les autour du village ennemi : elles attaquent seules.");
    }

    private static void BuildEconomy(Transform card, MenuBattle art)
    {
        RectTransform money = Row(card, 14f);
        Picture(Vignette(money, 100f), art?.Bank, 72f);
        Icon(money, PixelUI.ArrowIcon, PixelUI.Muted, 28f);
        Resource(money, PixelUI.CoinIcon, PixelUI.Gold, "Argent");
        Icon(money, PixelUI.ArrowIcon, PixelUI.Muted, 28f);
        Transform buildings = Vignette(money, 100f);
        Picture(buildings, art?.Cannon, 56f);
        Picture(buildings, art?.Wall, 48f);
        Picture(buildings, art?.Training, 78f);

        RectTransform food = Row(card, 14f);
        Picture(Vignette(food, 100f), art?.Farm, 68f);
        Icon(food, PixelUI.ArrowIcon, PixelUI.Muted, 28f);
        Resource(food, PixelUI.WheatIcon, Food, "Nourriture");
        Icon(food, PixelUI.ArrowIcon, PixelUI.Muted, 28f);
        Transform troops = Vignette(food, 100f);
        foreach (UnitObject unit in Troops(art, false)) Picture(troops, unit, 72f);
        Picture(troops, Troops(art, true).FirstOrDefault(), 72f);

        Sentence(card, "Achetez des Banques et des Fermes pour gagner plus à chaque manche.");
    }

    // ------------------------------------------------------------------
    // Mise en page
    // ------------------------------------------------------------------

    /// <summary>Répartit la place à parts égales, quel que soit le contenu.</summary>
    private static void ShareSpace(Component target)
    {
        LayoutElement size = target.gameObject.AddComponent<LayoutElement>();
        size.minWidth = size.minHeight = 0f;
        size.preferredWidth = size.preferredHeight = 0f;
        size.flexibleWidth = size.flexibleHeight = 1f;
    }

    private static RectTransform CardRow(Transform parent)
    {
        RectTransform rect = UIFactory.CreateRect("Card Row", parent);
        HorizontalLayoutGroup row = AddRow(rect.gameObject, 18f);
        row.childForceExpandWidth = row.childForceExpandHeight = true;
        ShareSpace(rect);
        return rect;
    }

    private static Transform Card(Transform parent, string title)
    {
        Image box = PixelUI.CreateFrame(title, parent, PixelUI.CardFill, PixelUI.WoodBorder, false);
        AddColumn(box.gameObject, 6f, new RectOffset(26, 26, 20, 18)).childAlignment = TextAnchor.UpperCenter;
        ShareSpace(box);
        TextMeshProUGUI label = PixelUI.CreateTitle("Title", box.transform, title, 28f, PixelUI.Gold);
        UIFactory.SetSize(label, -1f, 34f);

        // Les illustrations et la phrase sont centrées sous le titre, aligné d'une case à l'autre.
        RectTransform content = UIFactory.CreateRect("Content", box.transform);
        AddColumn(content.gameObject, 10f, new RectOffset());
        content.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
        return content;
    }

    /// <summary>Objectif à badge : une étoile, la vignette de l'objectif et sa légende.</summary>
    private static Transform Badge(Transform parent, string caption)
    {
        RectTransform column = UIFactory.CreateRect(caption, parent);
        AddColumn(column.gameObject, 6f, new RectOffset()).childForceExpandWidth = false;
        Icon(column, PixelUI.StarIcon, PixelUI.Gold, 44f);
        Transform picture = Vignette(column, 120f);
        Label(column, caption, 21f, PixelUI.Parchment, -1f);
        return picture;
    }

    private static void Resource(Transform parent, string[] pixels, Color color, string caption)
    {
        RectTransform column = UIFactory.CreateRect(caption, parent);
        AddColumn(column.gameObject, 4f, new RectOffset()).childForceExpandWidth = false;
        UIFactory.SetSize(column, 130f, -1f);
        Icon(column, pixels, color, 48f);
        Label(column, caption, 21f, color, -1f);
    }

    /// <summary>La phrase d'explication au bas d'une case.</summary>
    private static void Sentence(Transform card, string text)
    {
        TextMeshProUGUI label = UIFactory.CreateText("Sentence", card, text, 22f, PixelUI.Parchment);
        label.textWrappingMode = TextWrappingModes.Normal;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = 22f;
        UIFactory.SetSize(label, -1f, 58f);
    }
}
