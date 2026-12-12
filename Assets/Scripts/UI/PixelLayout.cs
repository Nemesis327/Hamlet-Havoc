using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Briques de mise en page illustrée partagées par les règles et les écrans de match :
/// rangées, colonnes, vignettes d'herbe avec les sprites du jeu, icônes et légendes.
/// </summary>
public static class PixelLayout
{
    public static readonly Color Grass = new Color32(82, 136, 66, 255);
    private static readonly Color Ruin = new Color32(135, 104, 98, 255);

    public static IEnumerable<UnitObject> Troops(MenuBattle art, bool locked) =>
        art == null ? Enumerable.Empty<UnitObject>() : art.Units.Where(unit => unit.NeedsBuilding == locked);

    public static VerticalLayoutGroup AddColumn(GameObject target, float spacing, RectOffset padding)
    {
        VerticalLayoutGroup column = target.AddComponent<VerticalLayoutGroup>();
        column.spacing = spacing;
        column.padding = padding;
        column.childAlignment = TextAnchor.MiddleCenter;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        return column;
    }

    public static HorizontalLayoutGroup AddRow(GameObject target, float spacing)
    {
        HorizontalLayoutGroup row = target.AddComponent<HorizontalLayoutGroup>();
        row.spacing = spacing;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        return row;
    }

    public static RectTransform Row(Transform parent, float spacing)
    {
        RectTransform rect = UIFactory.CreateRect("Row", parent);
        AddRow(rect.gameObject, spacing);
        return rect;
    }

    /// <summary>Petit décor d'herbe, comme sur le terrain, qui reçoit des sprites.</summary>
    public static Transform Vignette(Transform parent, float height)
    {
        Image box = PixelUI.CreateFrame("Vignette", parent, Grass, PixelUI.WoodBorder, false);
        // Herbe du terrain à l'intérieur du cadre (hors mise en page, sous les sprites).
        Image grass = UIFactory.CreateImage("Grass", box.transform, Color.white);
        PixelUI.ApplyGrass(grass);
        grass.raycastTarget = false;
        grass.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        UIFactory.Stretch(grass.rectTransform, 16f, 16f, 16f, 16f);
        HorizontalLayoutGroup row = AddRow(box.gameObject, 4f);
        row.padding = new RectOffset(18, 18, 8, 8);
        UIFactory.SetSize(box, -1f, height);
        return box.transform;
    }

    /// <summary>Vignette surmontant sa légende.</summary>
    public static Transform Step(Transform parent, string caption)
    {
        RectTransform column = UIFactory.CreateRect(caption, parent);
        AddColumn(column.gameObject, 4f, new RectOffset()).childForceExpandWidth = false;
        Transform picture = Vignette(column, 124f);
        Label(column, caption, 22f, PixelUI.Parchment, -1f);
        return picture;
    }

    /// <summary>Sprite d'un bâtiment ou d'une unité ; en ruine, il est assombri comme en jeu.</summary>
    public static void Picture(Transform parent, Component prefab, float height, bool ruined = false)
    {
        if (prefab == null) return;
        SpriteRenderer renderer = prefab.GetComponentInChildren<SpriteRenderer>(true);
        if (renderer == null || renderer.sprite == null) return;
        Image image = UIFactory.CreateImage(prefab.name, parent, ruined ? Ruin : Color.white);
        image.sprite = renderer.sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        Rect bounds = renderer.sprite.rect;
        float width = height * bounds.width / bounds.height;
        UIFactory.SetSize(image, width, height);
        if (!ruined) return;

        // Une flamme au pied du bâtiment montre qu'il est détruit.
        Image flame = UIFactory.CreateImage("Flame", image.transform, PixelUI.Fire);
        flame.sprite = PixelUI.Icon(PixelUI.FlameIcon);
        flame.preserveAspect = true;
        flame.raycastTarget = false;
        RectTransform rect = flame.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = Vector2.one * Mathf.Min(44f, width * 0.75f);
    }

    public static void Icon(Transform parent, string[] pixels, Color color, float size)
    {
        Image image = UIFactory.CreateImage("Icon", parent, color);
        image.sprite = PixelUI.Icon(pixels);
        image.preserveAspect = true;
        image.raycastTarget = false;
        UIFactory.SetSize(image, size, size);
    }

    public static void Label(Transform parent, string text, float size, Color color, float width)
    {
        TextMeshProUGUI label = PixelUI.CreateTitle("Label", parent, text, size, color);
        label.characterSpacing = 0f;
        label.overflowMode = TextOverflowModes.Overflow;
        UIFactory.SetSize(label, width, size + 10f);
    }
}
