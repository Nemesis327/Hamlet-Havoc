using UnityEngine;

public abstract class UnitObject : MonoBehaviour
{
    [SerializeField] private string unitName;
    [SerializeField] private int unitHp;
    [SerializeField] private int unitAtk;
    [SerializeField] private float unitAtkSpeed;
    [SerializeField] private int price;

    //Getters
    public string GetName(string name)
    {
        return unitName = name;
    }
    public int GetHp(int hp)
    {
        return unitHp = hp;
    }
    public int GetAtk(int atk)
    {
        return unitAtk = atk;
    }
    public float GetAtkSpeed(float atkSpeed)
    {
        return unitAtkSpeed = atkSpeed;
    }
    public float GetDps()
    {
        return unitAtk / unitAtkSpeed;
    }
    public int GetPrice(int price)
    {
        return this.price = price;
    }

    //Héritage
    public abstract void Behaviour();   //Gère le comportement spécifique de l'unité
}