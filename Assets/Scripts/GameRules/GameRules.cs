using System;
using UnityEngine;

/// <summary>
/// Règles d'une partie 1v1 en BO5, jouée au tour par tour sur la même machine.
/// Une manche = 6 tours. Le joueur A (qui commence, alterne à chaque manche) puis le joueur B :
///   0. Construction de A   1. Préparation de A
///   2. Construction de B   3. Préparation de B
///   4. Attaque de A sur le village de B
///   5. Attaque de B sur le village de A
/// Quand le joueur actif change, la partie attend que le joueur suivant confirme
/// (<see cref="IsAwaitingPlayer"/>) : le chrono est arrêté et le jeu caché.
/// Une manche nulle est rejouée (<see cref="IsReplay"/>).
/// </summary>
public class GameRules : MonoBehaviour
{
    public const int ConstructionPhase = 1;
    public const int PreparationPhase = 2;
    public const int AttackPhase = 3;

    /// <summary>Valeur de vainqueur d'une manche nulle.</summary>
    public const int Draw = 0;

    /// <summary>Nombre de tours dans une manche.</summary>
    public const int TurnsPerRound = 6;

    [Header("Game Settings")]
    [Tooltip("Format de la partie : 5 = BO5, il faut 3 manches gagnées.")]
    [SerializeField] private int maxRounds = 5;
    [Header("Info (lecture seule)")]
    [SerializeField] private int phase;
    [SerializeField] private int round;
    [SerializeField] private int activePlayer;
    [SerializeField] private int winsP1;
    [SerializeField] private int winsP2;
    private bool playing;
    private int startingPlayer = 1;
    private int turnIndex;
    private bool awaitingPlayer;

    /// <summary>Déclenché au début de la partie (après la remise à zéro des scores).</summary>
    public event Action GameStarted;

    /// <summary>Déclenché à la fin de la partie, avec le numéro du vainqueur.</summary>
    public event Action<int> GameEnded;

    /// <summary>Déclenché au début de chaque tour, avec la phase du tour (même si elle ne change pas).</summary>
    public event Action<int> PhaseChanged;

    /// <summary>Déclenché au début de chaque tour, après <see cref="PhaseChanged"/> : (phase, joueur actif).</summary>
    public event Action<int, int> TurnStarted;

    /// <summary>Déclenché quand le joueur suivant a confirmé qu'il est devant l'écran.</summary>
    public event Action PlayerReady;

    /// <summary>Déclenché à la fin de chaque manche, avec son vainqueur (1, 2 ou <see cref="Draw"/>).</summary>
    public event Action<int> RoundEnded;

    /// <summary>Vainqueur de la dernière manche jouée (<see cref="Draw"/> avant la première).</summary>
    public int LastRoundWinner { get; private set; }

    /// <summary>Vainqueur de la partie (0 tant qu'elle n'est pas terminée).</summary>
    public int GameWinner { get; private set; }

    /// <summary>Vrai si la partie s'est terminée par un abandon.</summary>
    public bool EndedByForfeit { get; private set; }

    /// <summary>Joueur qui joue le tour en cours (0 avant le début de la partie).</summary>
    public int ActivePlayer => activePlayer;

    /// <summary>Joueur qui construit et attaque en premier dans la manche en cours.</summary>
    public int StartingPlayer => startingPlayer;

    /// <summary>Position du tour dans la manche (0 à 5).</summary>
    public int TurnIndex => turnIndex;

    /// <summary>Vrai tant que le joueur actif n'a pas confirmé qu'il est devant l'écran.</summary>
    public bool IsAwaitingPlayer => playing && awaitingPlayer;

    /// <summary>Vrai si la manche en cours rejoue une manche nulle.</summary>
    public bool IsReplay { get; private set; }

    /// <summary>Joueur dont le village est attaqué pendant l'attaque en cours (0 hors attaque).</summary>
    public int Defender => phase == AttackPhase ? Opponent(activePlayer) : 0;

    /// <summary>Vrai pendant la seconde attaque de la manche (la dernière).</summary>
    public bool IsLastTurnOfRound => turnIndex == TurnsPerRound - 1;

    /// <summary>Nombre de manches gagnées pour remporter la partie.</summary>
    public int WinsNeeded => maxRounds / 2 + 1;

    private void Start()
    {
        UpdateCombatState();
    }

    private void OnDestroy()
    {
        if (Application.isPlaying) CombatState.IsActive = true;
    }

    /// <summary>Le combat n'est actif que pendant une attaque commencée (joueur devant l'écran).</summary>
    private void UpdateCombatState()
    {
        // En EditMode (tests), on ne touche pas à l'état global.
        if (Application.isPlaying) CombatState.IsActive = playing && phase == AttackPhase && !awaitingPlayer;
    }

    /// <summary>Adversaire du joueur 1 ou 2.</summary>
    public static int Opponent(int player) => player == 1 ? 2 : player == 2 ? 1 : 0;

    /// <summary>Phase et joueur du tour <paramref name="index"/> d'une manche commencée par <paramref name="starter"/>.</summary>
    public static void GetTurn(int index, int starter, out int turnPhase, out int player)
    {
        int other = Opponent(starter);
        switch (index)
        {
            case 0: turnPhase = ConstructionPhase; player = starter; break;
            case 1: turnPhase = PreparationPhase; player = starter; break;
            case 2: turnPhase = ConstructionPhase; player = other; break;
            case 3: turnPhase = PreparationPhase; player = other; break;
            case 4: turnPhase = AttackPhase; player = starter; break;
            case 5: turnPhase = AttackPhase; player = other; break;
            default: turnPhase = 0; player = 0; break;
        }
    }

    /// <summary>Nom affichable d'une phase.</summary>
    public static string PhaseName(int phase)
    {
        switch (phase)
        {
            case ConstructionPhase: return "Construction";
            case PreparationPhase: return "Préparation des troupes";
            case AttackPhase: return "Attaque";
            default: return "—";
        }
    }

    //Getters
    public int getPhase() { return phase; }
    public int getRound() { return round; }
    public int getMaxRounds() { return maxRounds; }
    public bool isPlaying() { return playing; }
    public int GetWins(int player) { return player == 1 ? winsP1 : player == 2 ? winsP2 : 0; }

    //Setters
    /// <summary>Change le format (5 = BO5) et remet les scores à zéro.</summary>
    public void setMaxRounds(int maxRounds)
    {
        this.maxRounds = Mathf.Max(1, maxRounds);

        round = 0;
        winsP1 = 0;
        winsP2 = 0;
        GameWinner = 0;
        LastRoundWinner = Draw;
    }

    // ------------------------------------------------------------------
    // Déroulement
    // ------------------------------------------------------------------

    /// <summary>Commence une nouvelle partie : manche 1, le joueur 1 commence.</summary>
    public void StartGame()
    {
        setMaxRounds(maxRounds);
        EndedByForfeit = false;
        IsReplay = false;
        startingPlayer = 1;
        activePlayer = 0;
        round = 1;
        playing = true;
        GameStarted?.Invoke();
        BeginTurn(0);
    }

    /// <summary>Passe au tour suivant de la manche. Sans effet au dernier tour (la manche se termine par <see cref="NextRound"/>).</summary>
    public void NextTurn()
    {
        if (!playing || turnIndex >= TurnsPerRound - 1) return;
        BeginTurn(turnIndex + 1);
    }

    /// <summary>Le joueur actif est devant l'écran : le tour commence vraiment.</summary>
    public void ConfirmPlayerReady()
    {
        if (!playing || !awaitingPlayer) return;
        awaitingPlayer = false;
        UpdateCombatState();
        PlayerReady?.Invoke();
    }

    private void BeginTurn(int index)
    {
        int previousPlayer = activePlayer;
        turnIndex = index;
        GetTurn(index, startingPlayer, out phase, out activePlayer);
        // Écran de transition quand le joueur change (et au début de chaque manche).
        awaitingPlayer = index == 0 || activePlayer != previousPlayer;
        UpdateCombatState();
        PhaseChanged?.Invoke(phase);
        TurnStarted?.Invoke(phase, activePlayer);
    }

    /// <summary>Termine la manche. <paramref name="winner"/> vaut 1, 2 ou <see cref="Draw"/> (manche rejouée).</summary>
    public void NextRound(int winner)
    {
        if (GameWinner != 0) return;

        if (winner == 1)
            P1Wins();
        else if (winner == 2)
            P2Wins();
        else if (winner != Draw)
        {
            Debug.LogError("Winner is P" + winner + " who does not exist");
            return;
        }

        LastRoundWinner = winner;
        // Les villages retrouvent leur état d'origine avant la manche suivante.
        BuildingObject.RestoreAll();
        RoundEnded?.Invoke(winner);

        int gameWinner = CheckWinner();
        if (gameWinner != -1)
        {
            EndGame(gameWinner);
            return;
        }

        round++;
        IsReplay = winner == Draw;
        // Le joueur qui attaque en premier change à chaque manche (manche rejouée comprise).
        startingPlayer = startingPlayer == 1 ? 2 : 1;
        activePlayer = 0;
        if (playing) BeginTurn(0);
    }

    /// <summary>
    /// Partie en ligne : commence directement le tour que le serveur impose au joueur local (toujours le joueur 1
    /// ici), sans écran de transition. Manche, manche rejouée et victoires viennent aussi du serveur.
    /// </summary>
    public void BeginExternalTurn(int turnPhase, int roundNumber, bool replay, int winsPlayer1, int winsPlayer2)
    {
        playing = true;
        EndedByForfeit = false;
        GameWinner = 0;
        round = Mathf.Max(1, roundNumber);
        IsReplay = replay;
        winsP1 = winsPlayer1;
        winsP2 = winsPlayer2;
        startingPlayer = 1;
        activePlayer = 1;
        phase = turnPhase;
        turnIndex = turnPhase == AttackPhase ? 4 : turnPhase == PreparationPhase ? 1 : 0;
        awaitingPlayer = false;
        UpdateCombatState();
        PhaseChanged?.Invoke(phase);
        TurnStarted?.Invoke(phase, activePlayer);
    }

    /// <summary>Partie en ligne : manches gagnées annoncées par le serveur à la fin d'une manche.</summary>
    public void SetExternalWins(int winsPlayer1, int winsPlayer2)
    {
        winsP1 = winsPlayer1;
        winsP2 = winsPlayer2;
    }

    /// <summary>Partie en ligne : fin de partie décidée par le serveur (0 si le vainqueur n'est pas le joueur local ni son adversaire).</summary>
    public void EndExternalGame(int winner, bool forfeit)
    {
        if (!playing) return;
        EndedByForfeit = forfeit;
        EndGame(winner);
    }

    /// <summary>Le joueur <paramref name="player"/> abandonne : son adversaire gagne la partie.</summary>
    public void Forfeit(int player)
    {
        if (!playing || Opponent(player) == 0) return;
        EndedByForfeit = true;
        EndGame(Opponent(player));
    }

    private int CheckWinner()
    {
        if (winsP1 >= WinsNeeded)
            return 1;
        if (winsP2 >= WinsNeeded)
            return 2;
        return -1;
    }

    private void EndGame(int winner)
    {
        playing = false;
        awaitingPlayer = false;
        GameWinner = winner;
        UpdateCombatState();
        Debug.Log("Le joueur " + winner + " remporte la partie.");
        GameEnded?.Invoke(winner);
    }

    // Win Round
    public void P1Wins()
    {
        winsP1++;
    }
    public void P2Wins()
    {
        winsP2++;
    }
}
