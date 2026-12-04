using System.Collections;
using UnityEngine;

public class ArrowEffectHandler : MonoBehaviour
{
    private UnitObject unit;
    private BuildingObject building;

    private void Awake()
    {
        unit = GetComponent<UnitObject>();
        building = GetComponent<BuildingObject>();
        // Un bâtiment restauré ne garde pas ses effets (brûlure en cours).
        if (building != null) building.Restored += _ => StopAllCoroutines();
    }

    public void ApplyEffect(ArrowEffectType effectType)
    {
        switch (effectType)
        {
            case ArrowEffectType.Poison:
                if (unit != null)
                {
                    Debug.Log(unit.GetName() + " est empoisonné !");
                    StartCoroutine(DamageOverTime(5f));
                }
                break;

            case ArrowEffectType.Burn:
                Debug.Log(
                    (unit != null ? unit.GetName() : building.GetName())
                    + " est en feu !"
                );

                StartCoroutine(DamageOverTime(5f));
                break;

            case ArrowEffectType.Paralysis:
                if (unit != null)
                {
                    StartCoroutine(Paralyze(unit, 5f));
                }
                break;
        }
    }

    private IEnumerator DamageOverTime(float duration)
    {
        float timer = 0f;

        while (timer < duration)
        {
            yield return new WaitForSeconds(1f);

            if (unit != null)
            {
                Debug.Log(unit.GetName() + " subit 10 dégâts de l'effet.");
                unit.TakeDamage(10);
            }
            else if (building != null)
            {
                Debug.Log(building.GetName() + " subit 10 dégâts de l'effet.");
                building.TakeDamage(10);
            }

            timer += 1f;
        }
    }

    private IEnumerator Paralyze(UnitObject target, float duration)
    {
        Debug.Log(target.GetName() + " est paralysé !");

        target.AddMoveSpeedMultiplier(0.5f);
        target.AddAtkSpeedMultiplier(2f);

        yield return new WaitForSeconds(duration);

        target.RemoveMoveSpeedMultiplier(0.5f);
        target.RemoveAtkSpeedMultiplier(2f);

        Debug.Log(target.GetName() + " n'est plus paralysé.");
    }
}