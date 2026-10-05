using UnityEngine;

public abstract class UnitObject : MonoBehaviour
{
    [SerializeField] private int unitHpMax;
    [SerializeField] private int unitHp;
    [SerializeField] private int unitAtkOnEnemy;
    [SerializeField] private int unitAtkOnBuilding;
    [SerializeField] private float unitAtkSpeed;
    [SerializeField] private int price;

    //Getters
    public int GetHpMax()
    {
        return unitHpMax;
    }
    public int GetHp()
    {
        return unitHp;
    }
    public int GetAtkOnEnemy()
    {
        return unitAtkOnEnemy;
    }
    public int GetAtkOnBuilding()
    {
        return unitAtkOnBuilding;
    }
    public float GetAtkSpeed()
    {
        return unitAtkSpeed;
    }
    public float GetDpsOnEnemy()
    {
        return unitAtkOnEnemy / unitAtkSpeed;
    }
    public float GetDpsOnBuilding()
    {
        return unitAtkOnBuilding/ unitAtkSpeed;
    }
    public int GetPrice()
    {
        return price;
    }

    //Héritage
    public abstract void Behaviour();   //Gère le comportement spécifique de l'unité
}