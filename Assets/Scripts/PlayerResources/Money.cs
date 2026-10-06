using UnityEngine;

public class Money : MonoBehaviour
{
    // Phase 1
    [SerializeField] private int buildingMoney;

    public int getBuildingMoney() { return buildingMoney; }
    public void setBuildingMoney(int money) { buildingMoney = money; }

    public void GainBuildingMoney(int money) { buildingMoney += money; }
    public void LoseBuildingMoney(int money) {
        buildingMoney -= (buildingMoney >= money) ? money : buildingMoney;
    }


    //Phase 2
    [SerializeField] private int unitMoney;

    public int getUnitMoney() { return unitMoney; }
    public void setUnitMoney(int money) { unitMoney = money; }

    public void GainUnitMoney(int money) { unitMoney += money; }
    public void LoseUnitMoney(int money) {
        unitMoney -= (unitMoney >= money) ? money : unitMoney;
    }
}
