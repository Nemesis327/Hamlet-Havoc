using System.Collections;
using UnityEngine;

/// <summary>Applique les effets des flèches (dégâts sur la durée, paralysie) sur un combattant.</summary>
public class ArrowEffectHandler : MonoBehaviour
{
    private const float EffectDuration = 5f;
    private const int DamagePerTick = 5;

    private Combatant combatant;
    private Coroutine damageRoutine;
    private Coroutine paralysisRoutine;

    private void Awake()
    {
        combatant = GetComponent<Combatant>();
    }

    public void ApplyEffect(ArrowEffectType effectType)
    {
        if (combatant == null) return;

        switch (effectType)
        {
            case ArrowEffectType.Poison:
            case ArrowEffectType.Burn:
                // Un nouvel effet relance la durée au lieu de se cumuler.
                if (damageRoutine != null) StopCoroutine(damageRoutine);
                damageRoutine = StartCoroutine(DamageOverTime(effectType == ArrowEffectType.Burn ? new Color(1f, 0.55f, 0.2f) : new Color(0.55f, 1f, 0.4f)));
                break;

            case ArrowEffectType.Paralysis:
                if (combatant is UnitObject unit && paralysisRoutine == null)
                    paralysisRoutine = StartCoroutine(Paralyze(unit));
                break;
        }
    }

    private IEnumerator DamageOverTime(Color tint)
    {
        SpriteRenderer spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        Color original = spriteRenderer != null ? spriteRenderer.color : Color.white;
        if (spriteRenderer != null) spriteRenderer.color = tint;

        for (float timer = 0f; timer < EffectDuration; timer += 1f)
        {
            yield return new WaitForSeconds(1f);
            if (combatant == null || !combatant.IsAlive) yield break;
            combatant.TakeDamage(DamagePerTick);
        }

        if (spriteRenderer != null) spriteRenderer.color = original;
        damageRoutine = null;
    }

    private IEnumerator Paralyze(UnitObject target)
    {
        // Ralenti de moitié, attaque deux fois plus lente.
        target.AddMoveSpeedMultiplier(0.5f);
        target.AddAtkSpeedMultiplier(2f);

        yield return new WaitForSeconds(EffectDuration);

        if (target != null)
        {
            target.RemoveMoveSpeedMultiplier(0.5f);
            target.RemoveAtkSpeedMultiplier(2f);
        }
        paralysisRoutine = null;
    }
}
