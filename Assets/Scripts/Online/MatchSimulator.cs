using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Calculs du serveur pour une partie en ligne, faits dans la vraie scène du jeu, avec son code et ses prefabs :
/// vérifier un village et une armée, puis rejouer les deux attaques d'une manche à partir des poses reçues.
/// Le combat passe par une vraie partie locale (<see cref="MatchController"/>, <see cref="GameRules"/>,
/// <see cref="GameTimers"/>) poussée jusqu'aux tours d'attaque : le score et le vainqueur sont ceux du jeu local.
/// Une simulation avance par pas fixe (<see cref="Step"/>) avec une graine : même entrée, même résultat.
/// La scène doit être rechargée avant chaque vérification de village et chaque manche (<see cref="ReloadScene"/>).
/// </summary>
public class MatchSimulator
{
    public const int MaxBuildings = 200;
    public const int MaxUnits = 200;
    /// <summary>Pas de temps de la simulation : 30 images par seconde de jeu.</summary>
    public const float Step = 1f / 30f;

    private MatchController match;
    private GameRules rules;
    private GameTimers timers;
    private PlacementSystem placement;
    private UnitPlacementSystem deploy;
    private GridManager grid;
    private readonly Dictionary<string, BuildingObject> buildings = new Dictionary<string, BuildingObject>();
    private readonly Dictionary<string, UnitObject> units = new Dictionary<string, UnitObject>();

    public EconomySettings Settings { get; private set; }

    /// <summary>Recharge la scène : tous les bâtiments, troupes et états globaux du combat repartent de zéro.</summary>
    public static IEnumerator ReloadScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        AsyncOperation load = scene.buildIndex >= 0 ? SceneManager.LoadSceneAsync(scene.buildIndex) : SceneManager.LoadSceneAsync(scene.name);
        yield return load;
        // Deux images : les systèmes trouvent leurs références dans leur Start (comme MatchController).
        yield return null;
        yield return null;
    }

    /// <summary>Simulateur branché sur la scène chargée (null s'il manque un système).</summary>
    public static MatchSimulator Find()
    {
        MatchSimulator simulator = new MatchSimulator
        {
            match = UnityEngine.Object.FindAnyObjectByType<MatchController>(),
            placement = UnityEngine.Object.FindAnyObjectByType<PlacementSystem>(),
            deploy = UnityEngine.Object.FindAnyObjectByType<UnitPlacementSystem>(),
            grid = GridManager.Instance
        };
        SelectionBar bar = UnityEngine.Object.FindAnyObjectByType<SelectionBar>();
        if (simulator.match == null || simulator.placement == null || simulator.deploy == null || simulator.grid == null || bar == null)
        {
            Debug.LogError("MatchSimulator : MatchController, PlacementSystem, UnitPlacementSystem, GridManager ou SelectionBar introuvable.");
            return null;
        }

        simulator.match.Initialize();
        simulator.rules = simulator.match.Rules;
        simulator.timers = simulator.match.Timers;
        simulator.Settings = simulator.match.GetPlayer(1).Economy.Settings;
        foreach (BuildingObject prefab in bar.BuildingPrefabs)
            if (prefab != null) simulator.buildings[VillageSerializer.CleanName(prefab.name)] = prefab;
        if (simulator.placement.CentralBuildingPrefab != null)
            simulator.buildings[VillageSerializer.CleanName(simulator.placement.CentralBuildingPrefab.name)] = simulator.placement.CentralBuildingPrefab;
        foreach (UnitObject prefab in bar.UnitPrefabs)
            if (prefab != null) simulator.units[VillageSerializer.CleanName(prefab.name)] = prefab;
        return simulator;
    }

    public BuildingObject Building(string name) =>
        name != null && buildings.TryGetValue(VillageSerializer.CleanName(name), out BuildingObject prefab) ? prefab : null;

    public UnitObject Unit(string name) =>
        name != null && units.TryGetValue(VillageSerializer.CleanName(name), out UnitObject prefab) ? prefab : null;

    public MatchController Match => match;
    public GridManager Grid => grid;

    /// <summary>
    /// Client en ligne : remplace le village d'un joueur par celui reçu du serveur (ou un préréglage), sans le payer.
    /// Le village est affiché et le placement passe à ce joueur : le tour suivant les remet en place.
    /// </summary>
    public void LoadVillage(int player, VillageData data)
    {
        MatchController.Player owner = match.GetPlayer(player);
        match.ShowVillage(player);
        placement.SetActivePlayer(owner.Money, player, owner.Village.transform);
        Fill(player, data);
        if (owner.Village.FindCentral() == null) placement.EnsureCentralBuilding();
    }

    // ------------------------------------------------------------------
    // Village
    // ------------------------------------------------------------------

    /// <summary>
    /// Vérifie le village envoyé à la fin de la construction : bâtiments connus, posables (terrain, chevauchement,
    /// exclusion), limites par joueur, une seule Maison (ajoutée au centre si elle manque), coût couvert par l'argent.
    /// Calcule aussi la nourriture de la phase armée. Scène fraîchement rechargée.
    /// </summary>
    public ResultatVillage Village(DemandeVillage request)
    {
        VillageData wanted = request.nouveau ?? new VillageData();
        VillageBuildingData[] entries = wanted.buildings ?? new VillageBuildingData[0];
        if (entries.Length > MaxBuildings) return RefuseVillage("Trop de bâtiments (" + MaxBuildings + " au plus).");

        StartLocalMatch();
        PlayerVillage village = match.GetPlayer(1).Village;
        Clear(village);

        Dictionary<string, int> counts = new Dictionary<string, int>();
        int centrals = 0;
        foreach (VillageBuildingData entry in entries)
        {
            if (entry == null) continue;
            BuildingObject prefab = Building(entry.prefabName);
            if (prefab == null) return RefuseVillage("Bâtiment inconnu : « " + entry.prefabName + " ».");
            if (!entry.hasCell) return RefuseVillage("Case manquante pour « " + entry.prefabName + " ».");

            string type = VillageSerializer.CleanName(prefab.name);
            counts.TryGetValue(type, out int count);
            counts[type] = ++count;
            if (prefab.GetMaxCount() > 0 && count > prefab.GetMaxCount())
                return RefuseVillage("Limite atteinte : " + prefab.GetMaxCount() + " « " + type + " » au plus.");
            if (prefab.IsCentral() && ++centrals > 1) return RefuseVillage("Un seul bâtiment principal par village.");

            if (placement.PlaceForFree(prefab, new Vector3Int(entry.cell.x, entry.cell.y, 0)) == null)
                return RefuseVillage("« " + type + " » ne peut pas être posé en (" + entry.cell.x + ", " + entry.cell.y + ").");
        }
        if (centrals == 0) placement.EnsureCentralBuilding();

        ResultatVillage result = new ResultatVillage
        {
            village = VillageSerializer.Capture(village.GetBuildings(), grid)
        };
        result.cout = OnlineRules.VillageCost(request.ancien, result.village, Building);
        if (result.cout > request.argent)
            return RefuseVillage("Pas assez d'argent : " + result.cout + " pour " + request.argent + ".");

        result.nourriture = OnlineRules.Food(request.ration ?? new EtatRation(), OnlineRules.Producers(result.village, Building),
            Settings, out result.capaciteFermes, out result.reduits);
        result.ok = true;
        return result;
    }

    private static ResultatVillage RefuseVillage(string reason) => new ResultatVillage { ok = false, raison = reason };

    // ------------------------------------------------------------------
    // Armée
    // ------------------------------------------------------------------

    /// <summary>Vérifie l'armée achetée : unités connues, débloquées par les bâtiments de troupe du village, coût couvert par la nourriture.</summary>
    public ResultatArmee Army(DemandeArmee request)
    {
        string[] names = request.unites ?? new string[0];
        if (names.Length > MaxUnits) return new ResultatArmee { ok = false, raison = "Trop de troupes (" + MaxUnits + " au plus)." };

        var trainingBuildings = new HashSet<string>();
        if (request.village != null && request.village.buildings != null)
            foreach (VillageBuildingData entry in request.village.buildings)
                if (entry != null && Building(entry.prefabName) is TrainingBuilding training) trainingBuildings.Add(training.GetName());

        int cost = 0;
        foreach (string name in names)
        {
            UnitObject prefab = Unit(name);
            if (prefab == null) return new ResultatArmee { ok = false, raison = "Unité inconnue : « " + name + " »." };
            if (!prefab.IsUnlockedBy(trainingBuildings))
                return new ResultatArmee { ok = false, raison = "« " + VillageSerializer.CleanName(prefab.name) + " » nécessite le bâtiment « " + prefab.RequiredBuilding + " »." };
            cost += prefab.GetPrice();
        }
        if (cost > request.nourriture)
            return new ResultatArmee { ok = false, raison = "Pas assez de nourriture : " + cost + " pour " + request.nourriture + "." };
        return new ResultatArmee { ok = true, cout = cost };
    }

    // ------------------------------------------------------------------
    // Manche
    // ------------------------------------------------------------------

    /// <summary>
    /// Rejoue la manche : le joueur 1 attaque le village du joueur 2, puis l'inverse (tours 4 et 5 du jeu local).
    /// Chaque troupe apparaît à l'instant de sa pose ; à <see cref="DemandeManche.dureePoses"/>, les troupes restantes
    /// sont posées par <see cref="OnlineDeploy"/>. Remplit <paramref name="result"/>. Scène fraîchement rechargée.
    /// N'imbrique aucune coroutine : une exception remonte donc jusqu'à l'appelant.
    /// </summary>
    public IEnumerator Round(DemandeManche request, ResultatManche result)
    {
        if (request.joueurs == null || request.joueurs.Length != 2) throw new ArgumentException("Il faut deux joueurs.");
        foreach (JoueurManche player in request.joueurs)
            if (player == null) throw new ArgumentException("Joueur manquant.");

        Dictionary<string, int>[] destroyed = { new Dictionary<string, int>(), new Dictionary<string, int>() };
        Action<BuildingObject> countProducer = building =>
        {
            if (!(building is BaseBuilding producer) || (producer.GetMoneyPerRound() <= 0 && producer.GetFoodPerRound() <= 0)) return;
            if (building.TeamId != 1 && building.TeamId != 2) return;
            Dictionary<string, int> counts = destroyed[building.TeamId - 1];
            string type = VillageSerializer.CleanName(building.name);
            counts.TryGetValue(type, out int n);
            counts[type] = n + 1;
        };

        timers.SetPhaseDurations(60f, 30f, Mathf.Max(1f, request.dureeAttaque));
        BuildingObject.BuildingKilled += countProducer;
        try
        {
            StartLocalMatch();                                   // tour 0 : construction du joueur 1
            Fill(1, request.joueurs[0].village);
            NextTurn();                                          // tour 1 : préparation du joueur 1
            Arm(1, request.joueurs[0].armee);
            NextTurn();                                          // tour 2 : construction du joueur 2
            Fill(2, request.joueurs[1].village);
            NextTurn();                                          // tour 3 : préparation du joueur 2
            Arm(2, request.joueurs[1].armee);

            UnityEngine.Random.InitState(request.graine);
            Time.captureDeltaTime = Step;
            int maxFrames = Mathf.CeilToInt((request.dureeAttaque + 5f) / Step);

            for (int attacker = 1; attacker <= 2; attacker++)
            {
                if (attacker == 1) NextTurn();                   // tour 4 ; le tour 5 suit la fin de la 1re attaque
                Ready();
                if (rules.getPhase() != GameRules.AttackPhase || rules.ActivePlayer != attacker)
                    throw new InvalidOperationException("Tour d'attaque du joueur " + attacker + " introuvable.");

                UnitInventory army = match.GetPlayer(attacker).Army;
                List<Pose> poses = Sorted(request.joueurs[attacker - 1].poses);
                int next = 0;
                bool autoDeployed = false;
                int frames = 0;
                while (rules.getRound() == 1 && rules.getPhase() == GameRules.AttackPhase && rules.ActivePlayer == attacker)
                {
                    if (frames++ > maxFrames) throw new InvalidOperationException("L'attaque du joueur " + attacker + " ne se termine pas.");
                    float elapsed = timers.Elapsed;
                    while (next < poses.Count && poses[next].t <= elapsed) Spawn(attacker, army, poses[next++]);
                    if (!autoDeployed && elapsed >= request.dureePoses)
                    {
                        while (next < poses.Count) Spawn(attacker, army, poses[next++]);
                        AutoDeploy(attacker, army, request.graine);
                        autoDeployed = true;
                    }
                    yield return null;
                }
            }
        }
        finally
        {
            BuildingObject.BuildingKilled -= countProducer;
            Time.captureDeltaTime = 0f;
        }

        RoundScore score = timers.LastRoundScore;
        if (score == null || rules.getRound() == 1 && rules.isPlaying())
            throw new InvalidOperationException("La manche ne s'est pas terminée.");

        int winner = rules.LastRoundWinner;
        result.vainqueur = winner;
        result.attaques = new ResultatAttaque[2];
        result.economie = new EconomieJoueur[2];
        for (int player = 1; player <= 2; player++)
        {
            result.attaques[player - 1] = new ResultatAttaque
            {
                badges = score.GetBadges(player),
                pourcent = score.GetPercent(player),
                detruits = score.GetScore(player),
                total = score.GetTotal(player),
                maison = score.DestroyedCentral(player),
                instant = score.GetDestructionTime(player)
            };

            JoueurManche data = request.joueurs[player - 1];
            bool lost = winner != GameRules.Draw && winner != player;
            EconomieJoueur economy = new EconomieJoueur();
            economy.argentGagne = OnlineRules.NextRoundMoney(data.village, data.reduits, destroyed[player - 1],
                winner == GameRules.Draw, lost, Building, Settings, out economy.reduits);
            result.economie[player - 1] = economy;
        }
    }

    // ------------------------------------------------------------------
    // Partie locale sous-jacente
    // ------------------------------------------------------------------

    /// <summary>Nouvelle partie locale, premier tour (construction du joueur 1) commencé.</summary>
    private void StartLocalMatch()
    {
        match.StartMatch();
        Ready();
    }

    private void Ready()
    {
        if (rules.IsAwaitingPlayer) rules.ConfirmPlayerReady();
    }

    private void NextTurn()
    {
        rules.NextTurn();
        Ready();
    }

    /// <summary>Retire tous les bâtiments d'un village (dont la Maison posée au début de la partie).</summary>
    private void Clear(PlayerVillage village)
    {
        foreach (BuildingObject building in village.GetBuildings())
        {
            placement.DestroyBuilding(building.gameObject);
            building.gameObject.SetActive(false); // sort tout de suite du registre des combattants
            // Détaché du village : Destroy n'agit qu'à la fin de l'image, et le village le compterait encore
            // (EnsureCentralBuilding retrouverait l'ancienne Maison, Capture l'enregistrerait).
            building.transform.SetParent(null, false);
            UnityEngine.Object.Destroy(building.gameObject);
        }
    }

    /// <summary>Remplace le village du joueur actif par un village déjà vérifié.</summary>
    private void Fill(int player, VillageData data)
    {
        PlayerVillage village = match.GetPlayer(player).Village;
        Clear(village);
        if (data == null || data.buildings == null) return;
        foreach (VillageBuildingData entry in data.buildings)
        {
            BuildingObject prefab = entry != null ? Building(entry.prefabName) : null;
            if (prefab == null || placement.PlaceForFree(prefab, new Vector3Int(entry.cell.x, entry.cell.y, 0)) == null)
                Debug.LogWarning("MatchSimulator : bâtiment ignoré dans le village du joueur " + player + ".");
        }
    }

    /// <summary>Armée du joueur, dans l'ordre reçu (cet ordre décide aussi de la pose automatique).</summary>
    private void Arm(int player, string[] names)
    {
        UnitInventory army = match.GetPlayer(player).Army;
        army.EmptyUnits();
        if (names == null) return;
        foreach (string name in names)
        {
            UnitObject prefab = Unit(name);
            if (prefab != null) army.AddUnitInInventory(prefab);
        }
    }

    private static List<Pose> Sorted(Pose[] poses)
    {
        List<Pose> list = new List<Pose>();
        if (poses != null)
            foreach (Pose pose in poses)
                if (pose != null && !float.IsNaN(pose.t) && !float.IsInfinity(pose.x) && !float.IsInfinity(pose.y)) list.Add(pose);
        // Tri stable : deux poses au même instant gardent l'ordre de réception.
        List<Pose> sorted = new List<Pose>(list);
        sorted.Sort((a, b) => a.t != b.t ? a.t.CompareTo(b.t) : list.IndexOf(a).CompareTo(list.IndexOf(b)));
        return sorted;
    }

    /// <summary>Pose une troupe comme le joueur (zone interdite et armée vérifiées) ; une pose invalide est ignorée.</summary>
    private void Spawn(int player, UnitInventory army, Pose pose)
    {
        UnitObject prefab = Unit(pose.unite);
        if (prefab == null || army.CountOf(prefab) <= 0) return;
        Vector3 position = new Vector3(pose.x, pose.y, 0f);
        if (deploy.CheckDeployCell(grid.Grid.WorldToCell(position)) != UnitPlacementSystem.DeployResult.Valid) return;
        Place(player, army, prefab, position);
    }

    private void AutoDeploy(int player, UnitInventory army, int seed) =>
        PlaceRemaining(player, army, OnlineDeploy.SeedFor(seed, player));

    /// <summary>
    /// Pose au hasard les troupes restantes de <paramref name="army"/> pour l'équipe <paramref name="team"/>
    /// (tirage <paramref name="drawSeed"/>). Le client en ligne fait le même tirage que le simulateur.
    /// </summary>
    public void PlaceRemaining(int team, UnitInventory army, int drawSeed)
    {
        List<UnitObject> left = new List<UnitObject>();
        foreach (UnitObject unit in army.getUnits())
            if (unit != null) left.Add(unit);
        List<Vector3> positions = OnlineDeploy.RandomPositions(deploy, grid, left.Count, drawSeed);
        for (int i = 0; i < positions.Count; i++) Place(team, army, left[i], positions[i]);
    }

    /// <summary>Même pose que <see cref="UnitPlacementSystem"/> : retirée de l'armée, équipe du joueur.</summary>
    private static void Place(int player, UnitInventory army, UnitObject prefab, Vector3 position)
    {
        army.RemoveUnitFromInventory(prefab);
        UnitObject unit = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
        unit.name = prefab.name;
        unit.SetTeamId(player);
    }
}
