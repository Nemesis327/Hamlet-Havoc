using UnityEngine;

public class Targetable : MonoBehaviour
{
    [SerializeField] private bool isBuilding;

    public bool IsBuilding()
    {
        return isBuilding;
    }

    /*  Version automatique pour quand j'aurai les fichiers manquants
    public bool IsBuilding()
    {
        return GetComponent<Transform>() != null; //Mettre le nom du Component au lieu de Transform (peut etre building)
    }*/
}