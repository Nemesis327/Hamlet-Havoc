using UnityEngine;

public class BaseBuilding : buildingObject
{
    private void Start()
    {
        Behaviour();
    }

    public override void Behaviour()
    {
        Debug.Log("Ceci est un " + base.GetName());
    }
}
