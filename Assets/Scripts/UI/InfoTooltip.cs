using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Fiche illustrée affichée au survol d'un bâtiment ou d'une unité, sans description :
/// portrait, nom, prix (et bâtiment requis), grille de caractéristiques « pictogramme + valeur »
/// (<see cref="Combattant.FillStats"/>), puis les passifs en lignes courtes (<see cref="Combattant.FillPassives"/>).
/// Pour un bâtiment de troupe, la troupe débloquée est montrée en bas. La hauteur suit le contenu.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class InfoTooltip : MonoBehaviour
{
    public const float Width = 440f;
    private const float Pad = 22f;
    private const float Portrait = 104f;
    private const float CellHeight = 52f;
    private const float Gap = 8f;
    private const float PassiveHeight = 42f;
    private const int Columns = 3;

    private static readonly Color HealthColor = new Color32(255, 130, 130, 255);
    private static readonly Color ArmorColor = new Color32(200, 210, 225, 255);
    private static readonly Color SpeedColor = new Color32(150, 205, 255, 255);
    private static readonly Color AttackColor = new Color32(255, 200, 120, 255);
    private static readonly Color RangeColor = new Color32(255, 170, 110, 255);
    private static readonly Color FoodColor = new Color32(140, 230, 89, 255);
    private static readonly Color LockColor = new Color32(255, 104, 90, 255);
    private static readonly Color HiddenColor = new Color32(190, 150, 255, 255);

    private float width = Width;
    private RectTransform content;
    private UnitPreviewStrip preview;
    private readonly List<InfoLine> stats = new List<InfoLine>();
    private readonly List<InfoLine> passives = new List<InfoLine>();

    /// <summary>Crée la fiche (cachée) sous <paramref name="parent"/>, de largeur <paramref name="panelWidth"/>.</summary>
    public static InfoTooltip Create(Transform parent, float panelWidth = Width)
    {
        Image frame = PixelUI.CreateSmallFrame("Info Panel", parent, PixelUI.PanelFill, PixelUI.WoodBorder);
        frame.raycastTarget = false;
        InfoTooltip tooltip = frame.gameObject.AddComponent<InfoTooltip>();
        tooltip.width = panelWidth;
        tooltip.preview = UnitPreviewStrip.Create(frame.transform);
        RectTransform previewRect = (RectTransform)tooltip.preview.transform;
        previewRect.anchorMin = new Vector2(0f, 0f);
        previewRect.anchorMax = new Vector2(1f, 0f);
        previewRect.pivot = new Vector2(0.5f, 0f);
        previewRect.sizeDelta = new Vector2(-2f * Pad, UnitPreviewStrip.Height);
        previewRect.anchoredPosition = new Vector2(0f, 14f);
        frame.gameObject.SetActive(false);
        return tooltip;
    }

    /// <summary>
    /// Remplit la fiche pour <paramref name="item"/> (prefab de bâtiment ou d'unité).
    /// <paramref name="unlocks"/> : troupes débloquées (bâtiment de troupe), ou null.
    /// </summary>
    public void Show(Combattant item, Sprite portrait, string displayName, List<UnitObject> unlocks)
    {
        // Active avant de construire : TextMeshPro n'initialise pas ses textes dans un objet caché.
        gameObject.SetActive(true);
        if (content != null) Destroy(content.gameObject);
        content = UIFactory.CreateRect("Content", transform);
        content.anchorMin = content.anchorMax = content.pivot = new Vector2(0f, 1f);
        content.sizeDelta = new Vector2(width, 0f);
        content.anchoredPosition = Vector2.zero;

        float y = BuildHeader(item, portrait, displayName);

        stats.Clear();
        passives.Clear();
        item.FillStats(stats);
        item.FillPassives(passives);

        if (stats.Count > 0)
        {
            Image line = UIFactory.CreateImage("Separator", content, PixelUI.WoodBorder);
            line.raycastTarget = false;
            Place(line.rectTransform, Pad, y + 12f, width - 2f * Pad, 3f);
            y += 27f;
            float cellWidth = (width - 2f * Pad - (Columns - 1) * Gap) / Columns;
            for (int i = 0; i < stats.Count; i++)
            {
                float x = Pad + (i % Columns) * (cellWidth + Gap);
                float top = y + (i / Columns) * (CellHeight + Gap);
                CreateStatCell(content, stats[i], x, top, cellWidth);
            }
            y += Mathf.CeilToInt(stats.Count / (float)Columns) * (CellHeight + Gap) - Gap;
        }

        if (passives.Count > 0)
        {
            TextMeshProUGUI caption = UIFactory.CreateText("Passives", content, "PASSIFS", 15f, PixelUI.Gold,
                TextAlignmentOptions.Left, FontStyles.Bold);
            Place(caption.rectTransform, Pad, y + 12f, 200f, 20f);
            y += 36f;
            foreach (InfoLine passive in passives)
            {
                RectTransform row = CreatePassiveRow(content, passive, width - 2f * Pad, PassiveHeight);
                Place(row, Pad, y, width - 2f * Pad, PassiveHeight);
                y += PassiveHeight + 6f;
            }
            y -= 6f;
        }

        bool showPreview = item is TrainingBuilding;
        preview.gameObject.SetActive(showPreview);
        if (showPreview)
        {
            bool any = unlocks != null && unlocks.Count > 0;
            preview.Show(any ? "DÉBLOQUE :" : "Aucune troupe à débloquer.", unlocks ?? new List<UnitObject>());
            y += 14f + UnitPreviewStrip.Height;
        }

        ((RectTransform)transform).sizeDelta = new Vector2(width, y + Pad);
    }

    public void Hide() => gameObject.SetActive(false);

    /// <summary>Hauteur qu'aura la fiche de <paramref name="item"/> (même calcul que <see cref="Show"/>).</summary>
    public static float MeasureHeight(Combattant item, int unlockCount = 0)
    {
        var statLines = new List<InfoLine>();
        var passiveLines = new List<InfoLine>();
        item.FillStats(statLines);
        item.FillPassives(passiveLines);
        float y = Pad + Portrait;
        if (statLines.Count > 0)
            y += 27f + Mathf.CeilToInt(statLines.Count / (float)Columns) * (CellHeight + Gap) - Gap;
        if (passiveLines.Count > 0)
            y += 36f + passiveLines.Count * (PassiveHeight + 6f) - 6f;
        if (item is TrainingBuilding) y += 14f + UnitPreviewStrip.Height;
        return y + Pad;
    }

    // ------------------------------------------------------------------
    // Construction
    // ------------------------------------------------------------------

    /// <summary>Portrait sur l'herbe, nom en texte simple, prix illustré et bâtiment requis. Renvoie le bas de l'en-tête.</summary>
    private float BuildHeader(Combattant item, Sprite portrait, string displayName)
    {
        Image frame = PixelUI.CreateSmallFrame("Portrait", content, PixelLayout.Grass, PixelUI.WoodBorder);
        frame.raycastTarget = false;
        Place(frame.rectTransform, Pad, Pad, Portrait, Portrait);
        Image grass = UIFactory.CreateImage("Grass", frame.transform, Color.white);
        PixelUI.ApplyGrass(grass);
        grass.raycastTarget = false;
        UIFactory.Stretch(grass.rectTransform, 8f, 8f, 8f, 8f);
        if (portrait != null)
        {
            Image picture = PixelUI.CreatePicture("Sprite", frame.transform, portrait, Color.white);
            UIFactory.Stretch(picture.rectTransform, 12f, 12f, 10f, 10f);
        }

        float left = Pad + Portrait + 18f;
        TextMeshProUGUI name = UIFactory.CreateText("Name", content, displayName, 28f, Color.white, TextAlignmentOptions.Left);
        name.enableAutoSizing = true;
        name.fontSizeMin = 16f;
        name.fontSizeMax = 28f;
        Place(name.rectTransform, left, Pad + 2f, width - left - Pad, 36f);

        UnitObject unit = item as UnitObject;
        BuildingObject building = item as BuildingObject;
        int price = unit != null ? unit.GetPrice() : building != null ? building.GetPrice() : 0;
        Image coin = PixelUI.CreatePicture("Price Icon", content, PixelUI.Art(unit != null ? PixelUI.BreadArt : PixelUI.CoinsArt), Color.white);
        Place(coin.rectTransform, left, Pad + 46f, 38f, 36f);
        TextMeshProUGUI priceLabel = PixelUI.CreateTitle("Price", content, price.ToString(), 28f,
            unit != null ? FoodColor : PixelUI.Gold, TextAlignmentOptions.Left);
        priceLabel.characterSpacing = 0f;
        Place(priceLabel.rectTransform, left + 46f, Pad + 46f, 90f, 36f);

        if (unit != null && unit.NeedsBuilding)
        {
            Image lockIcon = PixelUI.CreatePicture("Lock", content, PixelUI.Icon(PixelUI.LockIcon), LockColor);
            Place(lockIcon.rectTransform, left + 132f, Pad + 50f, 28f, 28f);
            TextMeshProUGUI requirement = UIFactory.CreateText("Requires", content, unit.RequiredBuilding, 20f,
                new Color32(255, 150, 140, 255), TextAlignmentOptions.Left);
            Place(requirement.rectTransform, left + 168f, Pad + 50f, width - left - 168f - Pad, 28f);
        }
        return Pad + Portrait;
    }

    private static void CreateStatCell(RectTransform parent, InfoLine stat, float x, float top, float width)
    {
        Image cell = PixelUI.CreateSmallFrame(stat.Icon.ToString(), parent, PixelUI.CardFill, PixelUI.WoodBorder);
        cell.raycastTarget = false;
        Place(cell.rectTransform, x, top, width, CellHeight);

        RectTransform icon = CreateIcon(cell.transform, stat.Icon, 34f);
        icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
        icon.pivot = new Vector2(0f, 0.5f);
        icon.anchoredPosition = new Vector2(12f, 0f);

        TextMeshProUGUI value = PixelUI.CreateTitle("Value", cell.transform, stat.Value, 28f, ValueColor(stat.Icon),
            TextAlignmentOptions.Right);
        value.characterSpacing = 0f;
        value.enableAutoSizing = true;
        value.fontSizeMin = 14f;
        value.fontSizeMax = 28f;
        UIFactory.Stretch(value.rectTransform, 54f, 12f, 4f, 4f);
    }

    /// <summary>Ligne de passif : pictogramme, texte court, valeur mise en avant à droite.</summary>
    public static RectTransform CreatePassiveRow(Transform parent, InfoLine passive, float width, float height)
    {
        bool hidden = passive.Icon == InfoIcon.Hidden;
        Image row = PixelUI.CreateSmallFrame(passive.Icon.ToString(), parent, PixelUI.CardFill,
            hidden ? new Color32(110, 84, 168, 255) : (Color)PixelUI.WoodBorder);
        row.raycastTarget = false;
        UIFactory.SetSize(row, width, height);

        float iconSize = height - 16f;
        RectTransform icon = CreateIcon(row.transform, passive.Icon, iconSize);
        icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
        icon.pivot = new Vector2(0f, 0.5f);
        icon.anchoredPosition = new Vector2(10f, 0f);

        bool hasValue = !string.IsNullOrEmpty(passive.Value);
        float valueWidth = hasValue ? 76f : 0f;
        TextMeshProUGUI text = UIFactory.CreateText("Text", row.transform, passive.Text, 17f, PixelUI.Parchment, TextAlignmentOptions.Left);
        text.enableAutoSizing = true;
        text.fontSizeMin = 11f;
        text.fontSizeMax = 17f;
        UIFactory.Stretch(text.rectTransform, 18f + iconSize, 12f + valueWidth, 3f, 3f);

        if (hasValue)
        {
            TextMeshProUGUI value = PixelUI.CreateTitle("Value", row.transform, passive.Value, 21f, PixelUI.Gold, TextAlignmentOptions.Right);
            value.characterSpacing = 0f;
            value.enableAutoSizing = true;
            value.fontSizeMin = 12f;
            value.fontSizeMax = 21f;
            RectTransform rect = value.rectTransform;
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(valueWidth, -6f);
            rect.anchoredPosition = new Vector2(-12f, 0f);
        }
        return row.rectTransform;
    }

    /// <summary>Pictogramme d'une ligne ; les dégâts portent un petit badge troupe ou bâtiment.</summary>
    public static RectTransform CreateIcon(Transform parent, InfoIcon icon, float size)
    {
        Image image;
        switch (icon)
        {
            case InfoIcon.Money:
                image = PixelUI.CreatePicture("Icon", parent, PixelUI.Art(PixelUI.CoinsArt), Color.white);
                break;
            case InfoIcon.Food:
                image = PixelUI.CreatePicture("Icon", parent, PixelUI.Art(PixelUI.BreadArt), Color.white);
                break;
            case InfoIcon.Housing:
                image = PixelUI.CreatePicture("Icon", parent, PixelUI.Art(PixelUI.HelmetArt), Color.white);
                break;
            default:
                image = PixelUI.CreatePicture("Icon", parent, PixelUI.Icon(Pattern(icon)), IconColor(icon));
                break;
        }
        RectTransform rect = image.rectTransform;
        rect.sizeDelta = Vector2.one * size;

        if (icon == InfoIcon.AttackUnits || icon == InfoIcon.AttackBuildings)
        {
            Image badgeBack = UIFactory.CreateImage("Badge", image.transform, new Color32(16, 14, 18, 255));
            badgeBack.raycastTarget = false;
            RectTransform back = badgeBack.rectTransform;
            back.anchorMin = back.anchorMax = back.pivot = new Vector2(1f, 0f);
            back.sizeDelta = Vector2.one * size * 0.56f;
            back.anchoredPosition = new Vector2(size * 0.2f, -size * 0.12f);
            Image badge = icon == InfoIcon.AttackUnits
                ? PixelUI.CreatePicture("Troupe", back, PixelUI.Art(PixelUI.HelmetArt), Color.white)
                : PixelUI.CreatePicture("Bâtiment", back, PixelUI.Icon(PixelUI.HouseIcon), new Color32(214, 170, 116, 255));
            UIFactory.Stretch(badge.rectTransform, 2f, 2f, 2f, 2f);
        }
        return rect;
    }

    private static string[] Pattern(InfoIcon icon)
    {
        switch (icon)
        {
            case InfoIcon.Health: return PixelUI.HeartIcon;
            case InfoIcon.Armor: return PixelUI.ShieldIcon;
            case InfoIcon.Speed: return PixelUI.BootIcon;
            case InfoIcon.AttackUnits:
            case InfoIcon.AttackBuildings: return PixelUI.SwordIcon;
            case InfoIcon.Range:
            case InfoIcon.Target: return PixelUI.RangeIcon;
            case InfoIcon.Size: return PixelUI.SizeIcon;
            case InfoIcon.Limit: return PixelUI.LimitIcon;
            case InfoIcon.Hidden: return PixelUI.HiddenIcon;
            case InfoIcon.Bomb: return PixelUI.BombIcon;
            case InfoIcon.Shield: return PixelUI.ShieldIcon;
            case InfoIcon.Effect: return PixelUI.FlameIcon;
            case InfoIcon.Taunt: return PixelUI.TauntIcon;
            case InfoIcon.Buff: return PixelUI.UpIcon;
            case InfoIcon.Heal: return PixelUI.PlusIcon;
            case InfoIcon.Resurrect: return PixelUI.AnkhIcon;
            case InfoIcon.WallBreaker: return PixelUI.HammerIcon;
            case InfoIcon.Crown: return PixelUI.CrownIcon;
            case InfoIcon.Timer: return PixelUI.HourglassIcon;
            case InfoIcon.Drag: return PixelUI.HandIcon;
            case InfoIcon.NoScore: return PixelUI.NoStarIcon;
            default: return PixelUI.StarIcon;
        }
    }

    private static Color IconColor(InfoIcon icon)
    {
        switch (icon)
        {
            case InfoIcon.Health: return new Color32(236, 86, 92, 255);
            case InfoIcon.Armor:
            case InfoIcon.Shield: return new Color32(170, 182, 200, 255);
            case InfoIcon.Speed: return new Color32(120, 190, 255, 255);
            case InfoIcon.AttackUnits:
            case InfoIcon.AttackBuildings: return new Color32(230, 230, 236, 255);
            case InfoIcon.Range:
            case InfoIcon.Target:
            case InfoIcon.Bomb:
            case InfoIcon.Effect: return PixelUI.Fire;
            case InfoIcon.Hidden: return HiddenColor;
            case InfoIcon.Heal: return new Color32(120, 220, 120, 255);
            case InfoIcon.Buff: return new Color32(140, 230, 89, 255);
            case InfoIcon.Resurrect:
            case InfoIcon.Crown:
            case InfoIcon.Taunt: return PixelUI.Gold;
            case InfoIcon.WallBreaker: return new Color32(120, 170, 240, 255);
            default: return PixelUI.Muted;
        }
    }

    private static Color ValueColor(InfoIcon icon)
    {
        switch (icon)
        {
            case InfoIcon.Health: return HealthColor;
            case InfoIcon.Armor: return ArmorColor;
            case InfoIcon.Speed: return SpeedColor;
            case InfoIcon.AttackUnits:
            case InfoIcon.AttackBuildings: return AttackColor;
            case InfoIcon.Range: return RangeColor;
            case InfoIcon.Money: return PixelUI.Gold;
            case InfoIcon.Food: return FoodColor;
            default: return PixelUI.Parchment;
        }
    }

    /// <summary>Place un élément depuis le coin haut gauche de son parent.</summary>
    private static void Place(RectTransform rect, float x, float top, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, -top);
    }
}
