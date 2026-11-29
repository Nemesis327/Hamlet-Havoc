using UnityEngine;

public class GameTimers : MonoBehaviour
{
    private GameRules gameRules;
    [SerializeField] private float timer;
    [SerializeField] private float phase1Duration;
    [SerializeField] private float phase2Duration;

    private void Start()
    {
        gameRules = GetComponent<GameRules>();
    }
    private void Update()
    {
        if (gameRules.isPlaying())
        {
            if (gameRules.getPhase() == 1)
            {
                if (timer < phase1Duration)
                    timer += Time.deltaTime;
                else
                {
                    gameRules.NextPhase();
                    timer = 0;
                }
            }
            else if (gameRules.getPhase() == 2)
            {
                if (timer < phase2Duration)
                    timer += Time.deltaTime;
                else
                {
                    int winner = Random.Range(1, 3);

                    Debug.Log("Winner is P" + winner);

                    gameRules.NextRound(winner);
                    timer = 0;
                }
            }
            else
                Debug.LogError("Phase is n°" + gameRules.getPhase() + " which is not possible");
        }
    }
}
