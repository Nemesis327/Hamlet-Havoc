using TMPro;
using UnityEngine;

/// <summary>
/// Bandeau en haut de l'écran : joueur actif, manche, phase, chrono, score de la partie (BO5),
/// action possible, condition de victoire, et boutons « Prêt » (termine la construction ou la préparation)
/// et « Pause ». Affiche aussi, sous le bandeau, l'explication de la dernière action refusée.
/// L'interface est construite en code ; ce composant doit être sous un Canvas.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PhaseHud : MonoBehaviour
{
    public static readonly Color PlayerOneColor = new Color(0.4f, 0.7f, 1f);
    public static readonly Color PlayerTwoColor = new Color(1f, 0.5f, 0.38f);

    [Header("Références (trouvées automatiquement si vides)")]
    [SerializeField] private GameRules gameRules;
    [SerializeField] private GameTimers gameTimers;
    [SerializeField] private MatchController match;

    [Header("Apparence")]
    [SerializeField] private Vector2 hudSize = new Vector2(1180f, 172f);
    [SerializeField] private Color panelColor = new Color(0.07f, 0.08f, 0.11f, 0.92f);
    [SerializeField] private Color urgentColor = new Color(1f, 0.35f, 0.3f);
    [SerializeField] private Color readyColor = new Color(0.25f, 0.6f, 0.3f);
    [SerializeField, Min(0.5f)] private float messageDuration = 3f;

    private TextMeshProUGUI titleLabel;
    private TextMeshProUGUI roundLabel;
    private TextMeshProUGUI hintLabel;
    private TextMeshProUGUI goalLabel;
    private TextMeshProUGUI timerLabel;
    private TextMeshProUGUI messageLabel;
    private UnityEngine.UI.Image messageBackground;
    private UnityEngine.UI.Button readyButton;
    private UnityEngine.UI.Button pauseButton;
    private GameObject panel;
    private float messageTimer;

    /// <summary>Couleur d'un joueur dans l'interface.</summary>
    public static Color ColorOf(int player) => player == 2 ? PlayerTwoColor : PlayerOneColor;

    /// <summary>Nom coloré d'un joueur (texte riche TextMeshPro).</summary>
    public static string PlayerName(int player) =>
        "<color=#" + ColorUtility.ToHtmlStringRGB(ColorOf(player)) + ">Joueur " + player + "</color>";

    private void Start()
    {
        if (gameRules == null)
        {
            GameObject rulesObject = GameObject.FindGameObjectWithTag("GameRules");
            gameRules = rulesObject != null ? rulesObject.GetComponent<GameRules>() : FindAnyObjectByType<GameRules>();
        }
        if (gameTimers == null && gameRules != null) gameTimers = gameRules.GetComponent<GameTimers>();
        if (match == null) match = FindAnyObjectByType<MatchController>();

        Build();
        Feedback.Refused += ShowMessage;
    }

    private void OnDestroy() => Feedback.Refused -= ShowMessage;

    private void Build()
    {
        foreach (Transform child in transform) Destroy(child.gameObject);

        RectTransform root = (RectTransform)transform;
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.sizeDelta = hudSize;
        root.anchoredPosition = new Vector2(0f, -8f);

        UnityEngine.UI.Image background = UIFactory.CreateImage("Panel", root, panelColor);
        UIFactory.Stretch(background.rectTransform);
        background.gameObject.AddComponent<UnityEngine.UI.Outline>().effectColor = new Color(1f, 1f, 1f, 0.12f);
        panel = background.gameObject;
        RectTransform content = background.rectTransform;

        // En haut à droite : le chrono ; en bas à droite : les boutons. Les textes rétrécissent plutôt que d'être coupés.
        const float besideTimer = 200f, besideButtons = 345f;
        titleLabel = CreateLabel("Title", content, 26f, Color.white, FontStyles.Bold, 16f, 8f, besideTimer, 32f, 16f);
        roundLabel = CreateLabel("Round", content, 17f, new Color(1f, 1f, 1f, 0.9f), FontStyles.Normal, 16f, 42f, besideTimer, 24f, 12f);
        hintLabel = CreateLabel("Hint", content, 17f, new Color(1f, 0.85f, 0.45f), FontStyles.Normal, 16f, 68f, besideButtons, 46f, 11f);
        hintLabel.textWrappingMode = TextWrappingModes.Normal;
        goalLabel = CreateLabel("Goal", content, 15f, new Color(1f, 1f, 1f, 0.7f), FontStyles.Italic, 16f, 116f, besideButtons, 50f, 10f);
        goalLabel.textWrappingMode = TextWrappingModes.Normal;

        timerLabel = CreateLabel("Timer", content, 44f, Color.white, FontStyles.Bold, 0f, 0f, 0f, 0f);
        timerLabel.alignment = TextAlignmentOptions.Right;
        RectTransform timerRect = timerLabel.rectTransform;
        timerRect.anchorMin = timerRect.anchorMax = new Vector2(1f, 1f);
        timerRect.pivot = new Vector2(1f, 1f);
        timerRect.sizeDelta = new Vector2(170f, 54f);
        timerRect.anchoredPosition = new Vector2(-16f, -6f);

        readyButton = CreateButton(content, "Prêt", readyColor, new Vector2(-176f, 12f), () => { if (gameTimers != null) gameTimers.SkipPhase(); });
        pauseButton = CreateButton(content, "Pause", new Color(0.3f, 0.33f, 0.42f), new Vector2(-16f, 12f), () => { if (match != null) match.SetPaused(true); });

        // Message d'action refusée, sous le bandeau.
        messageBackground = UIFactory.CreateImage("Message", root, new Color(0.45f, 0.08f, 0.08f, 0.92f));
        messageBackground.raycastTarget = false;
        RectTransform messageRect = messageBackground.rectTransform;
        messageRect.anchorMin = new Vector2(0f, 0f);
        messageRect.anchorMax = new Vector2(1f, 0f);
        messageRect.pivot = new Vector2(0.5f, 1f);
        messageRect.sizeDelta = new Vector2(0f, 38f);
        messageRect.anchoredPosition = new Vector2(0f, -6f);
        messageLabel = UIFactory.CreateText("Text", messageRect, "", 18f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.Stretch(messageLabel.rectTransform, 10f, 10f, 0f, 0f);
        messageBackground.gameObject.SetActive(false);
    }

    private static TextMeshProUGUI CreateLabel(string name, RectTransform root, float size, Color color, FontStyles style,
        float left, float top, float right, float height, float minSize = 0f)
    {
        TextMeshProUGUI label = UIFactory.CreateText(name, root, "", size, color, TextAlignmentOptions.TopLeft, style);
        if (minSize > 0f)
        {
            label.enableAutoSizing = true;
            label.fontSizeMin = minSize;
            label.fontSizeMax = size;
        }
        RectTransform rect = label.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(-right, -top);
        return label;
    }

    private static UnityEngine.UI.Button CreateButton(RectTransform root, string text, Color color, Vector2 position, UnityEngine.Events.UnityAction onClick)
    {
        UnityEngine.UI.Image background = UIFactory.CreateImage(text + " Button", root, color);
        RectTransform rect = background.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = new Vector2(150f, 38f);
        rect.anchoredPosition = position;
        background.gameObject.AddComponent<UnityEngine.UI.Outline>().effectColor = new Color(0f, 0f, 0f, 0.5f);

        UnityEngine.UI.Button button = background.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(onClick);

        TextMeshProUGUI label = UIFactory.CreateText("Label", background.transform, text, 19f, Color.white,
            TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.Stretch(label.rectTransform);
        return button;
    }

    private void ShowMessage(string message)
    {
        if (messageLabel == null) return;
        messageLabel.text = message;
        messageBackground.gameObject.SetActive(true);
        messageTimer = messageDuration;
    }

    private void Update()
    {
        if (gameRules == null || titleLabel == null) return;

        // Le bandeau n'apparaît que pendant un tour en cours (les écrans de match couvrent le reste).
        bool visible = match == null ? gameRules.isPlaying() : match.CurrentState == MatchController.State.Playing;
        if (panel.activeSelf != visible) panel.SetActive(visible);
        FitWidth();

        if (messageTimer > 0f)
        {
            messageTimer -= Time.unscaledDeltaTime;
            if (messageTimer <= 0f || !visible) messageBackground.gameObject.SetActive(false);
        }
        if (!visible) return;

        int phase = gameRules.getPhase();
        int player = gameRules.ActivePlayer;
        titleLabel.text = PlayerName(player) + "  •  " + GameRules.PhaseName(phase)
                          + (phase == GameRules.AttackPhase ? "  <size=75%>sur le village du " + PlayerName(gameRules.Defender) + "</size>" : "");

        roundLabel.text = "Manche " + Mathf.Max(1, gameRules.getRound()) + (gameRules.IsReplay ? " (rejouée)" : "")
                          + "   •   Score  " + PlayerName(1) + " <b>" + gameRules.GetWins(1) + " – " + gameRules.GetWins(2) + "</b> " + PlayerName(2)
                          + "   •   premier à " + gameRules.WinsNeeded + " manches";
        hintLabel.text = Hint(phase);
        goalLabel.text = Goal(phase);

        float remaining = gameTimers != null ? gameTimers.RemainingTime : 0f;
        int seconds = Mathf.CeilToInt(remaining);
        timerLabel.text = (seconds / 60) + ":" + (seconds % 60).ToString("00");
        timerLabel.color = remaining <= 10f ? urgentColor : Color.white;

        readyButton.gameObject.SetActive(gameTimers != null && gameTimers.CanSkipPhase);
        pauseButton.gameObject.SetActive(match != null);
    }

    /// <summary>Le bandeau ne dépasse jamais la largeur de l'écran (fenêtres étroites).</summary>
    private void FitWidth()
    {
        RectTransform root = (RectTransform)transform;
        RectTransform parent = root.parent as RectTransform;
        if (parent == null) return;
        float width = Mathf.Min(hudSize.x, parent.rect.width - 20f);
        if (!Mathf.Approximately(root.sizeDelta.x, width)) root.sizeDelta = new Vector2(width, hudSize.y);
    }

    private static string Hint(int phase)
    {
        switch (phase)
        {
            case GameRules.ConstructionPhase:
                return "Construisez avec l'argent (barre du bas, touches 1-9). Clic sur un bâtiment : déplacer, clic droit : revendre.";
            case GameRules.PreparationPhase:
                return "Achetez vos troupes avec la nourriture (+ / −). La nourriture restante est perdue.";
            case GameRules.AttackPhase:
                return "Choisissez une troupe et posez-la hors des zones claires. Elles attaquent seules.";
            default: return "";
        }
    }

    private const string BadgeRules = "1 badge pour 50 % des bâtiments, 1 pour la Maison, 1 pour tout détruire (remparts et bombes exclus).";

    private string Goal(int phase)
    {
        if (phase != GameRules.AttackPhase || gameTimers == null)
            return "Manche gagnée avec le plus de badges : " + BadgeRules
                   + " Égalité : meilleur %, puis le plus rapide à tout détruire.";

        RoundScore score = gameTimers.Score;
        int attacker = gameRules.ActivePlayer;
        string text = "<b>Vos badges : " + score.GetBadges(attacker) + "/" + RoundScore.MaxBadges + "  •  "
                      + score.GetPercent(attacker) + " % détruits (" + score.GetScore(attacker) + "/" + score.GetTotal(attacker) + ")</b>";

        // Pendant la seconde attaque, on rappelle le résultat à battre.
        if (gameRules.IsLastTurnOfRound)
        {
            int other = GameRules.Opponent(attacker);
            text += "   —   à battre : " + score.GetBadges(other) + "/" + RoundScore.MaxBadges + ", " + score.GetPercent(other) + " %";
            if (score.DestroyedEverything(other))
                text += " en " + score.GetFullDestructionTime(other).ToString("0.0") + " s";
        }
        return text + "\n" + BadgeRules;
    }

}
