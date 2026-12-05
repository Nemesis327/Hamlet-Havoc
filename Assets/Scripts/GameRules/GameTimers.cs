using System;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Chronomètre les tours de la manche (construction, préparation, attaque de chaque joueur),
/// compte les bâtiments détruits pendant chaque attaque et désigne le vainqueur après la seconde attaque.
/// Le chrono est arrêté tant que le joueur actif n'a pas confirmé l'écran de transition.
/// </summary>
public class GameTimers : MonoBehaviour
{
    private GameRules gameRules;
    private RoundScore score = new RoundScore();

    [SerializeField] private float timer;
    [Header("Durées des phases (secondes)")]
    [FormerlySerializedAs("phase1Duration")]
    [SerializeField, Min(1f)] private float constructionDuration = 60f;
    [SerializeField, Min(1f)] private float preparationDuration = 45f;
    [FormerlySerializedAs("phase2Duration")]
    [SerializeField, Min(1f)] private float attackDuration = 90f;

    /// <summary>
    /// Partie en ligne : le serveur décide des changements de tour. Le chrono ne fait que s'afficher ; « Prêt » et la fin
    /// de l'attaque déclenchent <see cref="PhaseEndRequested"/> (une fois par tour) au lieu de passer au tour suivant.
    /// </summary>
    public bool ExternallyDriven { get; set; }

    /// <summary>Partie en ligne : le joueur a fini son tour (« Prêt », ou plus rien à attaquer).</summary>
    public event Action PhaseEndRequested;

    private bool phaseEndRequested;

    /// <summary>Score de la manche en cours.</summary>
    public RoundScore Score => score;

    /// <summary>Score de la dernière manche terminée (null avant la première).</summary>
    public RoundScore LastRoundScore { get; private set; }

    /// <summary>Secondes écoulées dans le tour en cours.</summary>
    public float Elapsed => timer;

    /// <summary>Durée totale de la phase en cours.</summary>
    public float CurrentPhaseDuration => GetPhaseDuration(gameRules != null ? gameRules.getPhase() : 0);

    /// <summary>Secondes restantes dans la phase en cours.</summary>
    public float RemainingTime => Mathf.Max(0f, CurrentPhaseDuration - timer);

    /// <summary>Vrai si le tour en cours peut être écourté par le bouton « Prêt ».</summary>
    public bool CanSkipPhase => IsRunning
        && (gameRules.getPhase() == GameRules.ConstructionPhase || gameRules.getPhase() == GameRules.PreparationPhase);

    /// <summary>Vrai quand le chrono tourne (partie en cours, joueur devant l'écran).</summary>
    public bool IsRunning => gameRules != null && gameRules.isPlaying() && !gameRules.IsAwaitingPlayer;

    public float GetPhaseDuration(int phase)
    {
        switch (phase)
        {
            case GameRules.ConstructionPhase: return constructionDuration;
            case GameRules.PreparationPhase: return preparationDuration;
            case GameRules.AttackPhase: return attackDuration;
            default: return 0f;
        }
    }

    public void SetPhaseDurations(float construction, float preparation, float attack)
    {
        constructionDuration = Mathf.Max(1f, construction);
        preparationDuration = Mathf.Max(1f, preparation);
        attackDuration = Mathf.Max(1f, attack);
    }

    /// <summary>Termine l'attaque sans attendre la fin du chrono (plus rien à placer, plus de troupes).</summary>
    public void EndAttack()
    {
        if (!IsRunning || gameRules.getPhase() != GameRules.AttackPhase) return;
        if (ExternallyDriven) RequestPhaseEnd();
        else FinishAttack();
    }

    /// <summary>Bouton « Prêt » : termine tout de suite la construction ou la préparation.</summary>
    public void SkipPhase()
    {
        if (!CanSkipPhase) return;
        if (ExternallyDriven) RequestPhaseEnd();
        else gameRules.NextTurn();
    }

    private void RequestPhaseEnd()
    {
        if (phaseEndRequested) return;
        phaseEndRequested = true;
        PhaseEndRequested?.Invoke();
    }

    private void Awake()
    {
        EnsureRules();
    }

    private void EnsureRules()
    {
        if (gameRules != null) return;
        gameRules = GetComponent<GameRules>();
        if (gameRules == null) return;
        gameRules.TurnStarted += HandleTurnStarted;
        gameRules.GameStarted += HandleGameStarted;
    }

    private void OnEnable() => BuildingObject.BuildingKilled += HandleBuildingKilled;

    private void OnDisable() => BuildingObject.BuildingKilled -= HandleBuildingKilled;

    private void OnDestroy()
    {
        if (gameRules == null) return;
        gameRules.TurnStarted -= HandleTurnStarted;
        gameRules.GameStarted -= HandleGameStarted;
    }

    private void HandleGameStarted()
    {
        score.Reset();
        LastRoundScore = null;
    }

    private void HandleTurnStarted(int phase, int player)
    {
        timer = 0f;
        phaseEndRequested = false;
        // En ligne, chaque attaque est comptée à part (pas de fin de manche locale qui remettrait le score à zéro).
        if (ExternallyDriven && phase == GameRules.AttackPhase) score.Reset();
    }

    private void Update()
    {
        if (IsRunning) Tick(Time.deltaTime);
    }

    /// <summary>Fait avancer le chronomètre du tour en cours (sans effet pendant une transition).</summary>
    public void Tick(float deltaTime)
    {
        EnsureRules();
        if (!IsRunning) return;
        timer += deltaTime;

        if (ExternallyDriven)
        {
            if (gameRules.getPhase() != GameRules.AttackPhase) return;
            RefreshTotal();
            if (score.DestroyedEverything(gameRules.ActivePlayer)) RequestPhaseEnd();
            return;
        }

        switch (gameRules.getPhase())
        {
            case GameRules.ConstructionPhase:
                if (timer >= constructionDuration) gameRules.NextTurn();
                break;
            case GameRules.PreparationPhase:
                if (timer >= preparationDuration) gameRules.NextTurn();
                break;
            case GameRules.AttackPhase:
                // Quand il ne reste plus rien à détruire, l'attaque se termine sans attendre.
                RefreshTotal();
                if (score.DestroyedEverything(gameRules.ActivePlayer) || timer >= attackDuration) FinishAttack();
                break;
            default:
                Debug.LogError("Phase is n°" + gameRules.getPhase() + " which is not possible");
                break;
        }
    }

    /// <summary>Compte les bâtiments du village attaqué, qui servent au pourcentage et aux badges.</summary>
    private void RefreshTotal()
    {
        int total = 0;
        for (int i = 0; i < Combattant.All.Count; i++)
            if (Combattant.All[i] is BuildingObject building && building.TeamId == gameRules.Defender && building.CountsForScore)
                total++;
        score.SetTotal(gameRules.ActivePlayer, total);
    }

    private void FinishAttack()
    {
        RefreshTotal();
        if (!gameRules.IsLastTurnOfRound)
        {
            gameRules.NextTurn();
            return;
        }

        int winner = score.Winner;
        Debug.Log("Fin de manche : J1 " + score.GetBadges(1) + " badge(s) " + score.GetPercent(1) + " % - J2 " + score.GetBadges(2) + " badge(s) " + score.GetPercent(2) + " %"
            + (winner == GameRules.Draw ? " (égalité, manche rejouée)" : " (victoire du joueur " + winner + ")"));

        LastRoundScore = score.Clone();
        score.Reset();
        timer = 0f;
        gameRules.NextRound(winner);
    }

    private void HandleBuildingKilled(BuildingObject building)
    {
        // Seuls les bâtiments du défenseur, détruits pendant l'attaque, comptent.
        if (gameRules == null || !gameRules.isPlaying() || gameRules.getPhase() != GameRules.AttackPhase) return;
        if (building.TeamId != gameRules.Defender) return;
        score.Register(building, timer);
        RefreshTotal();
    }
}
