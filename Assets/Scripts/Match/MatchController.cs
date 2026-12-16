using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Partie 1v1 locale au tour par tour sur la même machine.
/// - Chaque joueur a son argent, son armée (<see cref="Money"/>, <see cref="UnitInventory"/>, <see cref="PlayerEconomy"/>)
///   et son village (<see cref="PlayerVillage"/>) ; les deux villages partagent le terrain, un seul est affiché.
/// - À chaque tour : le village du joueur actif est affiché en construction / préparation,
///   celui du défenseur pendant l'attaque ; les troupes du tour précédent sont retirées.
/// - Gère aussi le menu, l'écran de transition entre les joueurs, la pause, l'abandon et la remise à zéro
///   (rechargement de la scène). L'interface (MatchScreens, PhaseHud) lit son état.
/// À placer sur l'objet qui porte <see cref="GameRules"/> et <see cref="GameTimers"/>.
/// </summary>
public class MatchController : MonoBehaviour
{
    public enum State { Menu, Handover, Playing, GameOver }

    /// <summary>Tout ce qui appartient à un joueur.</summary>
    public class Player
    {
        public int Id;
        public Money Money;
        public UnitInventory Army;
        public PlayerEconomy Economy;
        public PlayerVillage Village;
    }

    /// <summary>Une manche terminée, pour le résumé de fin de partie.</summary>
    public class RoundRecord
    {
        public int Number;
        public bool Replay;
        /// <summary>1, 2 ou <see cref="GameRules.Draw"/>.</summary>
        public int Winner;
        public RoundScore Score;
    }

    [Header("Références (trouvées automatiquement si vides)")]
    [SerializeField] private GameRules gameRules;
    [SerializeField] private GameTimers gameTimers;
    [SerializeField] private PlacementSystem placementSystem;
    [SerializeField] private UnitPlacementSystem unitPlacementSystem;

    [Header("Démarrage")]
    [Tooltip("Affiche le menu principal au lancement (sinon la partie commence tout de suite).")]
    [SerializeField] private bool showMenuOnStart = true;

    /// <summary>Mis à vrai par « Rejouer » : après le rechargement de la scène, la partie commence sans menu.</summary>
    private static bool startImmediately;

    private readonly Player[] players = new Player[3]; // indices 1 et 2
    private readonly List<string> roundHistory = new List<string>();
    private readonly List<RoundRecord> rounds = new List<RoundRecord>();
    private GridManager gridManager;
    private Camera mainCamera;
    private Vector3 cameraHome;
    private float cameraHomeSize;
    private bool initialized;

    /// <summary>Déclenché à chaque changement d'état (menu, transition, jeu, fin, pause).</summary>
    public event Action StateChanged;

    /// <summary>Déclenché juste avant la préparation d'une nouvelle partie (le décor du menu se retire).</summary>
    public event Action MatchStarting;

    public State CurrentState { get; private set; } = State.Menu;
    /// <summary>Faux en ligne : la pause n'arrête pas le jeu (le serveur, lui, continue).</summary>
    public bool PauseFreezesTime { get; set; } = true;
    public bool IsPaused { get; private set; }
    public GameRules Rules => gameRules;
    public GameTimers Timers => gameTimers;
    /// <summary>Joueur dont le village est affiché (0 si aucun).</summary>
    public int ViewedPlayer { get; private set; }
    /// <summary>Résumé de chaque manche jouée, dans l'ordre.</summary>
    public IReadOnlyList<string> RoundHistory => roundHistory;
    /// <summary>Détail de chaque manche terminée, dans l'ordre (un abandon n'en ajoute pas).</summary>
    public IReadOnlyList<RoundRecord> Rounds => rounds;

    public Player GetPlayer(int id) => id == 1 || id == 2 ? players[id] : null;

    // ------------------------------------------------------------------
    // Initialisation
    // ------------------------------------------------------------------

    private void Awake() => Initialize();

    /// <summary>Crée les deux joueurs et leurs villages (appelé au besoin, par exemple dans les tests).</summary>
    public void Initialize()
    {
        if (initialized) return;
        initialized = true;

        if (gameRules == null) gameRules = GetComponent<GameRules>();
        if (gameRules == null)
        {
            GameObject rulesObject = GameObject.FindGameObjectWithTag("GameRules");
            gameRules = rulesObject != null ? rulesObject.GetComponent<GameRules>() : FindAnyObjectByType<GameRules>();
        }
        if (gameTimers == null && gameRules != null) gameTimers = gameRules.GetComponent<GameTimers>();
        if (placementSystem == null) placementSystem = FindAnyObjectByType<PlacementSystem>();
        if (unitPlacementSystem == null) unitPlacementSystem = FindAnyObjectByType<UnitPlacementSystem>();
        gridManager = GridManager.Instance != null ? GridManager.Instance : FindAnyObjectByType<GridManager>();

        if (gameRules == null)
        {
            Debug.LogError("MatchController : GameRules introuvable.", this);
            enabled = false;
            return;
        }

        CreatePlayers();
        gameRules.TurnStarted += HandleTurnStarted;
        gameRules.PlayerReady += HandlePlayerReady;
        gameRules.RoundEnded += HandleRoundEnded;
        gameRules.GameEnded += HandleGameEnded;
    }

    /// <summary>Le joueur 1 reprend le ResourcesManager de la scène, le joueur 2 en reçoit une copie.</summary>
    private void CreatePlayers()
    {
        GameObject resourcesObject = GameObject.FindGameObjectWithTag("ResourcesManager");
        Money firstMoney = resourcesObject != null ? resourcesObject.GetComponent<Money>() : null;
        GameObject first = firstMoney != null ? firstMoney.gameObject : new GameObject("Joueur 1", typeof(Money));

        GameObject second = Instantiate(first);
        second.name = "Ressources Joueur 2";
        second.tag = "Untagged";

        players[1] = SetUpPlayer(1, first);
        players[2] = SetUpPlayer(2, second);
    }

    private Player SetUpPlayer(int id, GameObject resources)
    {
        // GetComponent puis AddComponent (pas de « ?? » : les objets Unity détruits ne sont pas null en C#).
        UnitInventory army = resources.GetComponent<UnitInventory>();
        if (army == null) army = resources.AddComponent<UnitInventory>();
        PlayerEconomy economy = resources.GetComponent<PlayerEconomy>();
        if (economy == null) economy = resources.AddComponent<PlayerEconomy>();

        Player player = new Player
        {
            Id = id,
            Money = resources.GetComponent<Money>(),
            Army = army,
            Economy = economy,
            Village = PlayerVillage.Create(id)
        };
        player.Economy.Configure(id, id);
        player.Economy.SetVillageRoot(player.Village.transform);
        player.Economy.Bind(gameRules);
        return player;
    }

    private IEnumerator Start()
    {
        Time.timeScale = 1f;
        PlacementCoordinator.Clear();
        mainCamera = Camera.main;
        if (mainCamera != null)
        {
            cameraHome = mainCamera.transform.position;
            cameraHomeSize = mainCamera.orthographicSize;
        }

        ShowVillage(1);
        SetState(State.Menu);

        // Une frame d'attente : les systèmes de placement trouvent leurs références dans leur Start.
        yield return null;
        if (startImmediately || !showMenuOnStart)
        {
            startImmediately = false;
            StartMatch();
        }
    }

    private void OnDestroy()
    {
        if (gameRules != null)
        {
            gameRules.TurnStarted -= HandleTurnStarted;
            gameRules.PlayerReady -= HandlePlayerReady;
            gameRules.RoundEnded -= HandleRoundEnded;
            gameRules.GameEnded -= HandleGameEnded;
        }
        if (Application.isPlaying) Time.timeScale = 1f;
        PlacementCoordinator.InputLocked = false;
        TrapBuilding.HiddenTeam = 0;
    }

    private void Update()
    {
        PlacementCoordinator.InputLocked = CurrentState != State.Playing || IsPaused;
    }

    // ------------------------------------------------------------------
    // Actions de l'interface
    // ------------------------------------------------------------------

    /// <summary>Lance une nouvelle partie : villages vides avec leur Maison, manche 1.</summary>
    public void StartMatch()
    {
        Initialize();
        if (gameRules == null) return;

        MatchStarting?.Invoke();
        SetPaused(false);
        roundHistory.Clear();
        rounds.Clear();
        UnitPlacementSystem.RemoveAllTroops();
        RemoveStrayBuildings();

        // Chaque joueur reçoit sa Maison au centre de son village.
        for (int id = 1; id <= 2; id++)
        {
            ShowVillage(id);
            if (placementSystem != null)
            {
                placementSystem.SetActivePlayer(players[id].Money, id, players[id].Village.transform);
                placementSystem.EnsureCentralBuilding();
            }
        }

        gameRules.StartGame();
    }

    /// <summary>Le joueur suivant est devant l'écran : son tour commence.</summary>
    public void ConfirmHandover()
    {
        if (CurrentState == State.Handover && !IsPaused) gameRules.ConfirmPlayerReady();
    }

    /// <summary>Met en pause ou reprend (chrono, unités et projectiles sont figés).</summary>
    public void SetPaused(bool paused)
    {
        bool canPause = CurrentState == State.Playing || CurrentState == State.Handover;
        paused = paused && canPause;
        if (IsPaused == paused) return;
        IsPaused = paused;
        Time.timeScale = paused && PauseFreezesTime ? 0f : 1f;
        StateChanged?.Invoke();
    }

    /// <summary>Le joueur actif abandonne : son adversaire remporte la partie.</summary>
    public void Forfeit()
    {
        if (gameRules == null || !gameRules.isPlaying()) return;
        int loser = gameRules.ActivePlayer;
        SetPaused(false);
        gameRules.Forfeit(loser);
    }

    /// <summary>Remise à zéro complète puis nouvelle partie.</summary>
    public void Rematch()
    {
        startImmediately = true;
        ReloadScene();
    }

    /// <summary>Remise à zéro complète et retour au menu principal.</summary>
    public void ReturnToMenu()
    {
        startImmediately = false;
        ReloadScene();
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static void ReloadScene()
    {
        Time.timeScale = 1f;
        PlacementCoordinator.Clear();
        Scene scene = SceneManager.GetActiveScene();
        if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
        else SceneManager.LoadScene(scene.name);
    }

    // ------------------------------------------------------------------
    // Tours
    // ------------------------------------------------------------------

    private void HandleTurnStarted(int phase, int player)
    {
        PlacementCoordinator.Clear();
        UnitPlacementSystem.RemoveAllTroops();

        // Construction / préparation : son village. Attaque : celui du défenseur, bombes cachées.
        bool attack = phase == GameRules.AttackPhase;
        TrapBuilding.HiddenTeam = attack ? GameRules.Opponent(player) : 0;
        ShowVillage(attack ? GameRules.Opponent(player) : player);

        Player active = players[player];
        if (placementSystem != null) placementSystem.SetActivePlayer(active.Money, player, active.Village.transform);
        if (unitPlacementSystem != null) unitPlacementSystem.SetActivePlayer(active.Army, player);
        ResetCamera();

        SetState(gameRules.IsAwaitingPlayer ? State.Handover : State.Playing);
    }

    private void HandlePlayerReady() => SetState(State.Playing);

    private void HandleRoundEnded(int winner)
    {
        UnitPlacementSystem.RemoveAllTroops();
        players[1].Village.RestoreAll();
        players[2].Village.RestoreAll();

        RoundScore score = gameTimers != null && gameTimers.LastRoundScore != null ? gameTimers.LastRoundScore : new RoundScore();
        roundHistory.Add(DescribeRound(gameRules.getRound(), gameRules.IsReplay, winner, score));
        rounds.Add(new RoundRecord
        {
            Number = gameRules.getRound(),
            Replay = gameRules.IsReplay,
            Winner = winner,
            Score = score.Clone()
        });
    }

    /// <summary>Partie en ligne : manche terminée par le serveur, ajoutée au résumé de fin de partie.</summary>
    public void RecordRound(RoundRecord record)
    {
        if (record != null) rounds.Add(record);
    }

    private void HandleGameEnded(int winner)
    {
        UnitPlacementSystem.RemoveAllTroops();
        SetPaused(false);
        TrapBuilding.HiddenTeam = 0;
        if (gameRules.EndedByForfeit)
            roundHistory.Add("Abandon du joueur " + GameRules.Opponent(winner) + ".");
        SetState(State.GameOver);
    }

    /// <summary>Résumé lisible d'une manche terminée.</summary>
    public static string DescribeRound(int round, bool replay, int winner, RoundScore score)
    {
        string title = "Manche " + round + (replay ? " (rejouée)" : "") + " : ";
        string details = "J1 " + DescribeAttack(score, 1) + " – J2 " + DescribeAttack(score, 2);

        if (winner == GameRules.Draw)
            return title + "égalité (" + details + "), manche rejouée.";

        if (score.DecidedBySpeed)
        {
            string times = "(" + Seconds(score.GetDestructionTime(winner)) + " contre "
                           + Seconds(score.GetDestructionTime(GameRules.Opponent(winner))) + ")";
            string reason = score.DestroyedEverything(winner)
                ? "3 badges chacun, tout détruit plus vite " + times
                : "mêmes badges et même pourcentage (" + details + "), plus rapide " + times;
            return title + "victoire du joueur " + winner + " — " + reason + ".";
        }

        return title + "victoire du joueur " + winner + " — " + details + ".";
    }

    /// <summary>« 2 badges (75 %) ».</summary>
    private static string DescribeAttack(RoundScore score, int player)
    {
        int badges = score.GetBadges(player);
        return badges + (badges > 1 ? " badges (" : " badge (") + score.GetPercent(player) + " %)";
    }

    private static string Seconds(float seconds) => seconds.ToString("0.0") + " s";

    // ------------------------------------------------------------------
    // Affichage
    // ------------------------------------------------------------------

    /// <summary>Affiche le village d'un joueur et cache l'autre.</summary>
    public void ShowVillage(int id)
    {
        if (GetPlayer(id) == null) return;
        players[GameRules.Opponent(id)].Village.Hide(gridManager);
        players[id].Village.Show(gridManager);
        ViewedPlayer = id;
    }

    private void ResetCamera()
    {
        if (mainCamera == null) return;
        mainCamera.transform.position = cameraHome;
        if (mainCamera.orthographic) mainCamera.orthographicSize = cameraHomeSize;
    }

    private void SetState(State state)
    {
        CurrentState = state;
        PlacementCoordinator.InputLocked = state != State.Playing || IsPaused;
        StateChanged?.Invoke();
    }

    /// <summary>Supprime les bâtiments posés à la main dans la scène, qui n'appartiennent à aucun village.</summary>
    private void RemoveStrayBuildings()
    {
        foreach (BuildingObject building in FindObjectsByType<BuildingObject>())
        {
            if (building.GetComponentInParent<PlayerVillage>(true) != null) continue;
            if (gridManager != null) gridManager.UnregisterBuilding(building);
            building.gameObject.SetActive(false);
            Destroy(building.gameObject);
        }
    }
}
