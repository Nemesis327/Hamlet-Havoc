using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bandeau en haut de l'écran : manche, phase, chrono, score de la partie (BO5)
/// et bouton « Prêt » pour terminer la construction ou la préparation sans attendre.
/// L'interface est construite en code ; ce composant doit être sous un Canvas.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PhaseHud : MonoBehaviour
{
    [Header("Références (trouvées automatiquement si vides)")]
    [SerializeField] private GameRules gameRules;
    [SerializeField] private GameTimers gameTimers;

    [Header("Apparence")]
    [SerializeField] private Vector2 panelSize = new Vector2(520f, 120f);
    [SerializeField] private Color panelColor = new Color(0.07f, 0.08f, 0.11f, 0.9f);
    [SerializeField] private Color accentColor = new Color(1f, 0.82f, 0.3f);
    [SerializeField] private Color urgentColor = new Color(1f, 0.35f, 0.3f);
    [SerializeField] private Color readyColor = new Color(0.25f, 0.6f, 0.3f);

    private TextMeshProUGUI titleLabel;
    private TextMeshProUGUI timerLabel;
    private TextMeshProUGUI hintLabel;
    private TextMeshProUGUI scoreLabel;
    private Button readyButton;

    private void Start()
    {
        if (gameRules == null)
        {
            GameObject rulesObject = GameObject.FindGameObjectWithTag("GameRules");
            gameRules = rulesObject != null ? rulesObject.GetComponent<GameRules>() : FindAnyObjectByType<GameRules>();
        }
        if (gameTimers == null && gameRules != null) gameTimers = gameRules.GetComponent<GameTimers>();

        Build();
    }

    private void Build()
    {
        foreach (Transform child in transform) Destroy(child.gameObject);

        RectTransform root = (RectTransform)transform;
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 1f);
        root.sizeDelta = panelSize;
        root.anchoredPosition = new Vector2(0f, -10f);

        Image panel = UIFactory.CreateImage("Panel", root, panelColor);
        UIFactory.Stretch(panel.rectTransform);
        panel.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.12f);

        titleLabel = CreateLabel("Title", root, 22f, accentColor, FontStyles.Bold, 14f, 8f, 160f, 30f, TextAlignmentOptions.TopLeft);
        hintLabel = CreateLabel("Hint", root, 16f, new Color(1f, 1f, 1f, 0.8f), FontStyles.Normal, 14f, 40f, 160f, 24f, TextAlignmentOptions.TopLeft);
        scoreLabel = CreateLabel("Score", root, 17f, Color.white, FontStyles.Normal, 14f, 72f, 160f, 30f, TextAlignmentOptions.TopLeft);
        timerLabel = CreateLabel("Timer", root, 46f, Color.white, FontStyles.Bold, 0f, 0f, 0f, 0f, TextAlignmentOptions.Right);
        RectTransform timerRect = timerLabel.rectTransform;
        timerRect.anchorMin = timerRect.anchorMax = new Vector2(1f, 1f);
        timerRect.pivot = new Vector2(1f, 1f);
        timerRect.sizeDelta = new Vector2(140f, 56f);
        timerRect.anchoredPosition = new Vector2(-14f, -6f);

        readyButton = CreateReadyButton(root);
    }

    private static TextMeshProUGUI CreateLabel(string name, RectTransform root, float size, Color color, FontStyles style,
        float left, float top, float right, float height, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI label = UIFactory.CreateText(name, root, "", size, color, alignment, style);
        RectTransform rect = label.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(-right, -top);
        return label;
    }

    private Button CreateReadyButton(RectTransform root)
    {
        Image background = UIFactory.CreateImage("Ready Button", root, readyColor);
        RectTransform rect = background.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(1f, 0f);
        rect.sizeDelta = new Vector2(140f, 40f);
        rect.anchoredPosition = new Vector2(-14f, 10f);
        background.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.5f);

        Button button = background.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(() => { if (gameTimers != null) gameTimers.SkipPhase(); });

        TextMeshProUGUI label = UIFactory.CreateText("Label", background.transform, "Prêt", 20f, Color.white,
            TextAlignmentOptions.Center, FontStyles.Bold);
        UIFactory.Stretch(label.rectTransform);
        return button;
    }

    private void Update()
    {
        if (gameRules == null || titleLabel == null) return;

        int phase = gameRules.getPhase();
        scoreLabel.text = "Joueur 1  <b>" + gameRules.GetWins(1) + " – " + gameRules.GetWins(2) + "</b>  Joueur 2"
                          + "  <alpha=#88>(" + (gameRules.getMaxRounds() / 2 + 1) + " victoires)";

        if (!gameRules.isPlaying() && gameRules.GameWinner != 0)
        {
            titleLabel.text = "Partie terminée";
            hintLabel.text = "Le joueur " + gameRules.GameWinner + " remporte la partie !";
            timerLabel.text = "";
            readyButton.gameObject.SetActive(false);
            return;
        }

        titleLabel.text = "Manche " + Mathf.Max(1, gameRules.getRound()) + "  •  " + GameRules.PhaseName(phase);
        hintLabel.text = Hint(phase);

        float remaining = gameTimers != null ? gameTimers.RemainingTime : 0f;
        int seconds = Mathf.CeilToInt(remaining);
        timerLabel.text = (seconds / 60) + ":" + (seconds % 60).ToString("00");
        timerLabel.color = remaining <= 10f ? urgentColor : Color.white;

        readyButton.gameObject.SetActive(gameTimers != null && gameTimers.CanSkipPhase);
    }

    private static string Hint(int phase)
    {
        switch (phase)
        {
            case GameRules.ConstructionPhase: return "Construisez votre village avec l'argent.";
            case GameRules.PreparationPhase: return "Achetez vos troupes avec la nourriture.";
            case GameRules.AttackPhase: return "Posez vos troupes hors des zones claires.";
            default: return "";
        }
    }
}
