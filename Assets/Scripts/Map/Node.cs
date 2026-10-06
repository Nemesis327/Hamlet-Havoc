using UnityEngine;
public class Node
{
    public int x;
    public int y;
    public bool isOccupied;

    public Node(int gridX, int gridY)
    {
        x = gridX;
        y = gridY;
        isOccupied = false;
    }
}