using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bandeau en haut de l'écran, façon tableau des scores, sans phrases :
/// au centre la manche et le chrono (avec l'icône de la phase), de chaque côté un joueur (celui qui joue
/// a un fond à sa couleur, un cadre doré et une flèche) avec ses manches gagnées en coupes et, pendant les attaques, ses badges et le
/// pourcentage de bâtiments détruits. Les boutons « Prêt » et « Pause » sont dans le coin droit.
/// Affiche aussi, sous le chrono, l'explication de la dernière action refusée.
/// L'interface est construite en code ; ce composant doit être sous un Canvas.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PhaseHud : MonoBehaviour
{
    public static readonly Color PlayerOneColor = new Color(0.4f, 0.7f, 1f);
    public static readonly Color PlayerTwoColor = new Color(1f, 0.5f, 0.38f);

    private const float ClockWidth = 230f;
    private const float ClockHeight = 124f;
    private const float PlayerWidth = 410f;
    private const float CompactHeight = 76f;
    private const float AttackHeight = 124f;
    private const float Gap = 8f;
    private const float BoardWidth = ClockWidth + 2f * (PlayerWidth + Gap);
    /// <summary>Place gardée de chaque côté du tableau pour les boutons.</summary>
    private const float ButtonsMargin = 280f;

    private static readonly Color PlayerOneFill = new Color32(38, 88, 160, 255);
    private static readonly Color PlayerTwoFill = new Color32(168, 62, 44, 255);
    private static readonly Color EmptySlot = new Color(1f, 1f, 1f, 0.14f);
    private static readonly Color BarBack = new Color(0.07f, 0.07f, 0.1f, 1f);

    [Header("Références (trouvées automatiquement si vides)")]
    [SerializeField] private GameRules gameRules;
    [SerializeField] private GameTimers gameTimers;
    [SerializeField] private MatchController match;

    [Header("Apparence")]
    [SerializeField] private Color urgentColor = new Color(1f, 0.35f, 0.3f);
    [SerializeField, Min(0.5f)] private float messageDuration = 3f;

    /// <summary>Éléments du panneau d'un joueur.</summary>
    private class PlayerPanel
    {
        public RectTransform Rect;
        public Image Frame;
        public Image TurnArrow;
        public TextMeshProUGUI Name;
        public Image[] Cups;
        public CanvasGroup AttackRow;
        public readonly Image[] Stars = new Image[RoundScore.MaxBadges];
        public RectTransform Fill;
        public TextMeshProUGUI Percent;
    }

    private readonly PlayerPanel[] players = new PlayerPanel[3]; // indices 1 et 2
    private GameObject content;
    private RectTransform board;
    private TextMeshProUGUI roundLabel;
    private TextMeshProUGUI timerLabel;
    private Image phaseIcon;
    private TextMeshProUGUI messageLabel;
    private GameObject messageBox;
    private Button readyButton;
    private Button pauseButton;
    private float messageTimer;

    /// <summary>Couleur d'un joueur dans l'interface.</summary>
    public static Color ColorOf(int player) => player == 2 ? PlayerTwoColor : PlayerOneColor;

    /// <summary>Nom coloré d'un joueur (texte riche TextMeshPro).</summary>
    public static string PlayerName(int player) =>
        "<color=#" + ColorUtility.ToHtmlStringRGB(ColorOf(player)) + ">" + RawName(player) + "</color>";

    /// <summary>Noms affichés à la place de « Joueur 1 » / « Joueur 2 » (pseudos en ligne) ; vides en local.</summary>
    public static readonly string[] CustomNames = new string[3];

    /// <summary>Nom d'un joueur sans couleur.</summary>
    public static string RawName(int player) =>
        player >= 1 && player <= 2 && !string.IsNullOrEmpty(CustomNames[player]) ? CustomNames[player] : "Joueur " + player;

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

    // ------------------------------------------------------------------
    // Construction
    // ------------------------------------------------------------------

    private void Build()
    {
        foreach (Transform child in transform) Destroy(child.gameObject);

        RectTransform root = (RectTransform)transform;
        root.anchorMin = new Vector2(0f, 1f);
        root.anchorMax = new Vector2(1f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.sizeDelta = new Vector2(0f, AttackHeight + 16f);
        root.anchoredPosition = Vector2.zero;

        RectTransform area = UIFactory.CreateRect("Content", root);
        UIFactory.Stretch(area);
        content = area.gameObject;

        board = UIFactory.CreateRect("Board", area);
        PlaceTop(board, 0f, 8f, BoardWidth, AttackHeight);
        BuildClock(board);
        int winsNeeded = gameRules != null ? gameRules.WinsNeeded : 3;
        players[1] = BuildPlayer(board, 1, -(ClockWidth + PlayerWidth) * 0.5f - Gap, winsNeeded);
        players[2] = BuildPlayer(board, 2, (ClockWidth + PlayerWidth) * 0.5f + Gap, winsNeeded);

        pauseButton = PixelUI.CreateButton(area, "", PixelUI.SlateFill, PixelUI.WoodBorder, null, 68f, 26f,
            () => { if (match != null) match.SetPaused(true); });
        pauseButton.name = "Pause Button";
        ((Image)pauseButton.targetGraphic).pixelsPerUnitMultiplier = 1.7f;
        PlaceCorner((RectTransform)pauseButton.transform, 18f, 68f, 68f);
        Image pause = PixelUI.CreatePicture("Icon", pauseButton.transform, PixelUI.Icon(PixelUI.PauseIcon), PixelUI.Parchment);
        PlaceCenter(pause.rectTransform, 0f, 0f, 28f, 28f);

        readyButton = PixelUI.CreateButton(area, "PRÊT", new Color32(58, 128, 56, 255), PixelUI.GoldBorder, null, 68f, 30f,
            () => { if (gameTimers != null) gameTimers.SkipPhase(); });
        readyButton.name = "Ready Button";
        PlaceCorner((RectTransform)readyButton.transform, 18f + 68f + 10f, 170f, 68f);

        // Message d'action refusée, sous le tableau.
        Image box = PixelUI.CreateSmallFrame("Message", root, PixelUI.DangerFill, PixelUI.WoodBorder);
        box.raycastTarget = false;
        messageBox = box.gameObject;
        PlaceTop(box.rectTransform, 0f, AttackHeight + 18f, 760f, 46f);
        messageLabel = UIFactory.CreateText("Text", box.transform, "", 19f, PixelUI.Parchment, TextAlignmentOptions.Center, FontStyles.Bold);
        messageLabel.enableAutoSizing = true;
        messageLabel.fontSizeMin = 12f;
        messageLabel.fontSizeMax = 19f;
        UIFactory.Stretch(messageLabel.rectTransform, 16f, 16f, 4f, 4f);
        messageBox.SetActive(false);

        // Annonce du début de chaque phase, au milieu de l'écran.
        RectTransform banner = UIFactory.CreateRect("Phase Banner", root);
        banner.gameObject.AddComponent<PhaseBanner>().Build(gameRules, gameTimers);
    }

    private void BuildClock(RectTransform parent)
    {
        Image frame = PixelUI.CreateFrame("Clock", parent, PixelUI.PanelFill, PixelUI.GoldBorder);
        PlaceTop(frame.rectTransform, 0f, 0f, ClockWidth, ClockHeight);

        roundLabel = PixelUI.CreateTitle("Round", frame.transform, "", 23f, PixelUI.Gold);
        PlaceCenter(roundLabel.rectTransform, 0f, 27f, ClockWidth - 40f, 28f);

        phaseIcon = PixelUI.CreatePicture("Phase", frame.transform, PixelUI.Icon(PixelUI.HammerIcon), PixelUI.Muted);
        PlaceCenter(phaseIcon.rectTransform, -66f, -18f, 36f, 36f);

        timerLabel = PixelUI.CreateTitle("Timer", frame.transform, "", 46f, PixelUI.Parchment);
        timerLabel.characterSpacing = 0f;
        PlaceCenter(timerLabel.rectTransform, 22f, -18f, 134f, 56f);
    }

    private static PlayerPanel BuildPlayer(RectTransform parent, int player, float x, int winsNeeded)
    {
        PlayerPanel panel = new PlayerPanel();
        panel.Frame = PixelUI.CreateFrame("Player " + player, parent, PixelUI.PanelFill, PixelUI.WoodBorder);
        panel.Rect = panel.Frame.rectTransform;
        PlaceTop(panel.Rect, x, 0f, PlayerWidth, CompactHeight);

        // Première ligne, calée en haut : nom du joueur et manches gagnées.
        RectTransform header = UIFactory.CreateRect("Header", panel.Rect);
        PlaceTop(header, 0f, 18f, PlayerWidth - 40f, 40f);

        panel.TurnArrow = PixelUI.CreatePicture("Turn", header, PixelUI.Icon(PixelUI.ArrowIcon), PixelUI.Gold);
        PlaceCenter(panel.TurnArrow.rectTransform, -146f, 0f, 28f, 28f);

        panel.Name = PixelUI.CreateTitle("Name", header, "JOUEUR " + player, 27f, ColorOf(player),
            TextAlignmentOptions.Left);
        PlaceCenter(panel.Name.rectTransform, -26f, 0f, 200f, 36f);

        panel.Cups = new Image[winsNeeded];
        for (int i = 0; i < winsNeeded; i++)
        {
            panel.Cups[i] = PixelUI.CreatePicture("Cup", header, PixelUI.Icon(PixelUI.CupIcon), EmptySlot);
            PlaceCenter(panel.Cups[i].rectTransform, 154f - (winsNeeded - 1 - i) * 36f, 0f, 30f, 30f);
        }

        // Seconde ligne, pendant les attaques : badges et pourcentage détruit.
        RectTransform row = UIFactory.CreateRect("Attack", panel.Rect);
        PlaceTop(row, 0f, 64f, PlayerWidth - 40f, 40f);
        panel.AttackRow = row.gameObject.AddComponent<CanvasGroup>();

        for (int i = 0; i < panel.Stars.Length; i++)
        {
            panel.Stars[i] = PixelUI.CreatePicture("Star", row, PixelUI.Icon(PixelUI.StarIcon), EmptySlot);
            PlaceCenter(panel.Stars[i].rectTransform, -147f + i * 34f, 0f, 30f, 30f);
        }

        Image flame = PixelUI.CreatePicture("Flame", row, PixelUI.Icon(PixelUI.FlameIcon), PixelUI.Fire);
        PlaceCenter(flame.rectTransform, -37f, 1f, 28f, 28f);

        const float barWidth = 114f;
        Image bar = UIFactory.CreateImage("Bar", row, BarBack);
        bar.raycastTarget = false;
        PlaceCenter(bar.rectTransform, 38f, 0f, barWidth, 20f);

        Image fill = UIFactory.CreateImage("Fill", bar.transform, PixelUI.Fire);
        fill.raycastTarget = false;
        panel.Fill = fill.rectTransform;
        UIFactory.Stretch(panel.Fill, 3f, 3f, 3f, 3f);

        // Repère des 50 % : le premier palier de badge.
        Image half = UIFactory.CreateImage("Half", bar.transform, PixelUI.Parchment);
        half.raycastTarget = false;
        PlaceCenter(half.rectTransform, 0f, 0f, 3f, 28f);

        panel.Percent = PixelUI.CreateTitle("Percent", row, "", 24f, PixelUI.Parchment, TextAlignmentOptions.Right);
        panel.Percent.characterSpacing = 0f;
        PlaceCenter(panel.Percent.rectTransform, 135f, 0f, 74f, 34f);
        return panel;
    }

    /// <summary>Ancré en haut au centre du parent.</summary>
    private static void PlaceTop(RectTransform rect, float x, float top, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, -top);
    }

    /// <summary>Placé par rapport au centre du parent.</summary>
    private static void PlaceCenter(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, y);
    }

    /// <summary>Ancré dans le coin en haut à droite, à <paramref name="right"/> du bord.</summary>
    private static void PlaceCorner(RectTransform rect, float right, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(-right, -16f);
    }

    // ------------------------------------------------------------------
    // Affichage
    // ------------------------------------------------------------------

    private void ShowMessage(string message)
    {
        if (messageLabel == null) return;
        messageLabel.text = message;
        messageBox.SetActive(true);
        messageTimer = messageDuration;
    }

    private void Update()
    {
        if (gameRules == null || content == null) return;

        // Le bandeau n'apparaît que pendant un tour en cours (les écrans de match couvrent le reste).
        bool visible = match == null ? gameRules.isPlaying() : match.CurrentState == MatchController.State.Playing;
        if (content.activeSelf != visible) content.SetActive(visible);

        if (messageTimer > 0f)
        {
            messageTimer -= Time.unscaledDeltaTime;
            if (messageTimer <= 0f || !visible) messageBox.SetActive(false);
        }
        if (!visible) return;
        FitWidth();

        int phase = gameRules.getPhase();
        roundLabel.text = "MANCHE " + Mathf.Max(1, gameRules.getRound());
        phaseIcon.sprite = PixelUI.Icon(phase == GameRules.AttackPhase ? PixelUI.SwordIcon
            : phase == GameRules.PreparationPhase ? PixelUI.HelmetIcon : PixelUI.HammerIcon);

        float remaining = gameTimers != null ? gameTimers.RemainingTime : 0f;
        int seconds = Mathf.CeilToInt(remaining);
        timerLabel.text = (seconds / 60) + ":" + (seconds % 60).ToString("00");
        timerLabel.color = remaining <= 10f ? urgentColor : PixelUI.Parchment;

        for (int player = 1; player <= 2; player++) RefreshPlayer(players[player], player, phase);

        readyButton.gameObject.SetActive(gameTimers != null && gameTimers.CanSkipPhase);
        pauseButton.gameObject.SetActive(match != null);
    }

    private void RefreshPlayer(PlayerPanel panel, int player, int phase)
    {
        bool active = gameRules.ActivePlayer == player;
        // Le joueur qui joue : fond à sa couleur et nom en clair ; l'autre reste sombre.
        Color fill = !active ? PixelUI.PanelFill : player == 2 ? PlayerTwoFill : PlayerOneFill;
        panel.Frame.sprite = PixelUI.Frame(fill, active ? PixelUI.GoldBorder : PixelUI.WoodBorder);
        panel.Name.color = active ? PixelUI.Parchment : ColorOf(player);
        panel.Name.text = RawName(player).ToUpperInvariant();
        panel.TurnArrow.enabled = active;

        for (int i = 0; i < panel.Cups.Length; i++)
            panel.Cups[i].color = i < gameRules.GetWins(player) ? PixelUI.Gold : EmptySlot;

        bool attack = phase == GameRules.AttackPhase && gameTimers != null;
        panel.AttackRow.gameObject.SetActive(attack);
        panel.Rect.sizeDelta = new Vector2(PlayerWidth, attack ? AttackHeight : CompactHeight);
        if (!attack) return;

        RoundScore score = gameTimers.Score;
        // Le joueur qui n'a pas encore attaqué dans la manche est estompé.
        panel.AttackRow.alpha = active || gameRules.IsLastTurnOfRound ? 1f : 0.4f;
        for (int i = 0; i < panel.Stars.Length; i++)
            panel.Stars[i].color = i < score.GetBadges(player) ? PixelUI.Gold : EmptySlot;

        int percent = score.GetPercent(player);
        panel.Percent.text = percent + " %";
        panel.Fill.gameObject.SetActive(percent > 0);
        panel.Fill.anchorMax = new Vector2(percent / 100f, 1f);
        panel.Fill.offsetMax = new Vector2(percent >= 100 ? -3f : 0f, -3f);
    }

    /// <summary>Le tableau rétrécit dans les fenêtres étroites pour laisser la place aux boutons.</summary>
    private void FitWidth()
    {
        float width = ((RectTransform)transform).rect.width;
        float scale = Mathf.Clamp((width - 2f * ButtonsMargin) / BoardWidth, 0.5f, 1f);
        board.localScale = new Vector3(scale, scale, 1f);
    }
}
