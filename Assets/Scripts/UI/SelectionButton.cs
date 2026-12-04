using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Carte cliquable de la barre de sélection : image sur un carré d'herbe, nom, prix illustré et raccourci clavier.
/// Affiche si elle est sélectionnée et si le joueur a de quoi payer.
/// </summary>
public class SelectionButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private static readonly Color HoverColor = new Color32(72, 84, 112, 255);
    private static readonly Color SelectedColor = new Color32(104, 82, 34, 255);
    private static readonly Color Grass = new Color32(106, 140, 46, 255);

    private Image background;
    private Image pricePicture;
    private CanvasGroup canvasGroup;
    private TextMeshProUGUI priceLabel;
    private Color priceColor;
    private bool selected;
    private bool hovered;

    public Component Item { get; private set; }
    public int Price { get; private set; }

    public event Action<SelectionButton> Clicked;
    public event Action<SelectionButton> HoverStarted;
    public event Action<SelectionButton> HoverEnded;

    public static SelectionButton Create(Transform parent, Component item, string displayName, Sprite icon,
        int price, Color currencyColor, string hotkey, float width, float height)
    {
        Image background = PixelUI.CreateSmallFrame(displayName + " Button", parent, PixelUI.CardFill, PixelUI.WoodBorder);
        UIFactory.SetSize(background, width, height);

        SelectionButton button = background.gameObject.AddComponent<SelectionButton>();
        button.Item = item;
        button.Price = price;
        button.background = background;
        button.priceColor = currencyColor;
        button.canvasGroup = background.gameObject.AddComponent<CanvasGroup>();

        Button uiButton = background.gameObject.AddComponent<Button>();
        uiButton.transition = Selectable.Transition.None;
        uiButton.onClick.AddListener(() => button.Clicked?.Invoke(button));

        // Carré d'herbe, comme sur le terrain.
        Image ground = UIFactory.CreateImage("Ground", background.transform, Grass);
        ground.raycastTarget = false;
        RectTransform groundRect = ground.rectTransform;
        groundRect.anchorMin = groundRect.anchorMax = groundRect.pivot = new Vector2(0.5f, 1f);
        groundRect.sizeDelta = new Vector2(width - 18f, height - 56f);
        groundRect.anchoredPosition = new Vector2(0f, -9f);

        // Icône
        Image iconImage = UIFactory.CreateImage("Icon", background.transform, Color.white);
        iconImage.sprite = icon;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        iconImage.enabled = icon != null;
        RectTransform iconRect = iconImage.rectTransform;
        iconRect.anchorMin = new Vector2(0.5f, 1f);
        iconRect.anchorMax = new Vector2(0.5f, 1f);
        iconRect.pivot = new Vector2(0.5f, 1f);
        iconRect.sizeDelta = new Vector2(width - 30f, height - 62f);
        iconRect.anchoredPosition = new Vector2(0f, -12f);

        // Nom
        TextMeshProUGUI nameLabel = UIFactory.CreateText("Name", background.transform, displayName, 17f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        nameLabel.enableAutoSizing = true;
        nameLabel.fontSizeMin = 10f;
        nameLabel.fontSizeMax = 17f;
        RectTransform nameRect = nameLabel.rectTransform;
        nameRect.anchorMin = new Vector2(0f, 0f);
        nameRect.anchorMax = new Vector2(1f, 0f);
        nameRect.pivot = new Vector2(0.5f, 0f);
        nameRect.sizeDelta = new Vector2(-8f, 22f);
        nameRect.anchoredPosition = new Vector2(0f, 27f);

        // Prix : illustration de la ressource suivie du montant.
        RectTransform priceRow = UIFactory.CreateRect("Price Row", background.transform);
        priceRow.anchorMin = new Vector2(0f, 0f);
        priceRow.anchorMax = new Vector2(1f, 0f);
        priceRow.pivot = new Vector2(0.5f, 0f);
        priceRow.sizeDelta = new Vector2(-8f, 20f);
        priceRow.anchoredPosition = new Vector2(0f, 8f);
        HorizontalLayoutGroup row = priceRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 5f;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = false;

        button.pricePicture = PixelUI.CreatePicture("Currency", priceRow,
            PixelUI.Art(item is UnitObject ? PixelUI.BreadArt : PixelUI.CoinsArt), Color.white);
        UIFactory.SetSize(button.pricePicture, 20f, 20f);
        button.priceLabel = UIFactory.CreateText("Price", priceRow, price.ToString(), 16f, currencyColor, TextAlignmentOptions.Center, FontStyles.Bold);
        button.priceLabel.overflowMode = TextOverflowModes.Overflow;

        // Raccourci
        if (!string.IsNullOrEmpty(hotkey))
        {
            Image key = UIFactory.CreateImage("Hotkey", background.transform, new Color(0.06f, 0.06f, 0.09f, 0.85f));
            key.raycastTarget = false;
            RectTransform keyRect = key.rectTransform;
            keyRect.anchorMin = keyRect.anchorMax = keyRect.pivot = new Vector2(0f, 1f);
            keyRect.sizeDelta = new Vector2(20f, 20f);
            keyRect.anchoredPosition = new Vector2(7f, -7f);
            TextMeshProUGUI keyLabel = UIFactory.CreateText("Label", key.transform, hotkey, 13f, PixelUI.Parchment,
                TextAlignmentOptions.Center, FontStyles.Bold);
            UIFactory.Stretch(keyLabel.rectTransform);
        }

        button.Refresh();
        return button;
    }

    public void SetSelected(bool value)
    {
        if (selected == value) return;
        selected = value;
        Refresh();
    }

    /// <summary>Remplace le texte du prix (ex. nombre de troupes restantes pendant l'attaque).</summary>
    public void SetPriceText(string text)
    {
        if (priceLabel.text != text) priceLabel.text = text;
    }

    /// <summary>Change l'illustration à côté du prix (nourriture, troupes à placer, verrou).</summary>
    public void SetPricePicture(Sprite picture)
    {
        if (pricePicture.sprite != picture) pricePicture.sprite = picture;
    }

    public void SetAffordable(bool affordable)
    {
        canvasGroup.alpha = affordable || selected ? 1f : 0.5f;
        priceLabel.color = affordable ? priceColor : new Color(1f, 0.35f, 0.35f);
    }

    private void Refresh()
    {
        Color fill = selected ? SelectedColor : hovered ? HoverColor : PixelUI.CardFill;
        background.sprite = PixelUI.Frame(fill, selected ? PixelUI.Gold : PixelUI.WoodBorder, false);
    }

    /// <summary>Une carte cachée (changement d'onglet) ne reçoit pas la sortie de la souris.</summary>
    private void OnDisable()
    {
        if (!hovered) return;
        hovered = false;
        Refresh();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        Refresh();
        HoverStarted?.Invoke(this);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        Refresh();
        HoverEnded?.Invoke(this);
    }
}
