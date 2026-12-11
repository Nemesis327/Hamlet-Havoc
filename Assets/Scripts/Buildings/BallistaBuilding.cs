using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Baliste magique : très longue portée, tir lent. Son carreau (<see cref="PiercingBolt"/>) file en ligne droite
/// vers la troupe visée et continue sa course : il blesse toutes les troupes ennemies alignées sur son passage.
/// Valeurs d'équilibrage dans <c>BalanceTool</c>.
/// </summary>
public class BallistaBuilding : DefenseBuilding
{
    [Header("Baliste")]
    [Tooltip("Le carreau continue jusqu'à la portée plus cette distance.")]
    [SerializeField, Min(0f)] private float overshoot = 1.5f;
    [Tooltip("Demi-largeur du carreau : une troupe à cette distance de sa trajectoire est touchée.")]
    [SerializeField, Min(0.05f)] private float boltRadius = 0.45f;
    [Tooltip("Sprite du carreau, pointe vers la droite (un trait violet s'il est vide).")]
    [SerializeField] private Sprite boltSprite;
    [SerializeField] private Color boltColor = new Color(0.85f, 0.45f, 1f);

    public float GetBoltRadius() => boltRadius;
    public void SetBoltRadius(float value) { if (value > 0f) boltRadius = value; }
    public void SetBoltSprite(Sprite sprite) => boltSprite = sprite;

    /// <summary>Dernier carreau tiré (tests).</summary>
    public PiercingBolt LastBolt { get; private set; }

    protected override void Shoot(Vector2 origin, Combattant target)
    {
        LastBolt = PiercingBolt.Spawn(boltSprite, boltColor, origin, target.AimPoint, GetAttackRange() + overshoot,
            GetAttackDamage(), GetProjectileSpeed(), boltRadius, TeamId);
    }

    protected override void FillAttackPassives(List<InfoLine> passives)
    {
        passives.Add(InfoLine.Passive(InfoIcon.Target, "Le carreau transperce toutes les troupes alignées"));
    }
}
