using UnityEngine;
using UnityEngine.Events;

public class Money : MonoBehaviour
{
    // Phase 1
    [SerializeField] private int buildingMoney;

    public int getBuildingMoney() { return buildingMoney; }
    public void setBuildingMoney(int money) {
        buildingMoney = (money >= 0) ? money :
            buildingMoney;
    }

    public void GainBuildingMoney(int money) {
        buildingMoney += (money > 0) ? money : 0;
    }
    /// <summary>Dépense de l'or. Ignoré si le montant est négatif ou supérieur au solde.</summary>
    public void LoseBuildingMoney(int money) {
        if (money <= 0 || money > buildingMoney) return;
        buildingMoney -= money;
    }


    //Phase 2
    [SerializeField] private int unitMoney;

    public int getUnitMoney() { return unitMoney; }
    public void setUnitMoney(int money) {
        unitMoney = (money >= 0) ? money : unitMoney;
    }

    public void GainUnitMoney(int money) {
        unitMoney += (money > 0) ? money : 0;
    }
    /// <summary>Dépense de l'élixir. Ignoré si le montant est négatif ou supérieur au solde.</summary>
    public void LoseUnitMoney(int money) {
        if (money <= 0 || money > unitMoney) return;
        unitMoney -= money;
    }
}
