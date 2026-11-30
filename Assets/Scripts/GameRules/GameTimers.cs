using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Enchaîne les 3 phases d'une manche (construction, préparation des troupes, attaque)
/// et désigne le vainqueur à partir des bâtiments détruits pendant l'attaque.
/// </summary>
public class GameTimers : MonoBehaviour
{
    private GameRules gameRules;
    private readonly RoundScore score = new RoundScore();

    [SerializeField] private float timer;
    [Header("Durées des phases (secondes)")]
    [FormerlySerializedAs("phase1Duration")]
    [SerializeField, Min(1f)] private float constructionDuration = 60f;
    [SerializeField, Min(1f)] private float preparationDuration = 45f;
    [FormerlySerializedAs("phase2Duration")]
    [SerializeField, Min(1f)] private float attackDuration = 90f;

    /// <summary>Score de la manche en cours.</summary>
    public RoundScore Score => score;

    /// <summary>Durée totale de la phase en cours.</summary>
    public float CurrentPhaseDuration => GetPhaseDuration(gameRules != null ? gameRules.getPhase() : 0);

    /// <summary>Secondes restantes dans la phase en cours.</summary>
    public float RemainingTime => Mathf.Max(0f, CurrentPhaseDuration - timer);

    /// <summary>Vrai si la phase en cours peut être écourtée par le bouton « Prêt ».</summary>
    public bool CanSkipPhase => gameRules != null && gameRules.isPlaying()
        && (gameRules.getPhase() == GameRules.ConstructionPhase || gameRules.getPhase() == GameRules.PreparationPhase);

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
        if (gameRules != null && gameRules.isPlaying() && gameRules.getPhase() == GameRules.AttackPhase) EndRound();
    }

    /// <summary>Bouton « Prêt » : termine tout de suite la construction ou la préparation.</summary>
    public void SkipPhase()
    {
        if (CanSkipPhase) StartNextPhase();
    }

    private void Awake()
    {
        gameRules = GetComponent<GameRules>();
    }

    private void OnEnable() => BuildingObject.BuildingKilled += HandleBuildingKilled;

    private void OnDisable() => BuildingObject.BuildingKilled -= HandleBuildingKilled;

    private void Update()
    {
        if (gameRules.isPlaying())
            Tick(Time.deltaTime);
    }

    /// <summary>Fait avancer le chronomètre de la phase en cours.</summary>
    public void Tick(float deltaTime)
    {
        timer += deltaTime;

        switch (gameRules.getPhase())
        {
            case GameRules.ConstructionPhase:
                if (timer >= constructionDuration) StartNextPhase();
                break;
            case GameRules.PreparationPhase:
                if (timer >= preparationDuration) StartNextPhase();
                break;
            case GameRules.AttackPhase:
                // La destruction du bâtiment central met fin à la manche sans attendre.
                if (score.CentralWinner != 0 || timer >= attackDuration) EndRound();
                break;
            default:
                Debug.LogError("Phase is n°" + gameRules.getPhase() + " which is not possible");
                break;
        }
    }

    private void StartNextPhase()
    {
        gameRules.NextPhase();
        timer = 0f;
    }

    private void EndRound()
    {
        int winner = score.Winner;
        Debug.Log("Fin de manche : " + score.GetScore(1) + " - " + score.GetScore(2)
            + (winner == GameRules.Draw ? " (égalité)" : " (victoire P" + winner + ")"));

        score.Reset();
        timer = 0f;
        gameRules.NextRound(winner);
    }

    private void HandleBuildingKilled(BuildingObject building)
    {
        if (gameRules.getPhase() == GameRules.AttackPhase)
            score.Register(building);
    }
}
