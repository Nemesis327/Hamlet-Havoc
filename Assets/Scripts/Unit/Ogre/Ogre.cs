using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ogre : n'attaque que les bâtiments, à coups de masse.
/// Quand sa cible est encerclée, le calcul de trajet lui désigne le rempart à percer
/// (<c>HybridPathfinder.FindBuildingRoute</c>, par <c>FindBuildingTarget</c>) : arrivé devant, il charge
/// son coup sans bouger pendant <see cref="ChargeDuration"/> secondes, puis abat le rempart d'un seul coup,
/// quels que soient ses PV. Il recalcule ensuite sa route et recommence tant qu'un rempart le sépare de sa cible.
/// La charge est perdue s'il meurt ou si le rempart tombe avant ; le givre la ralentit, le Médecin l'accélère.
/// </summary>
public class Ogre : UnitObject
{
    [Header("Brise-rempart")]
    [Tooltip("Durée de la charge avant d'abattre un rempart, en secondes (à cadence normale).")]
    [SerializeField, Min(0.1f)] private float chargeDuration = 2f;

    private WallBuilding chargedWall;
    private float chargeTime;

    /// <summary>Vrai pendant la charge devant un rempart.</summary>
    public override bool IsCharging => chargedWall != null;

    /// <summary>Rempart en train d'être chargé (null sinon).</summary>
    public WallBuilding ChargedWall => chargedWall;

    public float ChargeDuration => chargeDuration;

    public void SetChargeDuration(float seconds)
    {
        if (seconds > 0f) chargeDuration = seconds;
    }

    public override void Behaviour()
    {
        if (chargedWall != null)
        {
            UpdateCharge();
            return;
        }

        // Rempart désigné et déjà à portée : la charge commence sans attendre la cadence d'attaque.
        if (Target is WallBuilding wall && IsValidTarget(wall) && IsInRange(wall))
        {
            StartCharge(wall);
            return;
        }

        base.Behaviour();
    }

    protected override void Attack(Combattant attackTarget)
    {
        if (attackTarget == null || !attackTarget.IsAlive)
            return;

        if (attackTarget is WallBuilding wall)
        {
            StartCharge(wall);
            return;
        }

        if (!attackTarget.IsBuilding)
            return;

        attackTarget.TakeDamage(GetAtkOnBuilding());
    }

    private void StartCharge(WallBuilding wall)
    {
        chargedWall = wall;
        chargeTime = 0f;
    }

    private void UpdateCharge()
    {
        if (chargedWall == null || !chargedWall.IsAlive)
        {
            CancelCharge();
            return;
        }

        // Ralenti par le givre, accéléré par le Médecin de peste, comme la cadence d'attaque.
        chargeTime += Time.deltaTime / Mathf.Max(0.01f, AttackDelayMultiplier);
        if (chargeTime < chargeDuration)
            return;

        WallBuilding wall = chargedWall;
        CancelCharge();
        wall.TakeDamage(wall.CurrentHealth + wall.Armor);
        RaiseAttacked();
    }

    private void CancelCharge()
    {
        chargedWall = null;
        chargeTime = 0f;
    }

    protected override void Die()
    {
        CancelCharge();
        base.Die();
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.WallBreaker, "Abat un rempart d'un coup chargé", InfoLine.Seconds(chargeDuration)));
        passives.Add(InfoLine.Passive(InfoIcon.WallBreaker, "Perce les remparts jusqu'à sa cible"));
        base.FillPassives(passives);
    }
}
