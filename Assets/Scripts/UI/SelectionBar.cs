using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Barre de sélection en bas de l'écran, construite automatiquement à partir des listes de prefabs :
/// des onglets en haut à gauche (Défenses, Pièges, Utilitaires, Unités) et les cartes de l'onglet choisi.
/// Pendant l'attaque, seul l'onglet Unités est proposé.
/// Survoler une carte affiche ses caractéristiques, cliquer la sélectionne (re-cliquer désélectionne),
/// les touches 1 à 9 servent de raccourcis pour les cartes de l'onglet affiché.
/// Pour ajouter un bâtiment ou une unité : glisser son prefab dans la liste correspondante
/// (l'onglet est déduit de son type, voir <see cref="SelectionCategories"/>).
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
    private const float TabWidth = 150f;
    private const float TabHeight = 34f;

    private static readonly Color TabColor = new Color(0.18f, 0.2f, 0.26f, 1f);
    private static readonly Color TabTextColor = new Color(0.1f, 0.1f, 0.12f, 1f);

    /// <summary>Onglet et ses cartes.</summary>
    private class Tab
    {
        public Image Background;
        public TextMeshProUGUI Label;
        public RectTransform Cards;
        public Color Accent;
        public readonly List<SelectionButton> Buttons = new List<SelectionButton>();
    }

    private readonly Dictionary<SelectionCategory, Tab> tabs = new Dictionary<SelectionCategory, Tab>();
    private readonly List<SelectionButton> buttons = new List<SelectionButton>();
    private TextMeshProUGUI hintLabel;
    private (bool playing, int phase, int player, int round) shownTurn;

    /// <summary>Onglet affiché.</summary>
    public SelectionCategory ActiveCategory { get; private set; }

    /// <summary>Vrai si l'onglet existe et est proposé dans la phase en cours.</summary>
    public bool IsTabVisible(SelectionCategory category) =>
        tabs.TryGetValue(category, out Tab tab) && tab.Background.gameObject.activeSelf;

    private RectTransform infoPanel;
    private TextMeshProUGUI infoTitle;
    private TextMeshProUGUI infoBody;
    private TextMeshProUGUI goldLabel;
    private TextMeshProUGUI foodLabel;
    private UnitPreviewStrip infoPreview;

    private const float InfoWidth = 320f;
    private const float InfoHeight = 260f;

    /// <summary>Arènes du joueur actif.</summary>
    public int OwnedArenas => army != null && army.TryGetComponent(out PlayerEconomy economy) ? economy.ArenaCount : 0;

    /// <summary>Unités dont le nombre d'arènes requis est entre <paramref name="from"/> et <paramref name="to"/> compris.</summary>
    public List<UnitObject> UnitsUnlockedByArenas(int from, int to)
    {
        List<UnitObject> units = new List<UnitObject>();
        foreach (UnitObject unit in unitPrefabs)
            if (unit != null && unit.RequiredArenas >= from && unit.RequiredArenas <= to) units.Add(unit);
        return units;
    }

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
        ArenaHoverPreview.Create(this, placementSystem);
        shownTurn = CurrentTurn();
        RefreshTabs();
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
        FollowTurn();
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
        tabs.Clear();

        RectTransform root = (RectTransform)transform;
        root.anchorMin = new Vector2(0f, 0f);
        root.anchorMax = new Vector2(1f, 0f);
        root.pivot = new Vector2(0.5f, 0f);
        root.sizeDelta = new Vector2(0f, barHeight);
        root.anchoredPosition = Vector2.zero;

        Image panel = UIFactory.CreateImage("Panel", root, panelColor);
        UIFactory.Stretch(panel.rectTransform);

        RectTransform content = UIFactory.CreateRect("Content", root);
        UIFactory.Stretch(content, 20f, 20f, 8f, 8f);
        VerticalLayoutGroup column = content.gameObject.AddComponent<VerticalLayoutGroup>();
        column.spacing = 6f;
        column.childAlignment = TextAnchor.UpperLeft;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;

        Transform header = CreateRow("Tabs", content, 6f, TabHeight);
        Transform body = CreateRow("Body", content, 10f, cardSize.y);

        foreach (SelectionCategory category in System.Enum.GetValues(typeof(SelectionCategory)))
            CreateTab(category, header, body);

        hintLabel = UIFactory.CreateText("Hint", header, "", 15f, new Color(1f, 1f, 1f, 0.6f), TextAlignmentOptions.Left);
        UIFactory.SetSize(hintLabel, 260f, TabHeight);
        hintLabel.margin = new Vector4(10f, 0f, 0f, 0f);

        RectTransform spacer = UIFactory.CreateRect("Spacer", body);
        spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

        CreateResources(body);
        CreateHelp(root);
        CreateInfoPanel(root);
    }

    private static Transform CreateRow(string name, Transform parent, float spacing, float height)
    {
        RectTransform rect = UIFactory.CreateRect(name, parent);
        HorizontalLayoutGroup row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = spacing;
        row.childAlignment = TextAnchor.MiddleLeft;
        row.childControlWidth = true;
        row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = false;
        UIFactory.SetSize(rect, -1f, height);
        return rect;
    }

    /// <summary>Crée l'onglet et ses cartes ; rien si aucun prefab n'appartient à cette catégorie.</summary>
    private void CreateTab(SelectionCategory category, Transform header, Transform body)
    {
        bool units = category == SelectionCategory.Unit;
        List<Component> items = new List<Component>();
        foreach (Component item in units ? (Component[])unitPrefabs : buildingPrefabs)
            if (item != null && SelectionCategories.Of(item) == category) items.Add(item);
        if (items.Count == 0) return;

        Tab tab = new Tab { Accent = units ? foodColor : goldColor };
        tab.Background = UIFactory.CreateImage(category + " Tab", header, TabColor);
        UIFactory.SetSize(tab.Background, TabWidth, TabHeight);
        Button tabButton = tab.Background.gameObject.AddComponent<Button>();
        tabButton.transition = Selectable.Transition.None;
        tabButton.onClick.AddListener(() =>
        {
            if (!PlacementCoordinator.InputLocked) ShowCategory(category);
        });
        tab.Label = UIFactory.CreateText("Label", tab.Background.transform, SelectionCategories.Label(category),
            19f, tab.Accent, TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.Stretch(tab.Label.rectTransform);

        tab.Cards = (RectTransform)CreateRow(category + " Cards", body, 10f, cardSize.y);
        int hotkey = 1;
        foreach (Component item in items)
        {
            if (item is UnitObject unit)
                AddButton(tab, unit, Display(unit.GetName(), unit.name), Icon(unit.GetSprite(), unit), unit.GetPrice(), ref hotkey);
            else if (item is BuildingObject building)
                AddButton(tab, building, Display(building.GetName(), building.name), Icon(building.GetSprite(), building), building.GetPrice(), ref hotkey);
        }
        tabs.Add(category, tab);
    }

    private void AddButton(Tab tab, Component item, string displayName, Sprite icon, int price, ref int hotkey)
    {
        string hotkeyText = hotkey <= 9 ? hotkey.ToString() : string.Empty;
        SelectionButton button = SelectionButton.Create(tab.Cards, item, displayName, icon, price, tab.Accent, hotkeyText, cardSize.x, cardSize.y);
        button.Clicked += OnButtonClicked;
        button.HoverStarted += ShowInfo;
        button.HoverEnded += _ => HideInfo();
        tab.Buttons.Add(button);
        buttons.Add(button);
        hotkey++;
    }

    // ------------------------------------------------------------------
    // Onglets
    // ------------------------------------------------------------------

    /// <summary>Affiche les cartes d'un onglet proposé dans la phase en cours.</summary>
    public void ShowCategory(SelectionCategory category)
    {
        if (!IsTabVisible(category)) return;
        ActiveCategory = category;
        foreach (KeyValuePair<SelectionCategory, Tab> pair in tabs)
        {
            bool active = pair.Key == category;
            pair.Value.Cards.gameObject.SetActive(active);
            pair.Value.Background.color = active ? pair.Value.Accent : TabColor;
            pair.Value.Label.color = active ? TabTextColor : pair.Value.Accent;
        }
        hintLabel.text = category == SelectionCategory.Unit ? "à placer pendant l'attaque" : "payés en argent";
        HideInfo();

        // Pas de sélection cachée dans un autre onglet.
        Component selected = PlacementCoordinator.SelectedBuilding != null
            ? (Component)PlacementCoordinator.SelectedBuilding
            : PlacementCoordinator.SelectedUnit;
        if (selected != null && SelectionCategories.Of(selected) != category) PlacementCoordinator.Clear();
    }

    private (bool, int, int, int) CurrentTurn()
    {
        if (gameRules == null || !gameRules.isPlaying()) return (false, 0, 0, 0);
        return (true, gameRules.getPhase(), gameRules.ActivePlayer, gameRules.getRound());
    }

    /// <summary>À chaque nouveau tour ou nouvelle phase, met à jour les onglets proposés.</summary>
    private void FollowTurn()
    {
        (bool, int, int, int) turn = CurrentTurn();
        if (turn == shownTurn) return;
        shownTurn = turn;
        RefreshTabs();
    }

    /// <summary>Montre les onglets de la phase et revient au premier (Défenses, ou Unités pendant l'attaque).</summary>
    private void RefreshTabs()
    {
        SelectionCategory? first = null;
        foreach (SelectionCategory category in System.Enum.GetValues(typeof(SelectionCategory)))
        {
            if (!tabs.TryGetValue(category, out Tab tab)) continue;
            bool shown = !shownTurn.playing || SelectionCategories.IsShownInPhase(category, shownTurn.phase);
            tab.Background.gameObject.SetActive(shown);
            tab.Cards.gameObject.SetActive(false);
            if (shown && first == null) first = category;
        }

        if (first != null) ShowCategory(first.Value);
        else if (hintLabel != null) hintLabel.text = string.Empty;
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
        infoPanel.sizeDelta = new Vector2(InfoWidth, InfoHeight);
        background.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.15f);

        infoTitle = UIFactory.CreateText("Title", infoPanel, "", 22f, Color.white, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        UIFactory.Stretch(infoTitle.rectTransform, 14f, 14f, 10f, 0f);

        infoBody = UIFactory.CreateText("Body", infoPanel, "", 16f, new Color(0.88f, 0.9f, 0.95f), TextAlignmentOptions.TopLeft);
        infoBody.textWrappingMode = TextWrappingModes.Normal;
        infoBody.overflowMode = TextOverflowModes.Overflow;
        UIFactory.Stretch(infoBody.rectTransform, 14f, 14f, 42f, 10f);

        infoPreview = UnitPreviewStrip.Create(infoPanel);
        RectTransform previewRect = (RectTransform)infoPreview.transform;
        previewRect.anchorMin = new Vector2(0f, 0f);
        previewRect.anchorMax = new Vector2(1f, 0f);
        previewRect.pivot = new Vector2(0.5f, 0f);
        previewRect.sizeDelta = new Vector2(-28f, UnitPreviewStrip.Height);
        previewRect.anchoredPosition = new Vector2(0f, 8f);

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

    private bool IsUnlocked(UnitObject unit) => army == null || army.IsUnlocked(unit);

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
        if (button.Item is UnitObject locked && !IsUnlocked(locked))
        {
            Feedback.Refuse("Troupe verrouillée : il vous faut " + locked.ArenaRequirement + ".");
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
        if (!IsTabVisible(ActiveCategory)) return;
        List<SelectionButton> shown = tabs[ActiveCategory].Buttons;
        for (int i = 0; i < shown.Count && i < 9; i++)
        {
            if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame)
                OnButtonClicked(shown[i]);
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
                // Une troupe verrouillée montre le nombre d'arènes nécessaires.
                int left = TroopsLeft(unit);
                bool unlocked = IsUnlocked(unit);
                button.SetPriceText(!unlocked ? unit.ArenaRequirement : attacking ? "x" + left : unit.GetPrice().ToString());
                button.SetAffordable(unlocked && IsAvailableNow(button) && left > 0);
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
            if (unit.RequiredArenas > 0) body += "Nécessite " + unit.ArenaRequirement + "\n";
            body += Describe(unit.GetDescription()) + unit.GetStatsDescription();
        }

        infoTitle.text = title;
        infoBody.text = body;
        ShowArenaPreview(button.Item as ArenaBuilding);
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

    /// <summary>Sous les caractéristiques de l'arène : les troupes que la prochaine arène débloquera.</summary>
    private void ShowArenaPreview(ArenaBuilding arena)
    {
        bool visible = arena != null;
        infoPreview.gameObject.SetActive(visible);
        infoPanel.sizeDelta = new Vector2(InfoWidth, visible ? InfoHeight + UnitPreviewStrip.Height : InfoHeight);
        UIFactory.Stretch(infoBody.rectTransform, 14f, 14f, 42f, visible ? UnitPreviewStrip.Height + 12f : 10f);
        if (!visible) return;

        int next = OwnedArenas + 1;
        List<UnitObject> units = UnitsUnlockedByArenas(next, next);
        infoPreview.Show(units.Count > 0 ? "NOUVEAU :" : "Toutes les troupes sont débloquées.", units);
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
