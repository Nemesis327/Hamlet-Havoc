using UnityEngine;

/// <summary>
/// Applique les règles de <see cref="EconomySettings"/> aux ressources (<see cref="Money"/>) d'un joueur
/// au fil des phases :
/// - début de partie : argent de départ, pas de nourriture ;
/// - nouvelle manche (phase de construction) : dotation d'argent + banques + bonus du perdant ;
/// - phase de préparation : ration de nourriture + fermes + bonus du perdant ;
/// - phase d'attaque : la nourriture restante est perdue.
/// La production compte les bâtiments encore debout de l'équipe du joueur.
/// </summary>
[RequireComponent(typeof(Money))]
public class PlayerEconomy : MonoBehaviour
{
    [Tooltip("Numéro du joueur (1 ou 2), utilisé pour savoir s'il a perdu la manche précédente.")]
    [SerializeField, Min(1)] private int playerId = 1;
    [Tooltip("Équipe dont les bâtiments produisent pour ce joueur.")]
    [SerializeField, Min(0)] private int team = 1;
    [SerializeField] private EconomySettings settings = new EconomySettings();

    private Money money;
    private GameRules gameRules;
    private int roundNumber = 1;
    private int lastRulesRound;

    public EconomySettings Settings => settings;
    public int RoundNumber => roundNumber;

    private void Awake()
    {
        money = GetComponent<Money>();
    }

    private void Start()
    {
        GameObject rulesObject = GameObject.FindGameObjectWithTag("GameRules");
        Bind(rulesObject != null ? rulesObject.GetComponent<GameRules>() : FindAnyObjectByType<GameRules>());
    }

    private void OnDestroy()
    {
        if (gameRules != null) gameRules.PhaseChanged -= HandlePhaseChanged;
    }

    /// <summary>Branche l'économie sur les règles de la partie et donne les ressources de départ.</summary>
    public void Bind(GameRules rules)
    {
        if (money == null) money = GetComponent<Money>();
        if (gameRules != null) gameRules.PhaseChanged -= HandlePhaseChanged;

        gameRules = rules;
        roundNumber = 1;
        money.setBuildingMoney(settings.startingMoney);
        money.SetFood(0);

        if (gameRules == null)
        {
            Debug.LogError("PlayerEconomy : GameRules introuvable.", this);
            return;
        }

        lastRulesRound = gameRules.getRound();
        gameRules.PhaseChanged += HandlePhaseChanged;
        if (gameRules.getPhase() == GameRules.PreparationPhase) GiveFoodRation();
    }

    private void HandlePhaseChanged(int phase)
    {
        switch (phase)
        {
            case GameRules.ConstructionPhase:
                // Nouvelle manche seulement si le numéro de manche a changé (pas au tout premier passage).
                if (gameRules.getRound() == lastRulesRound) break;
                lastRulesRound = gameRules.getRound();
                roundNumber++;
                money.SetFood(0);
                money.GainBuildingMoney(settings.GetRoundMoney(CountProduction(true), LostLastRound()));
                break;
            case GameRules.PreparationPhase:
                GiveFoodRation();
                break;
            case GameRules.AttackPhase:
                money.SetFood(0);
                break;
        }
    }

    private void GiveFoodRation()
    {
        money.SetFood(settings.GetPreparationFood(roundNumber, CountProduction(false), LostLastRound()));
    }

    private bool LostLastRound()
    {
        int winner = gameRules != null ? gameRules.LastRoundWinner : GameRules.Draw;
        return winner != GameRules.Draw && winner != playerId;
    }

    /// <summary>Production totale (argent ou nourriture) des bâtiments debout de l'équipe.</summary>
    private int CountProduction(bool moneyProduction)
    {
        int total = 0;
        for (int i = 0; i < Combattant.All.Count; i++)
        {
            if (!(Combattant.All[i] is BaseBuilding building) || building.TeamId != team || !building.IsAlive) continue;
            total += moneyProduction ? building.GetMoneyPerRound() : building.GetFoodPerRound();
        }
        return total;
    }
}
