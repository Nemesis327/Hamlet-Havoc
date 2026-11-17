using UnityEngine;

public class BaseBuilding : BuildingObject
{
    private void Awake()
    {
        Behaviour();
    }

    public override void Behaviour()
    {
        Debug.Log("Ceci est un " + base.GetName());
    }
}
