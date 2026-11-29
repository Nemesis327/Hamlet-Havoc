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
    public void LoseBuildingMoney(int money) {
        buildingMoney -= (buildingMoney >= money &&
            money > 0) ? money : buildingMoney;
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
    public void LoseUnitMoney(int money) {
        unitMoney -= (unitMoney >= money &&
            money > 0) ? money : unitMoney;
    }
}
