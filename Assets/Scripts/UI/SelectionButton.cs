using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Carte cliquable de la barre de sélection : icône, nom, prix et raccourci clavier.
/// Affiche si elle est sélectionnée et si le joueur a de quoi payer.
/// </summary>
public class SelectionButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private static readonly Color NormalColor = new Color(0.18f, 0.2f, 0.26f, 1f);
    private static readonly Color HoverColor = new Color(0.25f, 0.28f, 0.36f, 1f);
    private static readonly Color SelectedColor = new Color(0.36f, 0.31f, 0.14f, 1f);
    private static readonly Color SelectedBorder = new Color(1f, 0.82f, 0.25f, 1f);

    private Image background;
    private Outline border;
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
        Image background = UIFactory.CreateImage(displayName + " Button", parent, NormalColor);
        UIFactory.SetSize(background, width, height);

        SelectionButton button = background.gameObject.AddComponent<SelectionButton>();
        button.Item = item;
        button.Price = price;
        button.background = background;
        button.priceColor = currencyColor;
        button.canvasGroup = background.gameObject.AddComponent<CanvasGroup>();
        button.border = background.gameObject.AddComponent<Outline>();
        button.border.effectDistance = new Vector2(3f, -3f);

        Button uiButton = background.gameObject.AddComponent<Button>();
        uiButton.transition = Selectable.Transition.None;
        uiButton.onClick.AddListener(() => button.Clicked?.Invoke(button));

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
        iconRect.sizeDelta = new Vector2(width - 34f, height - 62f);
        iconRect.anchoredPosition = new Vector2(0f, -8f);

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
        nameRect.anchoredPosition = new Vector2(0f, 26f);

        // Prix
        button.priceLabel = UIFactory.CreateText("Price", background.transform, price.ToString(), 16f, currencyColor, TextAlignmentOptions.Center, FontStyles.Bold);
        RectTransform priceRect = button.priceLabel.rectTransform;
        priceRect.anchorMin = new Vector2(0f, 0f);
        priceRect.anchorMax = new Vector2(1f, 0f);
        priceRect.pivot = new Vector2(0.5f, 0f);
        priceRect.sizeDelta = new Vector2(-8f, 20f);
        priceRect.anchoredPosition = new Vector2(0f, 5f);

        // Raccourci
        if (!string.IsNullOrEmpty(hotkey))
        {
            TextMeshProUGUI hotkeyLabel = UIFactory.CreateText("Hotkey", background.transform, hotkey, 14f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.TopLeft);
            RectTransform hotkeyRect = hotkeyLabel.rectTransform;
            hotkeyRect.anchorMin = hotkeyRect.anchorMax = new Vector2(0f, 1f);
            hotkeyRect.pivot = new Vector2(0f, 1f);
            hotkeyRect.sizeDelta = new Vector2(24f, 20f);
            hotkeyRect.anchoredPosition = new Vector2(6f, -4f);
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

    public void SetAffordable(bool affordable)
    {
        canvasGroup.alpha = affordable || selected ? 1f : 0.5f;
        priceLabel.color = affordable ? priceColor : new Color(1f, 0.35f, 0.35f);
    }

    private void Refresh()
    {
        background.color = selected ? SelectedColor : hovered ? HoverColor : NormalColor;
        border.effectColor = selected ? SelectedBorder : new Color(0f, 0f, 0f, 0.5f);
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
