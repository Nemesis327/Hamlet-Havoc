using UnityEngine;
public class Node
{
    public int x;
    public int y;
    public int buildingOccupants;
    public int restrictedOccupants;

    public bool isOccupied => buildingOccupants > 0 || restrictedOccupants > 0;

    public Node(int gridX, int gridY)
    {
        x = gridX;
        y = gridY;
        buildingOccupants = 0;
        restrictedOccupants = 0;
    }
}
