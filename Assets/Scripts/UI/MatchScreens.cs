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
    [SerializeField] private Color panelColor = new Color(0.13f, 0.15f, 0.2f, 1f);
    [SerializeField] private Color buttonColor = new Color(0.27f, 0.31f, 0.42f, 1f);
    [SerializeField] private Color mainButtonColor = new Color(0.25f, 0.6f, 0.3f, 1f);
    [SerializeField] private Color dangerButtonColor = new Color(0.65f, 0.2f, 0.2f, 1f);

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
        UnityEngine.UI.Image transition = UIFactory.CreateImage("Handover", transform, PixelUI.Night);
        UIFactory.Stretch(transition.rectTransform);
        handoverScreen = transition.gameObject;
        handover = handoverScreen.AddComponent<HandoverScreen>();

        // Pause
        RectTransform pause = CreateScreen("Pause", overlayColor, out pauseScreen, 0.32f, 0.2f);
        AddText(pause, "<b>Pause</b>", 44f, Color.white, 70f);
        pauseBody = AddText(pause, "", 20f, new Color(1f, 1f, 1f, 0.75f), 60f);
        AddButton(pause, "Reprendre", mainButtonColor, () => { if (match != null) match.SetPaused(false); });
        AddButton(pause, "Règles du jeu", buttonColor, () => ShowRules(true));
        AddButton(pause, "Abandonner la partie", dangerButtonColor, () =>
            AskConfirmation("Abandonner ? Votre adversaire remportera la partie.", () => { if (match != null) match.Forfeit(); }));
        AddButton(pause, "Menu principal", buttonColor, () =>
            AskConfirmation("Revenir au menu ? La partie en cours sera perdue.", () => { if (match != null) match.ReturnToMenu(); }));

        // Fin de partie
        UnityEngine.UI.Image end = UIFactory.CreateImage("Game Over", transform, PixelUI.Night);
        UIFactory.Stretch(end.rectTransform);
        gameOverScreen = end.gameObject;
        gameOver = gameOverScreen.AddComponent<GameOverScreen>();

        // Confirmation (au-dessus de tout)
        RectTransform confirm = CreateScreen("Confirm", overlayColor, out confirmScreen, 0.32f, 0.3f);
        confirmText = AddText(confirm, "", 26f, Color.white, -1f);
        AddButton(confirm, "Oui", dangerButtonColor, () =>
        {
            confirmScreen.SetActive(false);
            System.Action action = confirmAction;
            confirmAction = null;
            action?.Invoke();
        });
        AddButton(confirm, "Non", buttonColor, () => confirmScreen.SetActive(false));

        rulesScreen.transform.SetAsLastSibling();
        confirmScreen.transform.SetAsLastSibling();
        rulesScreen.SetActive(false);
        confirmScreen.SetActive(false);
    }

    /// <summary>
    /// Écran plein écran (fond qui bloque les clics) avec un panneau centré dont les marges
    /// sont des fractions de l'écran : il s'adapte à toutes les tailles de fenêtre.
    /// </summary>
    private RectTransform CreateScreen(string name, Color background, out GameObject screen, float marginX, float marginY)
    {
        UnityEngine.UI.Image backgroundImage = UIFactory.CreateImage(name, transform, background);
        UIFactory.Stretch(backgroundImage.rectTransform);
        screen = backgroundImage.gameObject;

        UnityEngine.UI.Image panel = UIFactory.CreateImage("Panel", backgroundImage.transform, panelColor);
        RectTransform rect = panel.rectTransform;
        rect.anchorMin = new Vector2(marginX, marginY);
        rect.anchorMax = new Vector2(1f - marginX, 1f - marginY);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        panel.gameObject.AddComponent<UnityEngine.UI.Outline>().effectColor = new Color(1f, 1f, 1f, 0.15f);

        UnityEngine.UI.VerticalLayoutGroup column = panel.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
        column.padding = new RectOffset(36, 36, 28, 28);
        column.spacing = 14f;
        column.childAlignment = TextAnchor.UpperCenter;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        return rect;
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

    private UnityEngine.UI.Button AddButton(RectTransform parent, string text, Color color, UnityEngine.Events.UnityAction onClick)
    {
        UnityEngine.UI.Image background = UIFactory.CreateImage(text + " Button", parent, color);
        UIFactory.SetSize(background, -1f, 58f);
        background.gameObject.AddComponent<UnityEngine.UI.Outline>().effectColor = new Color(0f, 0f, 0f, 0.5f);
        UnityEngine.UI.Button button = background.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(onClick);

        TextMeshProUGUI label = UIFactory.CreateText("Label", background.transform, text, 24f, Color.white,
            TextAlignmentOptions.Center, FontStyles.Bold);
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = 24f;
        UIFactory.Stretch(label.rectTransform, 10f, 10f, 0f, 0f);
        return button;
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
