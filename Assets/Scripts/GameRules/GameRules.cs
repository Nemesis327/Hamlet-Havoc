using System;
using UnityEngine;

public class GameRules : MonoBehaviour
{
    public const int ConstructionPhase = 1;
    public const int PreparationPhase = 2;
    public const int AttackPhase = 3;

    /// <summary>Valeur de vainqueur d'une manche nulle.</summary>
    public const int Draw = 0;

    [Header("Game Settings")]
    [SerializeField] private int phase;
    [SerializeField] private int round;
    [Tooltip("Format de la partie : 5 = BO5, il faut 3 manches gagnées.")]
    [SerializeField] private int maxRounds = 5;
    [SerializeField] private int maxPhases;
    [Header("Info")]
    [SerializeField] private int winsP1;
    [SerializeField] private int winsP2;
    private bool playing;

    /// <summary>Déclenché à la fin de la partie, avec le numéro du vainqueur.</summary>
    public event Action<int> GameEnded;

    /// <summary>Déclenché à chaque changement de phase, avec la nouvelle phase.</summary>
    public event Action<int> PhaseChanged;

    /// <summary>Déclenché à la fin de chaque manche, avec son vainqueur (1, 2 ou <see cref="Draw"/>).</summary>
    public event Action<int> RoundEnded;

    /// <summary>Vainqueur de la dernière manche jouée (<see cref="Draw"/> avant la première).</summary>
    public int LastRoundWinner { get; private set; }

    /// <summary>Vainqueur de la partie (0 tant qu'elle n'est pas terminée).</summary>
    public int GameWinner { get; private set; }

    private void Start()
    {
        playing = true;
        UpdateCombatState();
    }

    private void OnDestroy()
    {
        if (Application.isPlaying) CombatState.IsActive = true;
    }

    /// <summary>Le combat n'est actif que pendant l'attaque d'une partie en cours.</summary>
    private void UpdateCombatState()
    {
        // En EditMode (tests), on ne touche pas à l'état global.
        if (Application.isPlaying) CombatState.IsActive = playing && phase == AttackPhase;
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
    public void setMaxRounds(int maxRounds) {
        this.maxRounds = maxRounds;

        round = 0;
        winsP1 = 0;
        winsP2 = 0;
        GameWinner = 0;
        LastRoundWinner = Draw;
    }

    public void NextPhase()
    {
        phase++;
        UpdateCombatState();
        PhaseChanged?.Invoke(phase);
    }

    /// <summary>Termine la manche. <paramref name="winner"/> vaut 1, 2 ou <see cref="Draw"/>.</summary>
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
        if (gameWinner == -1)
        {
            round++;
            phase = ConstructionPhase;
            UpdateCombatState();
            PhaseChanged?.Invoke(phase);
        }
        else
            EndGame(gameWinner);
    }
    private int CheckWinner()
    {
        if (winsP1 > maxRounds / 2)
            return 1;
        if (winsP2 > maxRounds / 2)
            return 2;
        return -1;
    }
    private void EndGame(int winner)
    {
        playing = false;
        GameWinner = winner;
        UpdateCombatState();
        Debug.Log("Player" + winner + " has won!");
        GameEnded?.Invoke(winner);
    }

    // Win Round
    public void P1Wins() {
        Debug.Log("P1 Wins");
        winsP1++;
    }
    public void P2Wins()
    {
        Debug.Log("P2 Wins");
        winsP2++;
    }
}
