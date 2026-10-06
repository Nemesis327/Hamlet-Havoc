using UnityEngine;

public class GridSurvole : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private Grid grid;
    [SerializeField] private Inputs inputs;

    private Vector3Int previousCellPos;

    private void Update()
    {
        if (inputs == null || grid == null) return;

        Vector2 mouseWorldPos = inputs.getMousePos();

        Vector3Int currentCellPos = grid.WorldToCell(mouseWorldPos);

        if (currentCellPos != previousCellPos)
        {
            transform.position = grid.GetCellCenterWorld(currentCellPos);
            previousCellPos = currentCellPos;
        }
    }
}