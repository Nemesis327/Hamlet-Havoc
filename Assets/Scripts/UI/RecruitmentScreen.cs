using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static PixelLayout;

/// <summary>
/// Écran de la phase de préparation : un fond plein cache le village adverse et, au centre,
/// le joueur achète ses troupes avec la nourriture (+ / −). Elles rejoignent son armée
/// (<see cref="UnitInventory"/>) et seront placées pendant l'attaque.
/// Survoler une troupe affiche ses caractéristiques sous forme de jauges illustrées.
/// L'interface est construite en code ; ce composant doit être sous un Canvas,
/// au-dessus de la barre de sélection et en dessous du bandeau de phase.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class RecruitmentScreen : MonoBehaviour
{
    private class Card
    {
        public UnitObject Unit;
        public CanvasGroup Group;
        public GameObject CountBadge;
        public TextMeshProUGUI Count;
        public TextMeshProUGUI Price;
        public Image PricePicture;
        public Button Minus;
        public Button Plus;
    }

    private const int Columns = 4;
    private const float CardWidth = 180f, CardHeight = 232f, Spacing = 14f, Margin = 36f;
    private const float HeaderHeight = 132f, DetailsWidth = 340f;

    private static readonly Color Backdrop = new Color32(52, 56, 66, 255);
    private static readonly Color Missing = new Color32(255, 104, 90, 255);

    [Header("Références (trouvées automatiquement si vides)")]
    [SerializeField] private GameRules gameRules;
    [SerializeField] private Money money;
    [SerializeField] private UnitInventory army;
    [SerializeField] private SelectionBar selectionBar;
    private PlacementSystem placementSystem;
    private UnitPlacementSystem unitPlacementSystem;

    [Header("Apparence")]
    [SerializeField] private Color foodColor = new Color(0.55f, 0.9f, 0.35f);

    private readonly List<Card> cards = new List<Card>();
    private GameObject content;
    private TextMeshProUGUI foodLabel;
    private TextMeshProUGUI armyLabel;
    private RectTransform detailsPanel;
    private GameObject detailsContent;

    private void Start()
    {
        if (gameRules == null)
        {
            GameObject rulesObject = GameObject.FindGameObjectWithTag("GameRules");
            gameRules = rulesObject != null ? rulesObject.GetComponent<GameRules>() : FindAnyObjectByType<GameRules>();
        }
        if (money == null)
        {
            GameObject resources = GameObject.FindGameObjectWithTag("ResourcesManager");
            money = resources != null ? resources.GetComponent<Money>() : FindAnyObjectByType<Money>();
        }
        if (army == null && money != null) army = money.GetComponent<UnitInventory>();
        if (selectionBar == null) selectionBar = FindAnyObjectByType<SelectionBar>();
        placementSystem = FindAnyObjectByType<PlacementSystem>();
        unitPlacementSystem = FindAnyObjectByType<UnitPlacementSystem>();

        Build();
    }

    // ------------------------------------------------------------------
    // Construction de l'interface
    // ------------------------------------------------------------------

    private void Build()
    {
        foreach (Transform child in transform) Destroy(child.gameObject);
        cards.Clear();

        RectTransform root = (RectTransform)transform;
        UIFactory.Stretch(root);

        // Fond plein écran : il cache le terrain et bloque les clics.
        Image background = UIFactory.CreateImage("Background", root, Backdrop);
        UIFactory.Stretch(background.rectTransform);
        content = background.gameObject;

        int unitCount = selectionBar != null ? selectionBar.UnitPrefabs.Count : 0;
        int rows = Mathf.Max(1, Mathf.CeilToInt(unitCount / (float)Columns));
        float gridWidth = Columns * CardWidth + (Columns - 1) * Spacing;
        float gridHeight = rows * CardHeight + (rows - 1) * Spacing;

        Image panel = PixelUI.CreateFrame("Panel", background.transform, PixelUI.PanelFill, PixelUI.GoldBorder);
        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(Margin * 2f + gridWidth + 24f + DetailsWidth, HeaderHeight + gridHeight + Margin);
        panelRect.anchoredPosition = new Vector2(0f, -50f); // laisse la place du bandeau

        Image helmet = PixelUI.CreatePicture("Helmet", panelRect, PixelUI.Art(PixelUI.HelmetArt), Color.white);
        Place(helmet.rectTransform, Margin, 34f, 68f, 64f);
        TextMeshProUGUI title = PixelUI.CreateTitle("Title", panelRect, "RECRUTEMENT", 40f, PixelUI.Gold, TextAlignmentOptions.Left);
        Place(title.rectTransform, Margin + 86f, 24f, 380f, 52f);
        TextMeshProUGUI subtitle = UIFactory.CreateText("Subtitle", panelRect, "La nourriture non dépensée est perdue.",
            18f, PixelUI.Muted, TextAlignmentOptions.Left);
        Place(subtitle.rectTransform, Margin + 86f, 76f, 420f, 24f);

        foodLabel = CreateCounter(panelRect, Margin + 244f, "NOURRITURE", PixelUI.BreadArt, foodColor);
        armyLabel = CreateCounter(panelRect, Margin, "ARMÉE", PixelUI.HelmetArt, PixelUI.Parchment);

        RectTransform grid = UIFactory.CreateRect("Cards", panelRect);
        Place(grid, Margin, HeaderHeight, gridWidth, gridHeight);
        GridLayoutGroup layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = new Vector2(CardWidth, CardHeight);
        layout.spacing = new Vector2(Spacing, Spacing);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = Columns;

        if (selectionBar != null)
            foreach (UnitObject unit in selectionBar.UnitPrefabs)
                if (unit != null) cards.Add(CreateCard(grid, unit));

        Image details = PixelUI.CreateFrame("Details", panelRect, PixelUI.CardFill, PixelUI.WoodBorder, false);
        details.raycastTarget = false;
        detailsPanel = details.rectTransform;
        PlaceRight(detailsPanel, Margin, HeaderHeight, DetailsWidth, gridHeight);
        ShowDetails(null);

        content.SetActive(false);
    }

    /// <summary>Compteur illustré en haut à droite.</summary>
    private static TextMeshProUGUI CreateCounter(RectTransform panel, float right, string caption, string[] art, Color color)
    {
        Image frame = PixelUI.CreateSmallFrame(caption, panel, PixelUI.CardFill, PixelUI.WoodBorder);
        PlaceRight(frame.rectTransform, right, 32f, 230f, 76f);

        Image picture = PixelUI.CreatePicture("Picture", frame.transform, PixelUI.Art(art), Color.white);
        Place(picture.rectTransform, 18f, 14f, 50f, 48f);
        TextMeshProUGUI label = UIFactory.CreateText("Caption", frame.transform, caption, 14f, PixelUI.Muted,
            TextAlignmentOptions.Right, FontStyles.Bold);
        PlaceRight(label.rectTransform, 18f, 11f, 130f, 18f);
        TextMeshProUGUI amount = PixelUI.CreateTitle("Amount", frame.transform, "", 34f, color, TextAlignmentOptions.Right);
        amount.characterSpacing = 0f;
        PlaceRight(amount.rectTransform, 18f, 28f, 130f, 38f);
        return amount;
    }

    private Card CreateCard(Transform parent, UnitObject unit)
    {
        Card card = new Card { Unit = unit };
        Image background = PixelUI.CreateSmallFrame(unit.name + " Card", parent, PixelUI.CardFill, PixelUI.WoodBorder);
        card.Group = background.gameObject.AddComponent<CanvasGroup>();

        EventTrigger trigger = background.gameObject.AddComponent<EventTrigger>();
        AddTrigger(trigger, EventTriggerType.PointerEnter, () => ShowDetails(unit));
        AddTrigger(trigger, EventTriggerType.PointerExit, () => ShowDetails(null));

        Image ground = UIFactory.CreateImage("Ground", background.transform, Grass);
        ground.raycastTarget = false;
        Place(ground.rectTransform, 11f, 11f, CardWidth - 22f, 110f);
        Image icon = PixelUI.CreatePicture("Icon", ground.transform, Icon(unit), Color.white);
        icon.enabled = icon.sprite != null;
        UIFactory.Stretch(icon.rectTransform, 8f, 8f, 6f, 6f);

        Image badge = PixelUI.CreateSmallFrame("Count", ground.transform, PixelUI.PanelFill, PixelUI.GoldBorder);
        badge.raycastTarget = false;
        PlaceRight(badge.rectTransform, -2f, -2f, 58f, 36f);
        card.CountBadge = badge.gameObject;
        card.Count = UIFactory.CreateText("Label", badge.transform, "", 20f, PixelUI.Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.Stretch(card.Count.rectTransform);

        TextMeshProUGUI nameLabel = PixelUI.CreateTitle("Name", background.transform, DisplayName(unit), 19f, PixelUI.Parchment);
        nameLabel.characterSpacing = 0f;
        nameLabel.enableAutoSizing = true;
        nameLabel.fontSizeMin = 11f;
        nameLabel.fontSizeMax = 19f;
        Place(nameLabel.rectTransform, 10f, 126f, CardWidth - 20f, 24f);

        RectTransform price = Row(background.transform, 6f);
        Place(price, 10f, 152f, CardWidth - 20f, 24f);
        card.PricePicture = PixelUI.CreatePicture("Currency", price, PixelUI.Art(PixelUI.BreadArt), Color.white);
        UIFactory.SetSize(card.PricePicture, 24f, 24f);
        card.Price = UIFactory.CreateText("Price", price, "", 18f, foodColor, TextAlignmentOptions.Center, FontStyles.Bold);
        card.Price.overflowMode = TextOverflowModes.Overflow;

        card.Minus = CreateSmallButton(background.transform, "-", PixelUI.DangerFill, 12f, () => Dismiss(unit));
        card.Plus = CreateSmallButton(background.transform, "+", new Color32(58, 128, 56, 255), CardWidth - 12f - 74f,
            () => Recruit(unit));
        return card;
    }

    private static Button CreateSmallButton(Transform parent, string text, Color fill, float left,
        UnityEngine.Events.UnityAction onClick)
    {
        Image image = PixelUI.CreateSmallFrame(text + " Button", parent, fill, PixelUI.WoodBorder);
        Place(image.rectTransform, left, CardHeight - 12f - 40f, 74f, 40f);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.88f, 0.88f, 0.88f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = colors.normalColor;
        colors.pressedColor = new Color(0.65f, 0.65f, 0.65f);
        colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.7f);
        button.colors = colors;
        button.onClick.AddListener(onClick);
        TextMeshProUGUI label = PixelUI.CreateTitle("Label", image.transform, text, 30f, PixelUI.Parchment);
        UIFactory.Stretch(label.rectTransform, 0f, 0f, 0f, 4f);
        return button;
    }

    private static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }

    private static void Place(RectTransform rect, float left, float top, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(left, -top);
    }

    private static void PlaceRight(RectTransform rect, float right, float top, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(-right, -top);
    }

    // ------------------------------------------------------------------
    // Comportement
    // ------------------------------------------------------------------

    private bool IsOpen => gameRules != null && gameRules.isPlaying() && !gameRules.IsAwaitingPlayer
                           && gameRules.getPhase() == GameRules.PreparationPhase;

    /// <summary>En 1v1, la nourriture et l'armée sont celles du joueur actif.</summary>
    private void FollowActivePlayer()
    {
        if (placementSystem != null && placementSystem.ActiveMoney != null) money = placementSystem.ActiveMoney;
        if (unitPlacementSystem != null && unitPlacementSystem.Army != null) army = unitPlacementSystem.Army;
        else if (money != null) army = money.GetComponent<UnitInventory>();
    }

    private void Recruit(UnitObject unit)
    {
        if (!IsOpen || army == null || PlacementCoordinator.InputLocked) return;
        if (!army.IsUnlocked(unit))
            Feedback.Refuse("Troupe verrouillée : il vous faut le bâtiment « " + unit.RequiredBuilding + " ».");
        else if (!army.TryRecruit(unit, money))
            Feedback.Refuse("Pas assez de nourriture : " + unit.GetPrice() + " requis.");
    }

    private void Dismiss(UnitObject unit)
    {
        if (IsOpen && army != null) army.TryDismiss(unit, money);
    }

    private void Update()
    {
        if (content == null) return;
        FollowActivePlayer();
        bool open = IsOpen;
        if (content.activeSelf != open) content.SetActive(open);
        if (!open || money == null) return;

        int food = money.GetFood();
        foodLabel.text = food.ToString();
        armyLabel.text = (army != null ? army.getNumberOfUnitsInInventory() : 0).ToString();

        foreach (Card card in cards)
        {
            int count = army != null ? army.CountOf(card.Unit) : 0;
            bool unlocked = army == null || army.IsUnlocked(card.Unit);
            bool affordable = unlocked && food >= card.Unit.GetPrice();
            card.Count.text = "x" + count;
            card.CountBadge.SetActive(count > 0);
            card.Group.alpha = affordable || count > 0 ? 1f : 0.6f;
            card.Price.text = unlocked ? card.Unit.GetPrice().ToString() : card.Unit.RequiredBuilding;
            card.Price.color = affordable ? foodColor : Missing;
            card.PricePicture.sprite = unlocked ? PixelUI.Art(PixelUI.BreadArt) : PixelUI.Icon(PixelUI.LockIcon);
            card.Plus.interactable = affordable;
            card.Minus.interactable = count > 0;
        }
    }

    /// <summary>Fiche de la troupe survolée : image, description et jauges comparées aux autres troupes.</summary>
    private void ShowDetails(UnitObject unit)
    {
        if (detailsPanel == null) return;
        if (detailsContent != null)
        {
            detailsContent.SetActive(false);
            Destroy(detailsContent);
        }
        RectTransform box = UIFactory.CreateRect("Content", detailsPanel);
        UIFactory.Stretch(box, 22f, 22f, 20f, 20f);
        detailsContent = box.gameObject;
        VerticalLayoutGroup column = AddColumn(detailsContent, 8f, new RectOffset());

        if (unit == null)
        {
            RectTransform row = Row(box, 0f);
            Image helmet = PixelUI.CreatePicture("Helmet", row, PixelUI.Art(PixelUI.HelmetArt), new Color(1f, 1f, 1f, 0.45f));
            UIFactory.SetSize(helmet, 130f, 124f);
            Label(box, "Survolez une troupe", 22f, PixelUI.Muted, -1f);
            return;
        }

        column.childAlignment = TextAnchor.UpperCenter;
        Label(box, DisplayName(unit), 28f, PixelUI.Gold, -1f);

        string description = unit.GetDescription();
        if (!string.IsNullOrWhiteSpace(description))
        {
            TextMeshProUGUI text = UIFactory.CreateText("Description", box, description, 17f, PixelUI.Parchment,
                TextAlignmentOptions.Center, FontStyles.Italic);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = true;
            text.fontSizeMin = 11f;
            text.fontSizeMax = 17f;
            UIFactory.SetSize(text, -1f, 84f);
        }

        AddGauge(box, PixelUI.HeartIcon, new Color32(236, 86, 92, 255), "Vie", unit, u => u.GetHpMax());
        AddGauge(box, PixelUI.SwordIcon, PixelUI.Parchment, "Dégâts aux troupes", unit, u => u.GetDpsOnEnemy());
        AddGauge(box, PixelUI.HouseIcon, PixelUI.Fire, "Dégâts aux bâtiments", unit, u => u.GetDpsOnBuilding());
        AddGauge(box, PixelUI.BootIcon, new Color32(120, 190, 255, 255), "Vitesse", unit, u => u.GetMoveSpeed());
        AddGauge(box, PixelUI.RangeIcon, PixelUI.Gold, "Portée", unit, u => u.GetRange());

        Label(box, "Cible : " + TargetName(unit.GetTargetType()), 18f, PixelUI.Muted, -1f);
        if (unit.NeedsBuilding) Label(box, "Nécessite : " + unit.RequiredBuilding, 18f, PixelUI.Gold, -1f);
    }

    private void AddGauge(Transform parent, string[] icon, Color color, string caption, UnitObject unit,
        System.Func<UnitObject, float> stat)
    {
        float best = 0f;
        foreach (Card card in cards) best = Mathf.Max(best, stat(card.Unit));
        float value = stat(unit);

        RectTransform row = UIFactory.CreateRect(caption, parent);
        UIFactory.SetSize(row, -1f, 38f);
        Image picture = PixelUI.CreatePicture("Icon", row, PixelUI.Icon(icon), color);
        Place(picture.rectTransform, 0f, 5f, 28f, 28f);
        TextMeshProUGUI label = UIFactory.CreateText("Caption", row, caption, 15f, PixelUI.Muted, TextAlignmentOptions.Left);
        Place(label.rectTransform, 40f, 0f, 190f, 18f);

        Image bar = UIFactory.CreateImage("Bar", row, new Color32(18, 18, 26, 255));
        bar.raycastTarget = false;
        Place(bar.rectTransform, 40f, 21f, 190f, 14f);
        if (best > 0f && value > 0f)
        {
            Image fill = UIFactory.CreateImage("Fill", bar.transform, color);
            fill.raycastTarget = false;
            UIFactory.Stretch(fill.rectTransform, 2f, 2f, 2f, 2f);
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(value / best), 1f);
        }

        TextMeshProUGUI number = PixelUI.CreateTitle("Value", row, value.ToString("0.#"), 20f, PixelUI.Parchment,
            TextAlignmentOptions.Right);
        number.characterSpacing = 0f;
        PlaceRight(number.rectTransform, 0f, 9f, 56f, 26f);
    }

    private static string TargetName(TargetType type)
    {
        switch (type)
        {
            case TargetType.Unit: return "troupes";
            case TargetType.Building: return "bâtiments";
            case TargetType.Defense: return "défenses";
            default: return "tout";
        }
    }

    private static string DisplayName(UnitObject unit)
    {
        string text = string.IsNullOrWhiteSpace(unit.GetName()) ? unit.name.Replace(" Variant", string.Empty) : unit.GetName();
        return text.Length > 0 ? char.ToUpper(text[0]) + text.Substring(1) : text;
    }

    private static Sprite Icon(UnitObject unit)
    {
        if (unit.GetSprite() != null) return unit.GetSprite();
        foreach (SpriteRenderer spriteRenderer in unit.GetComponentsInChildren<SpriteRenderer>(true))
            if (spriteRenderer.sprite != null) return spriteRenderer.sprite;
        return null;
    }
}
