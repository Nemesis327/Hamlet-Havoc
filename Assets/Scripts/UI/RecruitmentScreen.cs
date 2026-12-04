using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Écran de la phase de préparation : un fond gris cache le village adverse et, au centre,
/// le joueur achète ses troupes avec la nourriture (+ / −). Elles rejoignent son armée
/// (<see cref="UnitInventory"/>) et seront placées pendant l'attaque.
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
        public TextMeshProUGUI Count;
        public TextMeshProUGUI Price;
        public Button Minus;
        public Button Plus;
    }

    [Header("Références (trouvées automatiquement si vides)")]
    [SerializeField] private GameRules gameRules;
    [SerializeField] private Money money;
    [SerializeField] private UnitInventory army;
    [SerializeField] private SelectionBar selectionBar;
    private PlacementSystem placementSystem;
    private UnitPlacementSystem unitPlacementSystem;

    [Header("Apparence")]
    [SerializeField] private Color backgroundColor = new Color(0.34f, 0.35f, 0.38f, 1f);
    [SerializeField] private Color panelColor = new Color(0.07f, 0.08f, 0.11f, 0.95f);
    [SerializeField] private Color cardColor = new Color(0.18f, 0.2f, 0.26f, 1f);
    [SerializeField] private Color foodColor = new Color(0.55f, 0.9f, 0.35f);
    [SerializeField] private Vector2 cardSize = new Vector2(160f, 200f);
    [SerializeField, Min(1)] private int columns = 4;

    private readonly List<Card> cards = new List<Card>();
    private GameObject content;
    private TextMeshProUGUI foodLabel;
    private TextMeshProUGUI armyLabel;
    private TextMeshProUGUI detailsTitle;
    private TextMeshProUGUI detailsBody;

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

        // Fond gris plein écran : il cache le terrain et bloque les clics.
        Image background = UIFactory.CreateImage("Background", root, backgroundColor);
        UIFactory.Stretch(background.rectTransform);
        content = background.gameObject;

        int unitCount = selectionBar != null ? selectionBar.UnitPrefabs.Count : 0;
        int rows = Mathf.Max(1, Mathf.CeilToInt(unitCount / (float)columns));
        const float spacing = 14f, margin = 30f, header = 110f, detailsWidth = 300f;
        float gridWidth = columns * cardSize.x + (columns - 1) * spacing;
        float gridHeight = rows * cardSize.y + (rows - 1) * spacing;

        Image panel = UIFactory.CreateImage("Panel", background.transform, panelColor);
        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(margin * 3f + gridWidth + detailsWidth, header + gridHeight + margin);
        panel.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.15f);

        TextMeshProUGUI title = UIFactory.CreateText("Title", panelRect, "<b>RECRUTEMENT</b>", 30f, Color.white, TextAlignmentOptions.TopLeft);
        Place(title.rectTransform, margin, 18f, 400f, 40f);
        TextMeshProUGUI subtitle = UIFactory.CreateText("Subtitle", panelRect,
            "Achetez vos troupes avec la nourriture. Vous les placerez pendant l'attaque.",
            16f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.TopLeft);
        Place(subtitle.rectTransform, margin, 62f, gridWidth, 24f);

        foodLabel = UIFactory.CreateText("Food", panelRect, "", 30f, foodColor, TextAlignmentOptions.TopRight, FontStyles.Bold);
        PlaceRight(foodLabel.rectTransform, margin, 16f, detailsWidth, 40f);
        armyLabel = UIFactory.CreateText("Army", panelRect, "", 18f, Color.white, TextAlignmentOptions.TopRight);
        PlaceRight(armyLabel.rectTransform, margin, 60f, detailsWidth, 26f);

        RectTransform grid = UIFactory.CreateRect("Cards", panelRect);
        Place(grid, margin, header, gridWidth, gridHeight);
        GridLayoutGroup layout = grid.gameObject.AddComponent<GridLayoutGroup>();
        layout.cellSize = cardSize;
        layout.spacing = new Vector2(spacing, spacing);
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = columns;

        if (selectionBar != null)
            foreach (UnitObject unit in selectionBar.UnitPrefabs)
                if (unit != null) cards.Add(CreateCard(grid, unit));

        Image details = UIFactory.CreateImage("Details", panelRect, new Color(1f, 1f, 1f, 0.05f));
        details.raycastTarget = false;
        PlaceRight(details.rectTransform, margin, header, detailsWidth, gridHeight);
        detailsTitle = UIFactory.CreateText("Title", details.transform, "", 22f, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        UIFactory.Stretch(detailsTitle.rectTransform, 14f, 14f, 12f, 0f);
        detailsBody = UIFactory.CreateText("Body", details.transform, "", 16f, new Color(0.88f, 0.9f, 0.95f), TextAlignmentOptions.TopLeft);
        detailsBody.textWrappingMode = TextWrappingModes.Normal;
        detailsBody.overflowMode = TextOverflowModes.Overflow;
        UIFactory.Stretch(detailsBody.rectTransform, 14f, 14f, 46f, 12f);
        ShowDetails(null);

        content.SetActive(false);
    }

    private Card CreateCard(Transform parent, UnitObject unit)
    {
        Card card = new Card { Unit = unit };
        Image background = UIFactory.CreateImage(unit.name + " Card", parent, cardColor);
        background.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.5f);
        card.Group = background.gameObject.AddComponent<CanvasGroup>();

        EventTrigger trigger = background.gameObject.AddComponent<EventTrigger>();
        AddTrigger(trigger, EventTriggerType.PointerEnter, () => ShowDetails(unit));
        AddTrigger(trigger, EventTriggerType.PointerExit, () => ShowDetails(null));

        Image icon = UIFactory.CreateImage("Icon", background.transform, Color.white);
        icon.sprite = Icon(unit);
        icon.enabled = icon.sprite != null;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        RectTransform iconRect = icon.rectTransform;
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 1f);
        iconRect.pivot = new Vector2(0.5f, 1f);
        iconRect.sizeDelta = new Vector2(cardSize.x - 40f, cardSize.y - 100f);
        iconRect.anchoredPosition = new Vector2(0f, -8f);

        TextMeshProUGUI nameLabel = UIFactory.CreateText("Name", background.transform, DisplayName(unit), 17f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        nameLabel.enableAutoSizing = true;
        nameLabel.fontSizeMin = 11f;
        nameLabel.fontSizeMax = 17f;
        PlaceBottom(nameLabel.rectTransform, 64f, 22f);

        card.Price = UIFactory.CreateText("Price", background.transform, unit.GetPrice() + " nourriture", 15f, foodColor, TextAlignmentOptions.Center, FontStyles.Bold);
        PlaceBottom(card.Price.rectTransform, 44f, 20f);

        card.Count = UIFactory.CreateText("Count", background.transform, "", 22f, new Color(1f, 0.82f, 0.3f), TextAlignmentOptions.TopRight, FontStyles.Bold);
        RectTransform countRect = card.Count.rectTransform;
        countRect.anchorMin = countRect.anchorMax = new Vector2(1f, 1f);
        countRect.pivot = new Vector2(1f, 1f);
        countRect.sizeDelta = new Vector2(60f, 30f);
        countRect.anchoredPosition = new Vector2(-8f, -6f);

        card.Minus = CreateSmallButton(background.transform, "-", new Vector2(0f, 0f), new Vector2(8f, 8f), () => Dismiss(unit));
        card.Plus = CreateSmallButton(background.transform, "+", new Vector2(1f, 0f), new Vector2(-8f, 8f), () => Recruit(unit));
        return card;
    }

    private Button CreateSmallButton(Transform parent, string text, Vector2 anchor, Vector2 position, UnityEngine.Events.UnityAction onClick)
    {
        Image image = UIFactory.CreateImage(text + " Button", parent, new Color(0.3f, 0.33f, 0.42f, 1f));
        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.sizeDelta = new Vector2(64f, 32f);
        rect.anchoredPosition = position;
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);
        TextMeshProUGUI label = UIFactory.CreateText("Label", image.transform, text, 24f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.Stretch(label.rectTransform);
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

    private static void PlaceBottom(RectTransform rect, float bottom, float height)
    {
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(-8f, height);
        rect.anchoredPosition = new Vector2(0f, bottom);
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
            Feedback.Refuse("Troupe verrouillée : il vous faut " + unit.ArenaRequirement + ".");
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
        foodLabel.text = "Nourriture  " + food;
        int total = army != null ? army.getNumberOfUnitsInInventory() : 0;
        armyLabel.text = "Armée : " + total + (total > 1 ? " troupes" : " troupe");

        foreach (Card card in cards)
        {
            int count = army != null ? army.CountOf(card.Unit) : 0;
            bool unlocked = army == null || army.IsUnlocked(card.Unit);
            bool affordable = unlocked && food >= card.Unit.GetPrice();
            card.Count.text = count > 0 ? "x" + count : "";
            card.Group.alpha = affordable || count > 0 ? 1f : 0.5f;
            card.Price.text = unlocked ? card.Unit.GetPrice() + " nourriture" : "Requis : " + card.Unit.ArenaRequirement;
            card.Price.color = affordable ? foodColor : new Color(1f, 0.35f, 0.35f);
            card.Plus.interactable = affordable;
            card.Minus.interactable = count > 0;
        }
    }

    private void ShowDetails(UnitObject unit)
    {
        if (detailsTitle == null) return;
        if (unit == null)
        {
            detailsTitle.text = "Caractéristiques";
            detailsBody.text = "Survolez une troupe pour voir ses caractéristiques.\n\n"
                               + "La nourriture non dépensée est perdue au début de l'attaque.";
            return;
        }

        detailsTitle.text = DisplayName(unit);
        string description = unit.GetDescription();
        string requirement = unit.RequiredArenas > 0 ? "<color=#FFD24D>Nécessite " + unit.ArenaRequirement + "</color>\n" : "";
        detailsBody.text = requirement + (string.IsNullOrWhiteSpace(description) ? "" : "<i>" + description + "</i>\n\n")
                           + unit.GetStatsDescription();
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
