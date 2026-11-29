using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UnitObjectUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private TextMeshProUGUI statsText;
    [SerializeField] private Button buyButton;
    [SerializeField] private Image unitImage;

    private UnitObject unit;

    public void Setup(UnitObject unit)
    {
        this.unit = unit;

        unitImage.sprite = unit.GetSprite();

        nameText.text = unit.GetName() + " (" + unit.GetPrice() + ")";

        statsText.text =
            "HP : " + unit.GetHpMax() +
            "\nATK On Building : " + unit.GetAtkOnBuilding() +
            "\nATK On Enemy : " + unit.GetAtkOnEnemy() +
            "\nAttack speed : " + unit.GetAtkSpeed() +
            "\nDPS On Enemy : " + unit.GetDpsOnEnemy().ToString("F1") +
            "\nDPS On Building : " + unit.GetDpsOnBuilding().ToString("F1") +
            "\nSpeed : " + unit.GetMoveSpeed() +
            "\nRange : " + unit.GetRange();
    }
}