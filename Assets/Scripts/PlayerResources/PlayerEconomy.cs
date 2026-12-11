using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Applique les règles de <see cref="EconomySettings"/> aux ressources (<see cref="Money"/>) d'un joueur
/// au fil des tours d'une partie 1v1 :
/// - début de partie : argent de départ, pas de nourriture, armée vide ;
/// - nouvelle manche : dotation d'argent + banques + bonus du perdant ;
/// - son tour de préparation : ration de nourriture + fermes + bonus du perdant ;
/// - la nourriture n'existe que pendant sa préparation (le reste est perdu) ;
/// - après son attaque (et en fin de manche) : les troupes non placées sont perdues ;
/// - manche rejouée (après une égalité) : ni dotation ni bonus, l'argent restant est gardé ;
///   le joueur reçoit la même nourriture qu'à la manche nulle, plus celle des fermes achetées depuis ;
/// - un producteur détruit ne verse qu'une partie de sa production la fois suivante.
/// La production compte les bâtiments du village du joueur (même caché), sinon ceux de son équipe.
/// </summary>
[RequireComponent(typeof(Money))]
public class PlayerEconomy : MonoBehaviour
{
    [Tooltip("Numéro du joueur (1 ou 2).")]
    [SerializeField, Min(1)] private int playerId = 1;
    [Tooltip("Équipe dont les bâtiments produisent pour ce joueur (utilisée sans village).")]
    [SerializeField, Min(0)] private int team = 1;
    [SerializeField] private EconomySettings settings = new EconomySettings();

    private Money money;
    private UnitInventory army;
    private GameRules gameRules;
    private Transform villageRoot;
    private int rationRound = 1;
    private int lastRulesRound;
    private int lastFoodGiven;
    private bool attackedThisTurn;
    /// <summary>Capacité des fermes quand la dernière ration a été donnée.</summary>
    private int farmCapacityAtLastRation;

    public EconomySettings Settings => settings;
    public int PlayerId => playerId;
    /// <summary>Numéro de la ration de nourriture (n'augmente pas quand une manche est rejouée).</summary>
    public int RoundNumber => rationRound;
    /// <summary>Nourriture reçue à la dernière préparation.</summary>
    public int LastFoodGiven => lastFoodGiven;

    private void Awake()
    {
        money = GetComponent<Money>();
        army = GetComponent<UnitInventory>();
    }

    private void OnDestroy() => Unbind();

    /// <summary>Numéro du joueur et équipe de ses bâtiments.</summary>
    public void Configure(int newPlayerId, int newTeam)
    {
        playerId = Mathf.Max(1, newPlayerId);
        team = Mathf.Max(0, newTeam);
    }

    /// <summary>Village dont les bâtiments produisent pour ce joueur (comptés même s'il est caché).</summary>
    public void SetVillageRoot(Transform root) => villageRoot = root;

    /// <summary>Noms des bâtiments de troupe du joueur : chacun débloque sa troupe au recrutement.</summary>
    public HashSet<string> TrainingBuildings => TrainingBuilding.OwnedNames(villageRoot, team);

    /// <summary>Vrai si le joueur possède le bâtiment de troupe de cette unité (ou si elle n'en demande pas).</summary>
    public bool IsUnlocked(UnitObject unit) => unit != null && unit.IsUnlockedBy(TrainingBuildings);

    /// <summary>Branche l'économie sur les règles de la partie et donne les ressources de départ.</summary>
    public void Bind(GameRules rules)
    {
        if (money == null) money = GetComponent<Money>();
        if (army == null) army = GetComponent<UnitInventory>();
        Unbind();

        gameRules = rules;
        ResetResources();

        if (gameRules == null)
        {
            Debug.LogError("PlayerEconomy : GameRules introuvable.", this);
            return;
        }

        gameRules.GameStarted += ResetResources;
        gameRules.TurnStarted += HandleTurnStarted;
        gameRules.RoundEnded += HandleRoundEnded;
    }

    private void Unbind()
    {
        if (gameRules == null) return;
        gameRules.GameStarted -= ResetResources;
        gameRules.TurnStarted -= HandleTurnStarted;
        gameRules.RoundEnded -= HandleRoundEnded;
        gameRules = null;
    }

    private void ResetResources()
    {
        rationRound = 1;
        lastFoodGiven = 0;
        farmCapacityAtLastRation = 0;
        attackedThisTurn = false;
        lastRulesRound = gameRules != null ? Mathf.Max(1, gameRules.getRound()) : 1;
        money.setBuildingMoney(settings.startingMoney);
        money.SetFood(0);
        EmptyArmy();
    }

    private void HandleTurnStarted(int phase, int player)
    {
        // Les troupes non placées sont perdues une fois son attaque terminée.
        if (attackedThisTurn)
        {
            attackedThisTurn = false;
            EmptyArmy();
        }

        // Nouvelle manche (une seule fois, au premier tour).
        if (gameRules.getRound() != lastRulesRound)
        {
            lastRulesRound = gameRules.getRound();
            if (!gameRules.IsReplay)
            {
                rationRound++;
                money.GainBuildingMoney(settings.GetRoundMoney(CountProduction(true), LostLastRound()));
            }
        }

        bool myPreparation = phase == GameRules.PreparationPhase && player == playerId;
        if (myPreparation) GiveFoodRation();
        else money.SetFood(0); // la nourriture non dépensée est perdue

        if (phase == GameRules.AttackPhase && player == playerId) attackedThisTurn = true;
    }

    private void HandleRoundEnded(int winner)
    {
        attackedThisTurn = false;
        money.SetFood(0);
        EmptyArmy();
    }

    private void EmptyArmy()
    {
        if (army == null) army = GetComponent<UnitInventory>();
        if (army != null) army.EmptyUnits();
    }

    private void GiveFoodRation()
    {
        int farmCapacity = FarmCapacity();
        if (!gameRules.IsReplay || lastFoodGiven <= 0)
            lastFoodGiven = settings.GetPreparationFood(rationRound, CountProduction(false), LostLastRound());
        else
            // Manche rejouée : même nourriture qu'à la manche nulle, plus celle des fermes achetées depuis.
            lastFoodGiven += Mathf.Max(0, farmCapacity - farmCapacityAtLastRation);
        farmCapacityAtLastRation = farmCapacity;
        money.SetFood(lastFoodGiven);
    }

    private bool LostLastRound()
    {
        int winner = gameRules != null ? gameRules.LastRoundWinner : GameRules.Draw;
        return winner != GameRules.Draw && winner != playerId;
    }

    /// <summary>
    /// Production totale (argent ou nourriture) des producteurs du joueur.
    /// Un producteur détruit à la manche précédente fait un versement réduit.
    /// </summary>
    private int CountProduction(bool moneyProduction)
    {
        int total = 0;
        if (villageRoot != null)
        {
            foreach (BaseBuilding building in villageRoot.GetComponentsInChildren<BaseBuilding>(true))
                total += Produce(building, moneyProduction);
            return total;
        }

        for (int i = 0; i < Combattant.All.Count; i++)
            if (Combattant.All[i] is BaseBuilding building && building.TeamId == team)
                total += Produce(building, moneyProduction);
        return total;
    }

    private int Produce(BaseBuilding building, bool moneyProduction)
    {
        if (building == null || !building.IsAlive) return 0;
        int production = moneyProduction ? building.GetMoneyPerRound() : building.GetFoodPerRound();
        if (production <= 0) return 0;
        return building.ConsumeReducedPayment() ? settings.GetReducedProduction(production) : production;
    }

    /// <summary>Nourriture que produiraient toutes les fermes du joueur, sans pénalité.</summary>
    private int FarmCapacity()
    {
        int total = 0;
        if (villageRoot != null)
        {
            foreach (BaseBuilding building in villageRoot.GetComponentsInChildren<BaseBuilding>(true))
                if (building.IsAlive) total += building.GetFoodPerRound();
            return total;
        }

        for (int i = 0; i < Combattant.All.Count; i++)
            if (Combattant.All[i] is BaseBuilding building && building.TeamId == team && building.IsAlive)
                total += building.GetFoodPerRound();
        return total;
    }
}
