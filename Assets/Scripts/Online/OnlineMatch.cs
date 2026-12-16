using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Partie en ligne vue du jeu : applique dans la scène ce que le serveur décide et lui envoie les choix du joueur.
/// - Le joueur local est toujours le joueur 1 de la scène, l'adversaire le joueur 2 ; le numéro donné par le serveur
///   (<see cref="Number"/>) ne sert qu'à lire ses tableaux et au tirage de la pose automatique.
/// - Chaque phase part de l'état envoyé par le serveur (village validé, argent, nourriture, armée) : rien n'est gardé
///   d'un message à l'autre, ce qui rend aussi la reconnexion simple.
/// - « Prêt », la fin du chrono ou la fin de l'attaque envoient le village, l'armée ou la fin d'attaque ; le joueur attend
///   ensuite l'adversaire (<see cref="Waiting"/>). Les deux attaques sont simultanées : chacun voit la sienne,
///   le résultat officiel est celui du simulateur du serveur (« manche_finie »).
/// Classe sans MonoBehaviour : <see cref="Update"/> est appelée chaque image par <see cref="OnlineScreens"/>.
/// </summary>
public class OnlineMatch : IDisposable
{
    public const string Construction = "construction";
    public const string Army = "armee";
    public const string Attack = "attaque";

    /// <summary>Envoi automatique un peu avant la fin du chrono (le serveur attend 2 s de plus).</summary>
    private const float SendBeforeEnd = 0.25f;

    private readonly MatchSimulator scene;
    private readonly Action<object> send;
    private readonly MatchController match;
    private readonly GameRules rules;
    private readonly GameTimers timers;
    private readonly UnitPlacementSystem deploy;
    private readonly MatchController.Player me;

    private float posesSeconds;
    private int seed;
    private bool autoDeployed;
    private bool endingFromServer;

    /// <summary>Numéro du joueur local pour le serveur (1 ou 2).</summary>
    public int Number { get; private set; }
    public string OpponentName { get; private set; }
    /// <summary>Phase en cours (<see cref="Construction"/>, <see cref="Army"/>, <see cref="Attack"/>), vide avant la première.</summary>
    public string Phase { get; private set; } = string.Empty;
    /// <summary>Le joueur a fini sa phase et attend l'adversaire.</summary>
    public bool Waiting { get; private set; }
    public bool Finished { get; private set; }
    /// <summary>Vainqueur vu du joueur local : 1 lui, 2 l'adversaire, 0 personne.</summary>
    public int Winner { get; private set; }
    public string EndReason { get; private set; }
    /// <summary>Partie classée (change le MMR) ou amicale.</summary>
    public bool Ranked { get; set; }
    /// <summary>Évolution du MMR du joueur local en fin de partie classée, null sinon.</summary>
    public EvolutionMmr RankChange { get; private set; }
    /// <summary>Village validé par le serveur au début de la phase (base du coût d'un préréglage).</summary>
    public VillageData ServerVillage { get; private set; } = new VillageData();
    public int ServerMoney { get; private set; }
    public int ServerFood { get; private set; }
    /// <summary>Résumé de chaque manche terminée, dans l'ordre.</summary>
    public List<string> Rounds { get; } = new List<string>();

    /// <summary>Annonce à afficher en bandeau (refus, adversaire prêt, résultat de manche…).</summary>
    public event Action<string> Notice;
    /// <summary>Changement de phase, d'attente ou fin de partie : l'interface se met à jour.</summary>
    public event Action Changed;

    public OnlineMatch(MatchSimulator scene, Action<object> send)
    {
        this.scene = scene;
        this.send = send;
        match = scene.Match;
        rules = match.Rules;
        timers = match.Timers;
        deploy = UnityEngine.Object.FindAnyObjectByType<UnitPlacementSystem>();
        me = match.GetPlayer(1);

        timers.ExternallyDriven = true;
        match.PauseFreezesTime = false;
        timers.PhaseEndRequested += EndPhase;
        rules.GameEnded += HandleGameEnded;
        if (deploy != null) deploy.UnitDeployed += HandleUnitDeployed;
    }

    public void Dispose()
    {
        timers.PhaseEndRequested -= EndPhase;
        rules.GameEnded -= HandleGameEnded;
        if (deploy != null) deploy.UnitDeployed -= HandleUnitDeployed;
        timers.ExternallyDriven = false;
        match.PauseFreezesTime = true;
    }

    /// <summary>Joueur de la scène correspondant à un numéro du serveur (0 reste 0).</summary>
    public int Local(int serverPlayer) => serverPlayer == 0 ? 0 : serverPlayer == Number ? 1 : 2;

    // ------------------------------------------------------------------ messages du serveur

    public void Handle(ServerMessage message)
    {
        if (message == null || Finished) return;
        switch (message.type)
        {
            case "partie_trouvee":
                Number = message.numero;
                OpponentName = message.adversaire != null ? message.adversaire.pseudo : "Adversaire";
                break;
            case "phase":
                BeginPhase(message);
                break;
            case "refus":
                Notice?.Invoke(message.phase == Construction
                    ? "Village refusé : " + message.raison + " Le village précédent est gardé."
                    : "Armée refusée : " + message.raison + " Pas de troupes pour cette manche.");
                break;
            case "adversaire_pret":
                Notice?.Invoke(OpponentName + " est prêt.");
                break;
            case "adversaire_deconnecte":
                Notice?.Invoke(OpponentName + " est déconnecté : il a " + Mathf.RoundToInt(message.secondes) + " s pour revenir.");
                break;
            case "adversaire_reconnecte":
                Notice?.Invoke(OpponentName + " est de retour.");
                break;
            case "manche_finie":
                EndRound(message);
                break;
            case "partie_finie":
                EndGame(message);
                break;
            case "erreur":
                Notice?.Invoke(message.message);
                break;
        }
    }

    private void BeginPhase(ServerMessage m)
    {
        if (!rules.isPlaying()) match.StartMatch();
        Phase = m.phase;
        Waiting = false;
        int winsMe = m.Wins(Number), winsOpponent = m.Wins(3 - Number);
        float seconds = Mathf.Max(1f, m.secondes);

        switch (m.phase)
        {
            case Construction:
                ServerVillage = m.village ?? new VillageData();
                ServerMoney = m.argent;
                scene.LoadVillage(1, ServerVillage);
                timers.SetPhaseDurations(seconds, 30f, 90f);
                rules.BeginExternalTurn(GameRules.ConstructionPhase, m.manche, m.rejouee, winsMe, winsOpponent);
                me.Money.setBuildingMoney(m.argent);
                break;

            case Army:
                ServerVillage = m.village ?? new VillageData();
                ServerMoney = m.argent;
                ServerFood = m.nourriture;
                scene.LoadVillage(1, ServerVillage);
                timers.SetPhaseDurations(60f, seconds, 90f);
                rules.BeginExternalTurn(GameRules.PreparationPhase, m.manche, m.rejouee, winsMe, winsOpponent);
                me.Money.setBuildingMoney(m.argent);
                me.Army.EmptyUnits();
                me.Money.SetFood(m.nourriture);
                break;

            case Attack:
                scene.LoadVillage(2, m.villageAdverse ?? new VillageData());
                timers.SetPhaseDurations(60f, 30f, seconds);
                rules.BeginExternalTurn(GameRules.AttackPhase, m.manche, m.rejouee, winsMe, winsOpponent);
                FillArmy(m.armee, m.poses);
                seed = m.graine;
                posesSeconds = m.secondesPoses;
                autoDeployed = false;
                break;
        }
        Changed?.Invoke();
    }

    /// <summary>Armée validée par le serveur, moins les troupes déjà posées (retour après une coupure).</summary>
    private void FillArmy(string[] army, Pose[] poses)
    {
        Dictionary<string, int> posed = new Dictionary<string, int>();
        if (poses != null)
            foreach (Pose pose in poses)
                if (pose != null && pose.unite != null)
                {
                    posed.TryGetValue(pose.unite, out int n);
                    posed[pose.unite] = n + 1;
                }

        me.Army.EmptyUnits();
        if (army == null) return;
        foreach (string name in army)
        {
            if (name != null && posed.TryGetValue(name, out int n) && n > 0) { posed[name] = n - 1; continue; }
            UnitObject prefab = scene.Unit(name);
            if (prefab != null) me.Army.AddUnitInInventory(prefab);
        }
    }

    private void EndRound(ServerMessage m)
    {
        int winner = Local(m.vainqueur);
        string title = "Manche " + m.manche + (m.rejouee ? " (rejouée)" : "") + " : "
                       + (winner == 0 ? "égalité, elle est rejouée" : winner == 1 ? "gagnée !" : "perdue");
        string details = "Vous " + Describe(m, Number) + " – " + OpponentName + " " + Describe(m, 3 - Number);
        Rounds.Add(title + " (" + details + ")");
        Notice?.Invoke(title + "\n" + details);

        // Résumé illustré de fin de partie (GameOverScreen) : le joueur local est le joueur 1.
        RoundScore score = new RoundScore();
        SetAttack(score, 1, m, Number);
        SetAttack(score, 2, m, 3 - Number);
        match.RecordRound(new MatchController.RoundRecord
        {
            Number = m.manche, Replay = m.rejouee, Winner = winner == 0 ? GameRules.Draw : winner, Score = score
        });
        rules.SetExternalWins(m.Wins(Number), m.Wins(3 - Number));
    }

    private static void SetAttack(RoundScore score, int local, ServerMessage m, int player)
    {
        if (m.attaques == null || player < 1 || player > m.attaques.Length || m.attaques[player - 1] == null) return;
        ResultatAttaque a = m.attaques[player - 1];
        score.SetAttack(local, a.detruits, a.total, a.maison, a.instant);
    }

    private static string Describe(ServerMessage m, int player)
    {
        if (m.attaques == null || player < 1 || player > m.attaques.Length || m.attaques[player - 1] == null) return "?";
        ResultatAttaque a = m.attaques[player - 1];
        return a.badges + (a.badges > 1 ? " badges (" : " badge (") + a.pourcent + " %)";
    }

    private void EndGame(ServerMessage m)
    {
        Finished = true;
        Waiting = false;
        Winner = Local(m.vainqueur);
        EndReason = m.raison;
        if (m.classement != null && !string.IsNullOrEmpty(m.classement.palier))
        {
            RankChange = m.classement;
            OnlineClient.UpdateRank(m.classement.nouveau, m.classement.palier);
        }
        UnitPlacementSystem.RemoveAllTroops();
        endingFromServer = true;
        rules.EndExternalGame(Winner, m.raison == "abandon" || m.raison == "deconnexion");
        endingFromServer = false;
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ choix du joueur

    /// <summary>Chaque image : envoi avant la fin du chrono, pose automatique des troupes restantes.</summary>
    public void Update()
    {
        if (Finished || Waiting || !timers.IsRunning) return;

        if (Phase == Attack)
        {
            if (!autoDeployed && timers.Elapsed >= posesSeconds) DeployRemaining();
            if (timers.RemainingTime <= 0f) EndPhase();
        }
        else if ((Phase == Construction || Phase == Army) && timers.RemainingTime <= SendBeforeEnd) EndPhase();
    }

    /// <summary>Temps des poses écoulé : les troupes restantes sont posées au hasard, comme sur le serveur.</summary>
    private void DeployRemaining()
    {
        autoDeployed = true;
        PlacementCoordinator.Clear();
        if (me.Army.getNumberOfUnitsInInventory() > 0)
        {
            scene.PlaceRemaining(1, me.Army, OnlineDeploy.SeedFor(seed, Number));
            Notice?.Invoke("Temps écoulé : les troupes restantes sont posées au hasard.");
        }
    }

    /// <summary>« Prêt », fin du chrono ou fin de l'attaque : le choix part au serveur, puis on attend l'adversaire.</summary>
    public void EndPhase()
    {
        if (Waiting || Finished) return;
        switch (Phase)
        {
            case Construction: send(new MessageVillage { village = CaptureVillage() }); break;
            case Army: send(new MessageArmee { unites = CaptureArmy() }); break;
            case Attack: send(new MessageSimple("fin_attaque")); break;
            default: return;
        }
        Waiting = true;
        PlacementCoordinator.Clear();
        Changed?.Invoke();
    }

    private void HandleUnitDeployed(UnitObject unit)
    {
        if (Phase != Attack || Waiting || autoDeployed || unit == null) return;
        Vector3 position = unit.transform.position;
        send(new MessagePose { unite = VillageSerializer.CleanName(unit.name), x = position.x, y = position.y });
    }

    /// <summary>Abandon depuis la pause : le serveur en est prévenu (sa réponse termine la partie).</summary>
    private void HandleGameEnded(int winner)
    {
        if (!endingFromServer && rules.EndedByForfeit && !Finished) send(new MessageSimple("abandon"));
    }

    public VillageData CaptureVillage() => VillageSerializer.Capture(me.Village.GetBuildings(), scene.Grid);

    public string[] CaptureArmy()
    {
        List<string> names = new List<string>();
        foreach (UnitObject unit in me.Army.getUnits())
            if (unit != null) names.Add(VillageSerializer.CleanName(unit.name));
        return names.ToArray();
    }

    // ------------------------------------------------------------------ préréglages

    /// <summary>
    /// Remplace le village par un préréglage, payé comme le serveur le comptera (<see cref="OnlineRules.VillageCost"/>).
    /// Renvoie null si c'est fait, sinon la raison du refus.
    /// </summary>
    public string LoadVillagePreset(VillageData preset)
    {
        if (Phase != Construction || Waiting || Finished) return "Les villages se chargent pendant la construction.";
        if (preset == null || preset.buildings == null || preset.buildings.Length == 0) return "Préréglage vide.";
        int cost = OnlineRules.VillageCost(ServerVillage, preset, scene.Building);
        if (cost > ServerMoney) return "Pas assez d'argent : ce village coûte " + cost + ", vous avez " + ServerMoney + ".";
        PlacementCoordinator.Clear();
        scene.LoadVillage(1, preset);
        me.Money.setBuildingMoney(ServerMoney - cost);
        return null;
    }

    /// <summary>Remplace l'armée par un préréglage, dans la limite de la nourriture et des arènes. Renvoie le nombre de troupes achetées.</summary>
    public int LoadArmyPreset(string[] preset)
    {
        if (Phase != Army || Waiting || Finished || preset == null) return 0;
        me.Army.EmptyUnits();
        me.Money.SetFood(ServerFood);
        int bought = 0;
        foreach (string name in preset)
        {
            UnitObject prefab = scene.Unit(name);
            if (prefab != null && me.Army.TryRecruit(prefab, me.Money)) bought++;
        }
        return bought;
    }
}
