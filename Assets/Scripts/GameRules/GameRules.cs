using UnityEngine;

public class GameRules : MonoBehaviour
{
    // Phase 1 : création du village
    // Phase 2 : attaque du village

    [Header("Game Settings")]
    [SerializeField] private int phase;
    [SerializeField] private int round;
    [SerializeField] private int maxRounds;
    [SerializeField] private int maxPhases;
    [Header("Info")]
    [SerializeField] private int winsP1;
    [SerializeField] private int winsP2;
    private bool playing;

    private void Start()
    {
        playing = true;
    }

    //Getters
    public int getPhase() { return phase; }
    public int getRound() { return round; }
    public int getMaxRounds() { return maxRounds; }
    public bool isPlaying() { return playing; }
    //Setters
    public void setMaxRounds(int maxRounds) {
        this.maxRounds = maxRounds;

        round = 0;
        winsP1 = 0;
        winsP2 = 0;
    }

    public void NextPhase() { phase++; }
    public void NextRound(int winner)
    {
        if (winner == 1)
            P1Wins();
        else if (winner == 2)
            P2Wins();
        else
            Debug.LogError("Winner is P" + winner + " who does not exist");

        if (CheckWinner() == -1)
        {
            round++;
            phase = 1;
        }
        else
            EndGame(CheckWinner());
    }
    private int CheckWinner()
    {
        if (winsP1 > maxRounds / 2)
        {
            playing = false;
            return 1;
        }
        else if (winsP2 > maxRounds / 2)
        {
            playing = false;
            return 2;
        }
        else
            return -1;
    }
    private void EndGame(int winner)
    {
        Debug.Log("Player" + winner + " has won!");
        // TO DO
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
