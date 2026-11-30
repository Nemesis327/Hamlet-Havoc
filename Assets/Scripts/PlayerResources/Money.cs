using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// Ressources d'un joueur :
/// - l'argent sert à construire les bâtiments (phase 1) et se garde d'une manche à l'autre ;
/// - la nourriture sert à recruter les unités (phase 2) ; c'est une ration perdue si elle n'est pas utilisée.
/// </summary>
public class Money : MonoBehaviour
{
    // Phase 1 : argent
    [SerializeField] private int buildingMoney;

    public int getBuildingMoney() { return buildingMoney; }
    public void setBuildingMoney(int money) {
        buildingMoney = (money >= 0) ? money :
            buildingMoney;
    }

    public void GainBuildingMoney(int money) {
        buildingMoney += (money > 0) ? money : 0;
    }
    /// <summary>Dépense de l'argent. Ignoré si le montant est négatif ou supérieur au solde.</summary>
    public void LoseBuildingMoney(int money) {
        if (money <= 0 || money > buildingMoney) return;
        buildingMoney -= money;
    }


    // Phase 2 : nourriture
    [FormerlySerializedAs("unitMoney")]
    [SerializeField] private int food;

    public int GetFood() { return food; }
    public void SetFood(int value) {
        food = (value >= 0) ? value : food;
    }

    public void GainFood(int value) {
        food += (value > 0) ? value : 0;
    }
    /// <summary>Dépense de la nourriture. Ignoré si le montant est négatif ou supérieur au solde.</summary>
    public void LoseFood(int value) {
        if (value <= 0 || value > food) return;
        food -= value;
    }
}
