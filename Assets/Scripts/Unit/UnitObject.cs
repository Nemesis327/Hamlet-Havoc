using UnityEngine;

public abstract class UnitObject : MonoBehaviour
{
    [SerializeField] private string unitName;
    [SerializeField] private int unitHpMax;
    [SerializeField] private int unitHp;
    [SerializeField] private int unitAtkOnEnemy;
    [SerializeField] private int unitAtkOnBuilding;
    [SerializeField] private float unitAtkSpeed;
    [SerializeField] private int price;

    //Getters
    public string GetName(string name)
    {
        return unitName = name;
    }
    public int GetHp(int hp)
    {
        return unitHpMax = hp;
    }
    public int GetAtkOnEnemy(int atk)
    {
        return unitAtkOnEnemy = atk;
    }
    public int GetAtkOnBuilding(int atk)
    {
        return unitAtkOnBuilding = atk;
    }
    public float GetAtkSpeed(float atkSpeed)
    {
        return unitAtkSpeed = atkSpeed;
    }
    public float GetDpsOnEnemy()
    {
        return unitAtkOnEnemy / unitAtkSpeed;
    }
    public float GetDpsOnBuilding()
    {
        return unitAtkOnBuilding/ unitAtkSpeed;
    }
    public int GetPrice(int price)
    {
        return this.price = price;
    }

    //Héritage
    public abstract void Behaviour();   //Gère le comportement spécifique de l'unité
}