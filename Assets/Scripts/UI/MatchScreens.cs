using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Écrans de la partie 1v1, construits en code et posés par-dessus tout le reste :
/// - menu principal (nouvelle partie, règles, quitter) ;
/// - écran de transition entre deux joueurs : il cache le jeu jusqu'à ce que le joueur suivant confirme,
///   et rappelle le résultat de la manche qui vient de se terminer ;
/// - pause (Échap) : reprendre, règles, abandonner, revenir au menu (avec confirmation) ;
/// - fin de partie : vainqueur, résumé des manches, rejouer ou revenir au menu.
/// Doit être le dernier enfant du Canvas pour couvrir la barre de sélection et le bandeau.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class MatchScreens : MonoBehaviour
{
    [SerializeField] private MatchController match;
    [SerializeField] private string gameTitle = "Bataille de villages";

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

    private TextMeshProUGUI handoverTitle;
    private TextMeshProUGUI handoverBody;
    private TextMeshProUGUI handoverButtonLabel;
    private TextMeshProUGUI confirmText;
    private TextMeshProUGUI gameOverTitle;
    private TextMeshProUGUI gameOverBody;
    private TextMeshProUGUI pauseBody;
    private System.Action confirmAction;

    public const string RulesText =
        "<b>But</b> : remporter 3 manches (BO5). Deux joueurs, une seule machine, chacun son tour.\n\n" +
        "<b>Une manche</b>\n" +
        "1. Construction (60 s) : chaque joueur bâtit son village avec son argent (gardé d'une manche à l'autre). " +
        "La Maison est posée d'office et ne se revend pas.\n" +
        "2. Préparation (45 s) : il achète ses troupes avec sa ration de nourriture (perdue si elle n'est pas dépensée).\n" +
        "3. Attaques (90 s chacune, l'une après l'autre) : chaque joueur pose ses troupes sur le village adverse, " +
        "à plus de 3 cases des bâtiments (zones claires interdites). Les troupes attaquent seules. " +
        "Le joueur qui attaque en premier change à chaque manche.\n\n" +
        "<b>Badges</b> (0 à 3 par attaque) : 1 pour au moins 50 % des bâtiments détruits, 1 pour la Maison, " +
        "1 pour tout détruire. Remparts et bombes ne comptent pas.\n" +
        "<b>Gagner la manche</b> : le plus de badges ; à égalité, le meilleur pourcentage détruit ; " +
        "puis le plus rapide à atteindre ce pourcentage. " +
        "Égalité parfaite : la manche est rejouée (villages restaurés, argent gardé, même ration, ni dotation ni bonus).\n\n" +
        "<b>Secret</b> : un écran de transition cache le jeu entre les joueurs ; les bombes adverses restent invisibles " +
        "jusqu'à ce qu'une troupe les déclenche. Les remparts ne bloquent pas les troupes.\n\n" +
        "<b>Arènes</b> (300, 2 maximum) : seuls l'Archer et le Paladin sont disponibles d'office. " +
        "La 1re arène débloque le Clown et le Médecin de peste, la 2e le Ninja et le Prêtre.\n\n" +
        "<b>Économie</b> : +400 d'argent par manche, +120 par Banque ; ration de 400 à 550 de nourriture, +70 par Ferme ; " +
        "le perdant de la manche précédente reçoit +150 d'argent et +50 de nourriture. " +
        "Un producteur détruit ne verse que la moitié la fois suivante.";

    private void Start()
    {
        if (match == null) match = FindAnyObjectByType<MatchController>();
        placementSystem = FindAnyObjectByType<PlacementSystem>();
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

        // Menu principal
        RectTransform menu = CreateScreen("Main Menu", screenColor, out menuScreen, 0.3f, 0.15f);
        AddText(menu, "<b>" + gameTitle + "</b>", 56f, Color.white, 90f);
        AddText(menu, "Duel 1 contre 1 au tour par tour sur la même machine", 22f, new Color(1f, 1f, 1f, 0.7f), 40f);
        AddSpacer(menu, 30f);
        AddButton(menu, "Nouvelle partie", mainButtonColor, () => { if (match != null) match.StartMatch(); });
        AddButton(menu, "Règles du jeu", buttonColor, () => ShowRules(true));
        AddButton(menu, "Quitter", buttonColor, () => { if (match != null) match.QuitGame(); });

        // Règles (par-dessus le menu ou la pause)
        RectTransform rules = CreateScreen("Rules", overlayColor, out rulesScreen, 0.15f, 0.08f);
        AddText(rules, "<b>Règles du jeu</b>", 36f, Color.white, 54f);
        TextMeshProUGUI rulesBody = AddText(rules, RulesText, 20f, new Color(0.9f, 0.92f, 0.96f), -1f, TextAlignmentOptions.TopLeft);
        rulesBody.enableAutoSizing = true;
        rulesBody.fontSizeMin = 12f;
        rulesBody.fontSizeMax = 22f;
        AddButton(rules, "Fermer", buttonColor, () => ShowRules(false));

        // Transition entre deux joueurs
        RectTransform handover = CreateScreen("Handover", screenColor, out handoverScreen, 0.22f, 0.15f);
        handoverTitle = AddText(handover, "", 44f, Color.white, 70f);
        handoverBody = AddText(handover, "", 22f, new Color(0.9f, 0.92f, 0.96f), -1f);
        handoverBody.enableAutoSizing = true;
        handoverBody.fontSizeMin = 14f;
        handoverBody.fontSizeMax = 24f;
        handoverButtonLabel = AddButton(handover, "", mainButtonColor, () => { if (match != null) match.ConfirmHandover(); })
            .GetComponentInChildren<TextMeshProUGUI>();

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
        RectTransform gameOver = CreateScreen("Game Over", screenColor, out gameOverScreen, 0.22f, 0.1f);
        gameOverTitle = AddText(gameOver, "", 50f, Color.white, 80f);
        gameOverBody = AddText(gameOver, "", 20f, new Color(0.9f, 0.92f, 0.96f), -1f);
        gameOverBody.enableAutoSizing = true;
        gameOverBody.fontSizeMin = 12f;
        gameOverBody.fontSizeMax = 22f;
        AddButton(gameOver, "Rejouer", mainButtonColor, () => { if (match != null) match.Rematch(); });
        AddButton(gameOver, "Menu principal", buttonColor, () => { if (match != null) match.ReturnToMenu(); });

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

    private static void AddSpacer(RectTransform parent, float height)
    {
        RectTransform spacer = UIFactory.CreateRect("Spacer", parent);
        UIFactory.SetSize(spacer, -1f, height);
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
        handoverScreen.SetActive(state == MatchController.State.Handover);
        gameOverScreen.SetActive(state == MatchController.State.GameOver);
        pauseScreen.SetActive(paused);
        if (!paused && state != MatchController.State.Menu) rulesScreen.SetActive(false);
        if (!paused) confirmScreen.SetActive(false);

        if (state == MatchController.State.Handover) FillHandover();
        if (state == MatchController.State.GameOver) FillGameOver();
        if (paused) pauseBody.text = "Joueur actif : " + PhaseHud.PlayerName(match.Rules.ActivePlayer);
    }

    private void FillHandover()
    {
        GameRules rules = match.Rules;
        int player = rules.ActivePlayer;
        int other = GameRules.Opponent(player);

        handoverTitle.text = "Au tour du " + PhaseHud.PlayerName(player);

        StringBuilder body = new StringBuilder();
        if (rules.TurnIndex == 0 && match.RoundHistory.Count > 0)
            body.Append("<b>Résultat</b> — ").Append(match.RoundHistory[match.RoundHistory.Count - 1]).Append("\n\n");

        body.Append("Manche ").Append(rules.getRound()).Append(rules.IsReplay ? " (rejouée)" : "")
            .Append("   •   Score ").Append(PhaseHud.PlayerName(1)).Append(" <b>").Append(rules.GetWins(1)).Append(" – ")
            .Append(rules.GetWins(2)).Append("</b> ").Append(PhaseHud.PlayerName(2)).Append("\n\n");

        if (rules.getPhase() == GameRules.AttackPhase)
            body.Append("<b>Attaque</b> du village du ").Append(PhaseHud.PlayerName(other))
                .Append(" (").Append(Seconds(GameRules.AttackPhase)).Append(").\n");
        else
            body.Append("<b>Construction</b> (").Append(Seconds(GameRules.ConstructionPhase))
                .Append(") puis <b>préparation des troupes</b> (").Append(Seconds(GameRules.PreparationPhase)).Append(").\n");

        body.Append("\n").Append(PhaseHud.PlayerName(other)).Append(" : ne regardez pas l'écran.");
        handoverBody.text = body.ToString();
        handoverButtonLabel.text = "Je suis le joueur " + player + " : commencer  (Entrée)";
    }

    private string Seconds(int phase)
    {
        float duration = match.Timers != null ? match.Timers.GetPhaseDuration(phase) : 0f;
        return Mathf.RoundToInt(duration) + " s";
    }

    private void FillGameOver()
    {
        GameRules rules = match.Rules;
        int winner = rules.GameWinner;
        gameOverTitle.text = "Victoire du " + PhaseHud.PlayerName(winner) + " !";

        StringBuilder body = new StringBuilder();
        body.Append("Score final ").Append(PhaseHud.PlayerName(1)).Append(" <b>").Append(rules.GetWins(1)).Append(" – ")
            .Append(rules.GetWins(2)).Append("</b> ").Append(PhaseHud.PlayerName(2));
        if (rules.EndedByForfeit) body.Append("  (abandon)");
        body.Append("\n\n");
        foreach (string line in match.RoundHistory) body.Append(line).Append("\n");
        gameOverBody.text = body.ToString();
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
