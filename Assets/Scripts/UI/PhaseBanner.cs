using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Annonce animée du début de chaque phase (« CONSTRUCTION », « RECRUTEMENT », « ATTAQUE ! ») :
/// un bandeau encadré apparaît en rebondissant au milieu de l'écran, reste un instant puis s'efface.
/// Purement visuel, il ne bloque aucun clic. Créé par <see cref="PhaseHud"/>.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class PhaseBanner : MonoBehaviour
{
    private const float Width = 920f;
    private const float Height = 132f;
    private const float PopDuration = 0.28f;
    private const float HoldDuration = 1.2f;
    private const float FadeDuration = 0.45f;

    private GameRules gameRules;
    private GameTimers gameTimers;
    private CanvasGroup group;
    private RectTransform panel;
    private Image leftIcon;
    private Image rightIcon;
    private TextMeshProUGUI title;
    private TextMeshProUGUI subtitle;
    private float age = float.MaxValue;

    /// <summary>Construit le bandeau (caché) et s'abonne aux tours de la partie.</summary>
    public void Build(GameRules rules, GameTimers timers)
    {
        gameRules = rules;
        gameTimers = timers;

        RectTransform root = (RectTransform)transform;
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 1f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(Width, Height);
        // Un peu au-dessus du milieu d'un écran de référence (1080 de haut).
        root.anchoredPosition = new Vector2(0f, -480f);
        group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = 0f;

        Image frame = PixelUI.CreateFrame("Panel", root, PixelUI.PanelFill, PixelUI.GoldBorder);
        frame.raycastTarget = false;
        panel = frame.rectTransform;
        UIFactory.Stretch(panel);

        leftIcon = CreateIcon(panel, 70f);
        rightIcon = CreateIcon(panel, -70f);

        title = PixelUI.CreateTitle("Title", panel, "", 58f, PixelUI.Gold);
        title.characterSpacing = 8f;
        title.enableAutoSizing = true;
        title.fontSizeMin = 30f;
        title.fontSizeMax = 58f;
        UIFactory.Stretch(title.rectTransform, 130f, 130f, 14f, 46f);
        subtitle = UIFactory.CreateText("Subtitle", panel, "", 22f, PixelUI.Parchment, TextAlignmentOptions.Center, FontStyles.Bold);
        subtitle.enableAutoSizing = true;
        subtitle.fontSizeMin = 14f;
        subtitle.fontSizeMax = 22f;
        UIFactory.Stretch(subtitle.rectTransform, 130f, 130f, 84f, 14f);

        if (gameRules != null)
        {
            gameRules.TurnStarted += HandleTurnStarted;
            gameRules.PlayerReady += Show;
        }
    }

    private static Image CreateIcon(RectTransform parent, float x)
    {
        Image icon = PixelUI.CreatePicture("Icon", parent, null, PixelUI.Gold);
        RectTransform rect = icon.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(x > 0f ? 0f : 1f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, 0f);
        rect.sizeDelta = Vector2.one * 64f;
        return icon;
    }

    private void OnDestroy()
    {
        if (gameRules == null) return;
        gameRules.TurnStarted -= HandleTurnStarted;
        gameRules.PlayerReady -= Show;
    }

    // Sans écran de transition (même joueur, phase suivante), le tour commence tout de suite.
    private void HandleTurnStarted(int phase, int player)
    {
        if (!gameRules.IsAwaitingPlayer) Show();
    }

    /// <summary>Annonce la phase qui commence.</summary>
    public void Show()
    {
        if (gameRules == null || !gameRules.isPlaying()) return;
        int phase = gameRules.getPhase();
        string[] icon = phase == GameRules.AttackPhase ? PixelUI.SwordIcon
            : phase == GameRules.PreparationPhase ? PixelUI.HelmetIcon : PixelUI.HammerIcon;
        leftIcon.sprite = rightIcon.sprite = PixelUI.Icon(icon);
        leftIcon.color = rightIcon.color = phase == GameRules.AttackPhase ? PixelUI.Fire : PixelUI.Gold;
        title.text = phase == GameRules.AttackPhase ? "ATTAQUE !" : phase == GameRules.PreparationPhase ? "RECRUTEMENT" : "CONSTRUCTION";
        title.color = phase == GameRules.AttackPhase ? PixelUI.Fire : PixelUI.Gold;

        int seconds = gameTimers != null ? Mathf.RoundToInt(gameTimers.GetPhaseDuration(phase)) : 0;
        string action = phase == GameRules.AttackPhase ? "posez vos troupes"
            : phase == GameRules.PreparationPhase ? "achetez vos troupes" : "placez vos bâtiments";
        subtitle.text = PhaseHud.PlayerName(gameRules.ActivePlayer) + "  •  " + action
                        + (seconds > 0 ? "  •  " + seconds + " s" : "");
        age = 0f;
        transform.SetAsLastSibling();
    }

    private void Update()
    {
        if (group == null || age == float.MaxValue) return;
        age += Time.unscaledDeltaTime;
        float total = PopDuration + HoldDuration + FadeDuration;
        if (age >= total || (gameRules != null && gameRules.IsAwaitingPlayer))
        {
            group.alpha = 0f;
            age = float.MaxValue;
            return;
        }

        // Apparition avec un léger rebond, puis fondu.
        float pop = Mathf.Clamp01(age / PopDuration);
        float scale = pop < 1f ? Mathf.LerpUnclamped(0.6f, 1f, EaseOutBack(pop)) : 1f;
        panel.localScale = Vector3.one * scale;
        float fade = Mathf.Clamp01((age - PopDuration - HoldDuration) / FadeDuration);
        group.alpha = Mathf.Min(pop * 2f, 1f) * (1f - fade);
    }

    private static float EaseOutBack(float t)
    {
        const float overshoot = 1.7f;
        t -= 1f;
        return 1f + t * t * ((overshoot + 1f) * t + overshoot);
    }
}
