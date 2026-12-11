using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Bandeau de titre suivi du sprite et du nom d'unités (troupes débloquées par un bâtiment de troupe).</summary>
public class UnitPreviewStrip : MonoBehaviour
{
    public const float Height = 112f;
    private const float EntryWidth = 86f;

    private TextMeshProUGUI title;
    private RectTransform row;
    private readonly List<UnitObject> shown = new List<UnitObject>();

    /// <summary>Unités affichées.</summary>
    public IReadOnlyList<UnitObject> Shown => shown;

    public static UnitPreviewStrip Create(Transform parent)
    {
        RectTransform rect = UIFactory.CreateRect("Unit Preview", parent);
        UnitPreviewStrip strip = rect.gameObject.AddComponent<UnitPreviewStrip>();

        strip.title = UIFactory.CreateText("Title", rect, "", 18f, new Color(1f, 0.82f, 0.3f),
            TextAlignmentOptions.TopLeft, FontStyles.Bold);
        UIFactory.Stretch(strip.title.rectTransform);

        strip.row = UIFactory.CreateRect("Units", rect);
        UIFactory.Stretch(strip.row, 0f, 0f, 26f, 0f);
        HorizontalLayoutGroup layout = strip.row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return strip;
    }

    /// <summary>Largeur nécessaire pour <paramref name="count"/> unités.</summary>
    public static float WidthFor(int count) => Mathf.Max(1, count) * (EntryWidth + 6f);

    /// <summary>Affiche le titre et les unités (rien à reconstruire si elles n'ont pas changé).</summary>
    public void Show(string heading, IReadOnlyList<UnitObject> units)
    {
        title.text = heading;
        if (Same(units)) return;

        foreach (Transform child in row)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
        shown.Clear();

        foreach (UnitObject unit in units)
        {
            shown.Add(unit);
            RectTransform entry = UIFactory.CreateRect(unit.name, row);
            UIFactory.SetSize(entry, EntryWidth, Height - 26f);

            Image icon = UIFactory.CreateImage("Icon", entry, Color.white);
            icon.sprite = IconOf(unit);
            icon.enabled = icon.sprite != null;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            UIFactory.Stretch(icon.rectTransform, 4f, 4f, 0f, 20f);

            TextMeshProUGUI label = UIFactory.CreateText("Name", entry, DisplayName(unit), 13f, Color.white);
            label.enableAutoSizing = true;
            label.fontSizeMin = 8f;
            label.fontSizeMax = 13f;
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2(0f, 0f);
            labelRect.anchorMax = new Vector2(1f, 0f);
            labelRect.pivot = new Vector2(0.5f, 0f);
            labelRect.sizeDelta = new Vector2(0f, 18f);
            labelRect.anchoredPosition = Vector2.zero;
        }
    }

    private bool Same(IReadOnlyList<UnitObject> units)
    {
        if (units.Count != shown.Count) return false;
        for (int i = 0; i < units.Count; i++)
            if (units[i] != shown[i]) return false;
        return true;
    }

    private static string DisplayName(UnitObject unit)
    {
        string text = string.IsNullOrWhiteSpace(unit.GetName()) ? unit.name.Replace(" Variant", string.Empty) : unit.GetName();
        return text.Length > 0 ? char.ToUpper(text[0]) + text.Substring(1) : text;
    }

    private static Sprite IconOf(UnitObject unit)
    {
        if (unit.GetSprite() != null) return unit.GetSprite();
        foreach (SpriteRenderer spriteRenderer in unit.GetComponentsInChildren<SpriteRenderer>(true))
            if (spriteRenderer.sprite != null) return spriteRenderer.sprite;
        return null;
    }
}
