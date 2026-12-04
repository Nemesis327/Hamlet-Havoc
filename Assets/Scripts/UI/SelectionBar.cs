using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Barre de sélection en bas de l'écran, construite automatiquement à partir des listes de prefabs :
/// une section Bâtiments (payés en argent) et une section Unités (payées en nourriture).
/// Survoler une carte affiche ses caractéristiques, cliquer la sélectionne (re-cliquer désélectionne),
/// les touches 1 à 9 servent de raccourcis.
/// Pour ajouter un bâtiment ou une unité : glisser son prefab dans la liste correspondante.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class SelectionBar : MonoBehaviour
{
    [Header("Contenu")]
    [SerializeField] private BuildingObject[] buildingPrefabs = new BuildingObject[0];
    [SerializeField] private UnitObject[] unitPrefabs = new UnitObject[0];

    [Header("Références (trouvées automatiquement si vides)")]
    [SerializeField] private PlacementSystem placementSystem;
    [SerializeField] private UnitPlacementSystem unitPlacementSystem;
    [SerializeField] private Money money;
    private GameRules gameRules;
    private UnitInventory army;

    /// <summary>Unités proposées (servent aussi à l'écran de recrutement).</summary>
    public IReadOnlyList<UnitObject> UnitPrefabs => unitPrefabs;
    /// <summary>Bâtiments proposés (servent aussi au chargement d'un village).</summary>
    public IReadOnlyList<BuildingObject> BuildingPrefabs => buildingPrefabs;

    [Header("Apparence")]
    [SerializeField] private float barHeight = 190f;
    [SerializeField] private Vector2 cardSize = new Vector2(112f, 132f);
    [SerializeField] private Color panelColor = new Color(0.07f, 0.08f, 0.11f, 0.9f);
    [SerializeField] private Color goldColor = new Color(1f, 0.82f, 0.3f);
    [SerializeField] private Color foodColor = new Color(0.55f, 0.9f, 0.35f);

    private const float ResourcesWidth = 290f;

    private readonly List<SelectionButton> buttons = new List<SelectionButton>();
    private RectTransform infoPanel;
    private TextMeshProUGUI infoTitle;
    private TextMeshProUGUI infoBody;
    private TextMeshProUGUI goldLabel;
    private TextMeshProUGUI foodLabel;

    private void Start()
    {
        if (placementSystem == null) placementSystem = FindAnyObjectByType<PlacementSystem>();
        if (unitPlacementSystem == null) unitPlacementSystem = FindAnyObjectByType<UnitPlacementSystem>();
        if (money == null)
        {
            GameObject resources = GameObject.FindGameObjectWithTag("ResourcesManager");
            money = resources != null ? resources.GetComponent<Money>() : FindAnyObjectByType<Money>();
        }
        if (money != null) army = money.GetComponent<UnitInventory>();
        GameObject rulesObject = GameObject.FindGameObjectWithTag("GameRules");
        gameRules = rulesObject != null ? rulesObject.GetComponent<GameRules>() : FindAnyObjectByType<GameRules>();

        Build();
        PlacementCoordinator.SelectionChanged += RefreshSelection;
        RefreshSelection();
    }

    private void OnDestroy()
    {
        PlacementCoordinator.SelectionChanged -= RefreshSelection;
    }

    private void Update()
    {
        FollowActivePlayer();
        RefreshMoney();
        HandleHotkeys();
    }

    /// <summary>En 1v1, l'argent et l'armée affichés sont ceux du joueur actif.</summary>
    private void FollowActivePlayer()
    {
        if (placementSystem != null && placementSystem.ActiveMoney != null) money = placementSystem.ActiveMoney;
        if (unitPlacementSystem != null && unitPlacementSystem.Army != null) army = unitPlacementSystem.Army;
        else if (money != null) army = money.GetComponent<UnitInventory>();
    }

    // ------------------------------------------------------------------
    // Construction de l'interface
    // ------------------------------------------------------------------

    private void Build()
    {
        foreach (Transform child in transform) Destroy(child.gameObject);
        buttons.Clear();

        RectTransform root = (RectTransform)transform;
        root.anchorMin = new Vector2(0f, 0f);
        root.anchorMax = new Vector2(1f, 0f);
        root.pivot = new Vector2(0.5f, 0f);
        root.sizeDelta = new Vector2(0f, barHeight);
        root.anchoredPosition = Vector2.zero;

        Image panel = UIFactory.CreateImage("Panel", root, panelColor);
        UIFactory.Stretch(panel.rectTransform);

        RectTransform content = UIFactory.CreateRect("Content", root);
        UIFactory.Stretch(content, 20f, 20f, 12f, 12f);
        HorizontalLayoutGroup row = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 28f;
        row.childAlignment = TextAnchor.MiddleLeft;
        row.childControlWidth = true;
        row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = false;

        int hotkey = 1;
        if (buildingPrefabs.Length > 0)
        {
            Transform cards = CreateSection(content, "BÂTIMENTS", "payés en argent", goldColor);
            foreach (BuildingObject building in buildingPrefabs)
            {
                if (building == null) continue;
                AddButton(cards, building, Display(building.GetName(), building.name), Icon(building.GetSprite(), building), building.GetPrice(), goldColor, ref hotkey);
            }
        }

        if (unitPrefabs.Length > 0)
        {
            Image separator = UIFactory.CreateImage("Separator", content, new Color(1f, 1f, 1f, 0.12f));
            UIFactory.SetSize(separator, 2f, barHeight - 40f);

            Transform cards = CreateSection(content, "TROUPES", "à placer pendant l'attaque", foodColor);
            foreach (UnitObject unit in unitPrefabs)
            {
                if (unit == null) continue;
                AddButton(cards, unit, Display(unit.GetName(), unit.name), Icon(unit.GetSprite(), unit), unit.GetPrice(), foodColor, ref hotkey);
            }
        }

        RectTransform spacer = UIFactory.CreateRect("Spacer", content);
        spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        CreateResources(content);
        CreateHelp(root);
        CreateInfoPanel(root);
    }

    private Transform CreateSection(Transform parent, string title, string subtitle, Color accent)
    {
        RectTransform section = UIFactory.CreateRect(title, parent);
        VerticalLayoutGroup column = section.gameObject.AddComponent<VerticalLayoutGroup>();
        column.spacing = 6f;
        column.childAlignment = TextAnchor.UpperLeft;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = false;
        column.childForceExpandHeight = false;

        TextMeshProUGUI header = UIFactory.CreateText("Title", section,
            "<b>" + title + "</b>  <size=70%><alpha=#99>" + subtitle, 20f, accent, TextAlignmentOptions.Left);
        UIFactory.SetSize(header, -1f, 26f);

        RectTransform cards = UIFactory.CreateRect("Cards", section);
        HorizontalLayoutGroup cardsRow = cards.gameObject.AddComponent<HorizontalLayoutGroup>();
        cardsRow.spacing = 10f;
        cardsRow.childControlWidth = true;
        cardsRow.childControlHeight = true;
        cardsRow.childForceExpandWidth = false;
        cardsRow.childForceExpandHeight = false;
        return cards;
    }

    private void AddButton(Transform parent, Component item, string displayName, Sprite icon, int price, Color currency, ref int hotkey)
    {
        string hotkeyText = hotkey <= 9 ? hotkey.ToString() : string.Empty;
        SelectionButton button = SelectionButton.Create(parent, item, displayName, icon, price, currency, hotkeyText, cardSize.x, cardSize.y);
        button.Clicked += OnButtonClicked;
        button.HoverStarted += ShowInfo;
        button.HoverEnded += _ => HideInfo();
        buttons.Add(button);
        hotkey++;
    }

    private void CreateResources(Transform parent)
    {
        RectTransform box = UIFactory.CreateRect("Resources", parent);
        VerticalLayoutGroup column = box.gameObject.AddComponent<VerticalLayoutGroup>();
        column.spacing = 8f;
        column.childAlignment = TextAnchor.MiddleRight;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = false;
        UIFactory.SetSize(box, ResourcesWidth, -1f);

        goldLabel = CreateResourceLabel("Gold", box, goldColor);
        foodLabel = CreateResourceLabel("Food", box, foodColor);
    }

    private static TextMeshProUGUI CreateResourceLabel(string name, Transform parent, Color color)
    {
        TextMeshProUGUI label = UIFactory.CreateText(name, parent, "", 30f, color, TextAlignmentOptions.Right, FontStyles.Bold);
        // Le texte rétrécit plutôt que d'être coupé si le montant devient grand.
        label.enableAutoSizing = true;
        label.fontSizeMin = 18f;
        label.fontSizeMax = 30f;
        UIFactory.SetSize(label, ResourcesWidth, 38f);
        return label;
    }

    private void CreateHelp(RectTransform root)
    {
        TextMeshProUGUI help = UIFactory.CreateText("Help", root,
            "Clic gauche : poser   •   Clic droit : annuler   •   Sans sélection : clic = déplacer, clic droit = revendre (50 %, 100 % si posé dans la phase)   •   Zones claires : troupes interdites   •   Échap : annuler / pause",
            16f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
        RectTransform rect = help.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(0f, 24f);
        rect.anchoredPosition = new Vector2(0f, 4f);
    }

    private void CreateInfoPanel(RectTransform root)
    {
        Image background = UIFactory.CreateImage("Info Panel", root, new Color(0.05f, 0.06f, 0.08f, 0.95f));
        background.raycastTarget = false;
        infoPanel = background.rectTransform;
        infoPanel.anchorMin = infoPanel.anchorMax = new Vector2(0f, 1f);
        infoPanel.pivot = new Vector2(0.5f, 0f);
        infoPanel.sizeDelta = new Vector2(320f, 260f);
        background.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.15f);

        infoTitle = UIFactory.CreateText("Title", infoPanel, "", 22f, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        UIFactory.Stretch(infoTitle.rectTransform, 14f, 14f, 10f, 0f);

        infoBody = UIFactory.CreateText("Body", infoPanel, "", 16f, new Color(0.88f, 0.9f, 0.95f), TextAlignmentOptions.TopLeft);
        infoBody.textWrappingMode = TextWrappingModes.Normal;
        infoBody.overflowMode = TextOverflowModes.Overflow;
        UIFactory.Stretch(infoBody.rectTransform, 14f, 14f, 42f, 10f);

        infoPanel.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------
    // Comportement
    // ------------------------------------------------------------------

    /// <summary>Bâtiments en phase de construction, unités en phase de préparation (tout, sans règles de partie).</summary>
    private bool IsAvailableNow(SelectionButton button)
    {
        if (gameRules == null) return true;
        if (!gameRules.isPlaying() || gameRules.IsAwaitingPlayer) return false;
        // Les troupes achetées en préparation se placent pendant l'attaque.
        int phase = button.Item is UnitObject ? GameRules.AttackPhase : GameRules.ConstructionPhase;
        return gameRules.getPhase() == phase;
    }

    /// <summary>Troupes de ce type encore à placer (armée achetée en préparation).</summary>
    private int TroopsLeft(UnitObject unit) => army != null ? army.CountOf(unit) : 0;

    private void OnButtonClicked(SelectionButton button)
    {
        if (PlacementCoordinator.InputLocked) return;
        if (!IsAvailableNow(button))
        {
            Feedback.Refuse(button.Item is UnitObject
                ? "Les troupes s'achètent en préparation et se posent pendant votre attaque."
                : "Les bâtiments se construisent pendant votre phase de construction.");
            return;
        }
        if (button.Item is UnitObject troop && TroopsLeft(troop) <= 0)
        {
            Feedback.Refuse("Vous n'avez plus de troupe de ce type (achetez-les pendant la préparation).");
            return;
        }

        bool alreadySelected = button.Item == (Component)PlacementCoordinator.SelectedBuilding
                               || button.Item == (Component)PlacementCoordinator.SelectedUnit;
        if (alreadySelected)
        {
            PlacementCoordinator.Clear();
            return;
        }

        if (button.Item is BuildingObject building)
        {
            if (placementSystem != null) placementSystem.SwitchBuilding(building);
            else PlacementCoordinator.SelectBuilding(building);
        }
        else if (button.Item is UnitObject unit)
        {
            if (unitPlacementSystem != null) unitPlacementSystem.SelectUnit(unit);
            else PlacementCoordinator.SelectUnit(unit);
        }
    }

    private void HandleHotkeys()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || PlacementCoordinator.InputLocked) return;
        for (int i = 0; i < buttons.Count && i < 9; i++)
        {
            if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame)
                OnButtonClicked(buttons[i]);
        }
    }

    private void RefreshSelection()
    {
        foreach (SelectionButton button in buttons)
        {
            bool selected = button.Item == (Component)PlacementCoordinator.SelectedBuilding
                            || button.Item == (Component)PlacementCoordinator.SelectedUnit;
            button.SetSelected(selected);
        }
    }

    private void RefreshMoney()
    {
        if (money == null) return;
        int gold = money.getBuildingMoney();
        int food = money.GetFood();
        bool attacking = gameRules != null && gameRules.getPhase() == GameRules.AttackPhase;
        goldLabel.text = "Argent  " + gold;
        foodLabel.text = attacking && army != null
            ? "Troupes  " + army.getNumberOfUnitsInInventory()
            : "Nourriture  " + food;

        foreach (SelectionButton button in buttons)
        {
            if (button.Item is UnitObject unit)
            {
                // Pendant l'attaque, la carte montre le nombre de troupes à placer au lieu du prix.
                int left = TroopsLeft(unit);
                button.SetPriceText(attacking ? "x" + left : unit.GetPrice().ToString());
                button.SetAffordable(IsAvailableNow(button) && left > 0);
            }
            else
                button.SetAffordable(IsAvailableNow(button) && gold >= button.Price);
        }
    }

    private void ShowInfo(SelectionButton button)
    {
        string title;
        string body;
        if (button.Item is BuildingObject building)
        {
            title = Display(building.GetName(), building.name);
            body = "<color=#FFD24D>" + building.CategoryLabel + "  •  " + building.GetPrice() + " argent</color>\n";
            body += Describe(building.GetDescription()) + building.GetStatsDescription();
        }
        else
        {
            UnitObject unit = (UnitObject)button.Item;
            title = Display(unit.GetName(), unit.name);
            body = "<color=#8CE659>Unité  •  " + unit.GetPrice() + " nourriture</color>\n";
            body += Describe(unit.GetDescription()) + unit.GetStatsDescription();
        }

        infoTitle.text = title;
        infoBody.text = body;
        infoPanel.gameObject.SetActive(true);

        // Panneau centré au-dessus de la carte survolée, sans sortir de l'écran.
        RectTransform root = (RectTransform)transform;
        RectTransform card = (RectTransform)button.transform;
        Vector3 cardCenter = root.InverseTransformPoint(card.TransformPoint(card.rect.center));
        float x = cardCenter.x - root.rect.xMin;
        float halfWidth = infoPanel.sizeDelta.x / 2f;
        x = Mathf.Clamp(x, halfWidth + 8f, root.rect.width - halfWidth - 8f);
        infoPanel.anchoredPosition = new Vector2(x, 34f);
    }

    private void HideInfo()
    {
        if (infoPanel != null) infoPanel.gameObject.SetActive(false);
    }

    private static string Describe(string description)
    {
        return string.IsNullOrWhiteSpace(description) ? "\n" : "<i>" + description + "</i>\n\n";
    }

    private static string Display(string value, string fallback)
    {
        string text = string.IsNullOrWhiteSpace(value) ? fallback.Replace(" Variant", string.Empty) : value;
        return text.Length > 0 ? char.ToUpper(text[0]) + text.Substring(1) : text;
    }

    /// <summary>Sprite défini dans le prefab, sinon celui de son premier SpriteRenderer.</summary>
    private static Sprite Icon(Sprite configured, Component prefab)
    {
        if (configured != null) return configured;
        foreach (SpriteRenderer spriteRenderer in prefab.GetComponentsInChildren<SpriteRenderer>(true))
            if (spriteRenderer.sprite != null) return spriteRenderer.sprite;
        return null;
    }
}
