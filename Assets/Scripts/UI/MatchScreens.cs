using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Écrans de la partie 1v1, construits en code et posés par-dessus tout le reste :
/// - menu principal (<see cref="MainMenuScreen"/> : logo, combat, règles, quitter, sur un combat animé) ;
/// - écran de transition entre deux joueurs (<see cref="HandoverScreen"/>) : il cache le jeu jusqu'à ce que
///   le joueur suivant confirme, et rappelle le résultat de la manche qui vient de se terminer ;
/// - pause (Échap) : reprendre, règles, abandonner, revenir au menu (avec confirmation) ;
/// - fin de partie (<see cref="GameOverScreen"/>) : vainqueur ou abandon, résumé illustré des manches,
///   rejouer ou revenir au menu.
/// Doit être le dernier enfant du Canvas pour couvrir la barre de sélection et le bandeau.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class MatchScreens : MonoBehaviour
{
    [SerializeField] private MatchController match;
    [Tooltip("Logo du menu principal (sans logo, le nom du jeu est écrit).")]
    [SerializeField] private Sprite logo;

    [Header("Apparence")]
    [SerializeField] private Color screenColor = new Color(0.08f, 0.09f, 0.12f, 1f);
    [SerializeField] private Color overlayColor = new Color(0f, 0f, 0f, 0.7f);

    private static readonly Color ResumeFill = new Color32(58, 128, 56, 255);

    private PlacementSystem placementSystem;

    private GameObject menuScreen;
    private GameObject rulesScreen;
    private GameObject handoverScreen;
    private GameObject pauseScreen;
    private GameObject confirmScreen;
    private GameObject gameOverScreen;

    private HandoverScreen handover;
    private TextMeshProUGUI confirmText;
    private GameOverScreen gameOver;
    private TextMeshProUGUI pauseBody;
    private System.Action confirmAction;
    private MenuBattle menuBattle;

    private void Start()
    {
        if (match == null) match = FindAnyObjectByType<MatchController>();
        placementSystem = FindAnyObjectByType<PlacementSystem>();
        menuBattle = FindAnyObjectByType<MenuBattle>();
        Build();
        if (match != null) match.StateChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (match != null) match.StateChanged -= Refresh;
    }

    // ------------------------------------------------------------------
    // Construction
    // ------------------------------------------------------------------

    private void Build()
    {
        foreach (Transform child in transform) Destroy(child.gameObject);
        RectTransform root = (RectTransform)transform;
        UIFactory.Stretch(root);
        transform.SetAsLastSibling();

        // Menu principal : fond transparent (il bloque les clics) pour laisser voir le combat animé.
        UnityEngine.UI.Image menu = UIFactory.CreateImage("Main Menu", transform,
            menuBattle != null ? Color.clear : screenColor);
        UIFactory.Stretch(menu.rectTransform);
        menuScreen = menu.gameObject;
        menuScreen.AddComponent<MainMenuScreen>().Build(logo,
            () => { if (match != null) match.StartMatch(); },
            () => ShowRules(true),
            () => { if (match != null) match.QuitGame(); });

        // Règles (par-dessus le menu ou la pause)
        UnityEngine.UI.Image rules = UIFactory.CreateImage("Rules", transform, new Color(0.03f, 0.04f, 0.06f, 0.86f));
        UIFactory.Stretch(rules.rectTransform);
        rulesScreen = rules.gameObject;
        RulesView.Build(rules.transform, menuBattle, () => ShowRules(false));

        // Transition entre deux joueurs : fond opaque pour cacher le jeu.
        UnityEngine.UI.Image transition = PixelUI.CreateBackdrop("Handover", transform);
        handoverScreen = transition.gameObject;
        handover = handoverScreen.AddComponent<HandoverScreen>();

        // Pause
        RectTransform pause = CreateScreen("Pause", overlayColor, out pauseScreen, 560f, 545f);
        AddTitle(pause, PixelUI.PauseIcon, "PAUSE");
        pauseBody = AddText(pause, "", 22f, PixelUI.Muted, 36f);
        AddButton(pause, "REPRENDRE", ResumeFill, PixelUI.GoldBorder, PixelUI.ArrowIcon,
            () => { if (match != null) match.SetPaused(false); });
        AddButton(pause, "RÈGLES", PixelUI.SlateFill, PixelUI.WoodBorder, PixelUI.BookIcon, () => ShowRules(true));
        AddButton(pause, "ABANDONNER", PixelUI.DangerFill, PixelUI.WoodBorder, PixelUI.FlameIcon, () =>
            AskConfirmation("Abandonner ? Votre adversaire remportera la partie.", () => { if (match != null) match.Forfeit(); }));
        AddButton(pause, "MENU PRINCIPAL", PixelUI.SlateFill, PixelUI.WoodBorder, PixelUI.HouseIcon, () =>
            AskConfirmation("Revenir au menu ? La partie en cours sera perdue.", () => { if (match != null) match.ReturnToMenu(); }));

        // Fin de partie
        UnityEngine.UI.Image end = PixelUI.CreateBackdrop("Game Over", transform);
        gameOverScreen = end.gameObject;
        gameOver = gameOverScreen.AddComponent<GameOverScreen>();

        // Confirmation (au-dessus de tout)
        RectTransform confirm = CreateScreen("Confirm", overlayColor, out confirmScreen, 620f, 330f);
        AddTitle(confirm, null, "CONFIRMER");
        confirmText = AddText(confirm, "", 24f, PixelUI.Parchment, -1f);
        RectTransform choices = PixelLayout.Row(confirm, 20f);
        choices.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 70f;
        AddChoice(choices, "OUI", PixelUI.DangerFill, () =>
        {
            confirmScreen.SetActive(false);
            System.Action action = confirmAction;
            confirmAction = null;
            action?.Invoke();
        });
        AddChoice(choices, "NON", PixelUI.SlateFill, () => confirmScreen.SetActive(false));

        rulesScreen.transform.SetAsLastSibling();
        confirmScreen.transform.SetAsLastSibling();
        rulesScreen.SetActive(false);
        confirmScreen.SetActive(false);
    }

    /// <summary>
    /// Écran plein écran (voile qui bloque les clics) avec un panneau encadré centré de taille fixe
    /// (le Canvas s'adapte à la taille de la fenêtre).
    /// </summary>
    private RectTransform CreateScreen(string name, Color background, out GameObject screen, float width, float height)
    {
        UnityEngine.UI.Image backgroundImage = UIFactory.CreateImage(name, transform, background);
        UIFactory.Stretch(backgroundImage.rectTransform);
        screen = backgroundImage.gameObject;

        UnityEngine.UI.Image panel = PixelUI.CreateFrame("Panel", backgroundImage.transform, PixelUI.PanelFill, PixelUI.GoldBorder);
        RectTransform rect = panel.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = Vector2.zero;

        UnityEngine.UI.VerticalLayoutGroup column = panel.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        column.padding = new RectOffset(48, 48, 36, 40);
        column.spacing = 14f;
        column.childAlignment = TextAnchor.UpperCenter;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        return rect;
    }

    /// <summary>Titre doré du panneau, avec une icône facultative de chaque côté.</summary>
    private static void AddTitle(RectTransform parent, string[] icon, string text)
    {
        RectTransform row = PixelLayout.Row(parent, 18f);
        row.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 60f;
        if (icon != null) PixelLayout.Icon(row, icon, PixelUI.Gold, 36f);
        TextMeshProUGUI title = PixelUI.CreateTitle("Title", row, text, 44f, PixelUI.Gold);
        UIFactory.SetSize(title, title.preferredWidth + 8f, 56f);
        if (icon != null) PixelLayout.Icon(row, icon, PixelUI.Gold, 36f);
    }

    /// <summary>Texte du panneau ; une hauteur négative le laisse occuper la place restante.</summary>
    private static TextMeshProUGUI AddText(RectTransform parent, string text, float size, Color color, float height,
        TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        TextMeshProUGUI label = UIFactory.CreateText("Text", parent, text, size, color, alignment);
        label.textWrappingMode = TextWrappingModes.Normal;
        label.overflowMode = TextOverflowModes.Overflow;
        UnityEngine.UI.LayoutElement layout = label.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
        if (height >= 0f)
        {
            layout.minHeight = height;
            layout.preferredHeight = height;
        }
        else
        {
            layout.minHeight = 40f;
            layout.flexibleHeight = 1f;
        }
        return label;
    }

    private static void AddButton(RectTransform parent, string text, Color fill, Color border, string[] icon,
        UnityEngine.Events.UnityAction onClick)
    {
        PixelUI.CreateButton(parent, text, fill, border, icon, 70f, 30f, onClick);
    }

    /// <summary>Bouton d'un choix Oui / Non, côte à côte.</summary>
    private static void AddChoice(RectTransform row, string text, Color fill, UnityEngine.Events.UnityAction onClick)
    {
        UnityEngine.UI.Button button = PixelUI.CreateButton(row, text, fill, PixelUI.WoodBorder, null, 66f, 30f, onClick);
        UIFactory.SetSize(button, 220f, 66f);
    }

    // ------------------------------------------------------------------
    // Affichage
    // ------------------------------------------------------------------

    private void ShowRules(bool visible) => rulesScreen.SetActive(visible);

    private void AskConfirmation(string question, System.Action action)
    {
        confirmText.text = question;
        confirmAction = action;
        confirmScreen.SetActive(true);
    }

    private void Refresh()
    {
        if (menuScreen == null) return;
        MatchController.State state = match != null ? match.CurrentState : MatchController.State.Playing;
        bool paused = match != null && match.IsPaused;

        menuScreen.SetActive(state == MatchController.State.Menu);
        ShowGameInterface(state != MatchController.State.Menu);
        handoverScreen.SetActive(state == MatchController.State.Handover);
        gameOverScreen.SetActive(state == MatchController.State.GameOver);
        pauseScreen.SetActive(paused);
        if (!paused && state != MatchController.State.Menu) rulesScreen.SetActive(false);
        if (!paused) confirmScreen.SetActive(false);

        if (state == MatchController.State.Handover && !paused)
            handover.Show(match, menuBattle, () => match.ConfirmHandover());
        if (state == MatchController.State.GameOver)
            gameOver.Show(match, () => match.Rematch(), () => match.ReturnToMenu());
        if (paused) pauseBody.text = "Joueur actif : " + PhaseHud.PlayerName(match.Rules.ActivePlayer);
    }

    /// <summary>
    /// Cache le bandeau, la barre de sélection, etc. sur le menu : son fond laisse voir ce qui est derrière.
    /// Les objets restent actifs, seuls leur affichage et leurs clics sont coupés.
    /// </summary>
    private void ShowGameInterface(bool visible)
    {
        foreach (Transform sibling in transform.parent)
        {
            if (sibling == transform) continue;
            CanvasGroup group = sibling.GetComponent<CanvasGroup>();
            if (group == null) group = sibling.gameObject.AddComponent<CanvasGroup>();
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }
    }

    // ------------------------------------------------------------------
    // Clavier
    // ------------------------------------------------------------------

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || match == null) return;

        if (keyboard.escapeKey.wasPressedThisFrame) HandleEscape();

        bool confirmKey = keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
                          || keyboard.spaceKey.wasPressedThisFrame;
        if (confirmKey && match.CurrentState == MatchController.State.Handover && !match.IsPaused && !confirmScreen.activeSelf)
            match.ConfirmHandover();
    }

    /// <summary>Échap : ferme la fenêtre ouverte, annule la sélection, sinon met en pause / reprend.</summary>
    private void HandleEscape()
    {
        if (confirmScreen.activeSelf) { confirmScreen.SetActive(false); return; }
        if (rulesScreen.activeSelf) { ShowRules(false); return; }
        if (match.IsPaused) { match.SetPaused(false); return; }
        if (match.CurrentState != MatchController.State.Playing) return;
        if (placementSystem != null && placementSystem.CancelCurrentAction()) return;
        match.SetPaused(true);
    }
}
