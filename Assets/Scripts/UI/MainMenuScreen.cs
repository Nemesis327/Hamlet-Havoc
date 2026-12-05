using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu principal : à gauche le logo et les boutons Combat / Règles / Quitter, sur un voile sombre ;
/// à droite le combat animé (<see cref="MenuBattle"/>) reste visible.
/// Créé par <see cref="MatchScreens"/> sur un écran plein.
/// </summary>
public class MainMenuScreen : MonoBehaviour
{
    private const float ColumnLeft = 70f;
    private const float ColumnWidth = 620f;
    private const float ButtonWidth = 470f;

    private RectTransform logo;

    /// <summary>
    /// Entrée du mode en ligne (assembly Online, qui dépend de UI) : quand elle est renseignée, le menu affiche
    /// « EN LIGNE » ; elle reçoit l'écran du menu.
    /// </summary>
    public static System.Action<Transform> OnlineEntry;

    public void Build(Sprite logoSprite,
        UnityEngine.Events.UnityAction onPlay, UnityEngine.Events.UnityAction onRules, UnityEngine.Events.UnityAction onQuit)
    {
        BuildBackdrop();
        BuildColumn(logoSprite, onPlay, onRules, onQuit);
    }

    private void BuildBackdrop()
    {
        Color shade = PixelUI.Night;
        Image veil = UIFactory.CreateImage("Veil", transform, shade);
        veil.raycastTarget = false;
        veil.sprite = PixelUI.HorizontalFade(new Vector2(0f, 0.98f), new Vector2(0.3f, 0.9f),
            new Vector2(0.45f, 0.4f), new Vector2(0.58f, 0.14f), new Vector2(1f, 0.14f));
        UIFactory.Stretch(veil.rectTransform);

        RectTransform embers = UIFactory.CreateRect("Embers", transform);
        embers.anchorMin = Vector2.zero;
        embers.anchorMax = new Vector2(0.4f, 1f);
        embers.offsetMin = embers.offsetMax = Vector2.zero;
        embers.gameObject.AddComponent<MenuEmbers>();
    }

    private void BuildColumn(Sprite logoSprite, UnityEngine.Events.UnityAction onPlay,
        UnityEngine.Events.UnityAction onRules, UnityEngine.Events.UnityAction onQuit)
    {
        RectTransform column = UIFactory.CreateRect("Column", transform);
        column.anchorMin = Vector2.zero;
        column.anchorMax = new Vector2(0f, 1f);
        column.offsetMin = new Vector2(ColumnLeft, 20f);
        column.offsetMax = new Vector2(ColumnLeft + ColumnWidth, -20f);
        VerticalLayoutGroup layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        BuildLogo(column, logoSprite);

        AddButton(column, "COMBAT", PixelUI.FireFill, PixelUI.GoldBorder, PixelUI.SwordIcon, 112f, 52f, onPlay);
        if (OnlineEntry != null)
            AddButton(column, "EN LIGNE", PixelUI.SlateFill, PixelUI.GoldBorder, PixelUI.CupIcon, 86f, 34f,
                () => OnlineEntry?.Invoke(transform));
        AddButton(column, "RÈGLES", PixelUI.SlateFill, PixelUI.WoodBorder, PixelUI.BookIcon, 86f, 34f, onRules);
        AddButton(column, "QUITTER", PixelUI.DangerFill, PixelUI.WoodBorder, PixelUI.DoorIcon, 86f, 34f, onQuit);

        TextMeshProUGUI hint = PixelUI.CreateTitle("Hint", column,
            OnlineEntry != null
                ? "Duel 1 contre 1, sur la même machine ou en ligne  •  3 manches gagnantes"
                : "Duel 1 contre 1 sur la même machine  •  3 manches gagnantes", 20f, PixelUI.Muted);
        hint.fontStyle = FontStyles.Normal;
        hint.characterSpacing = 0f;
        UIFactory.SetSize(hint, ColumnWidth, 34f);
    }

    private void BuildLogo(RectTransform column, Sprite logoSprite)
    {
        RectTransform holder = UIFactory.CreateRect("Logo Holder", column);
        LayoutElement size = holder.gameObject.AddComponent<LayoutElement>();
        size.preferredWidth = ColumnWidth;
        size.preferredHeight = 610f;
        size.minHeight = 260f;

        if (logoSprite == null)
        {
            TextMeshProUGUI title = PixelUI.CreateTitle("Title", holder, "HAMLET\n<color=#EC6826>HAVOC</color>", 110f, PixelUI.Parchment);
            UIFactory.Stretch(title.rectTransform);
            logo = title.rectTransform;
            return;
        }

        Image image = UIFactory.CreateImage("Logo", holder, Color.white);
        image.sprite = logoSprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        UIFactory.Stretch(image.rectTransform, 0f, 0f, 6f, 6f);
        logo = image.rectTransform;
    }

    private static void AddButton(RectTransform column, string text, Color fill, Color border, string[] icon,
        float height, float fontSize, UnityEngine.Events.UnityAction onClick)
    {
        Button button = PixelUI.CreateButton(column, text, fill, border, icon, height, fontSize, onClick);
        UIFactory.SetSize(button, ButtonWidth, height);
    }

    private void Update()
    {
        // Le logo flotte doucement.
        if (logo != null) logo.localPosition = new Vector3(logo.localPosition.x, Mathf.Sin(Time.unscaledTime * 1.3f) * 5f, 0f);
    }
}
