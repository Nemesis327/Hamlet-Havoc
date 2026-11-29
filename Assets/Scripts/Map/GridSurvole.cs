using UnityEngine;

public class GridSurvole : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private Grid grid;
    private GridManager gridManager;
    private Inputs inputs;
    [Header("Couleurs")]
    [SerializeField] private Color available;
    [SerializeField] private Color unavailable;

    private Vector3Int previousCellPos;

    private void Start()
    {
        inputs =
            GameObject.FindGameObjectWithTag("InputManager").GetComponent<Inputs>();
        gridManager =
            GameObject.FindGameObjectWithTag("GameManager").GetComponent<GridManager>();
    }

    private void Update()
    {
        if (inputs == null || grid == null) return;

        Vector2 mouseWorldPos = inputs.getMousePos();

        Vector3Int currentCellPos = grid.WorldToCell(mouseWorldPos);

        if (currentCellPos != previousCellPos)
        {
            transform.position = grid.GetCellCenterWorld(currentCellPos);
            previousCellPos = currentCellPos;

            if (gridManager.IsCellFree(
                currentCellPos.x, currentCellPos.y
            ))
                GetComponent<SpriteRenderer>().color = available;
            else
                GetComponent<SpriteRenderer>().color = unavailable;
        }
    }
}