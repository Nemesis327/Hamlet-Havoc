using UnityEngine;

public class Money : MonoBehaviour
{
    [SerializeField] private int money;

    public int getMoney() { return money; }
    public void setMoney(int money) { this.money = money; }

    public void GainMoney(int money) { this.money += money; }
    public void LoseMoney(int money) { this.money -= money; }
}
