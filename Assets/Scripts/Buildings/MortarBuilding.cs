using UnityEngine;

/// <summary>
/// Mortier mystique : défense lente qui tire en cloche une orbe arcanique. L'orbe blesse toutes les unités
/// ennemies dans <see cref="splashRadius"/> autour du point d'impact.
/// Angle mort : il ne vise jamais une unité à moins de <see cref="minRange"/> cases ; une troupe collée
/// au mortier ne peut être touchée que par les éclaboussures d'un tir sur une autre troupe.
/// Valeurs d'équilibrage dans <c>BalanceTool</c>.
/// </summary>
public class MortarBuilding : DefenseBuilding
{
    [Header("Mortier")]
    [Tooltip("Angle mort : distance (en cases, jusqu'au bord de la cible) en dessous de laquelle le mortier ne tire pas.")]
    [SerializeField, Min(0f)] private float minRange = 2.5f;
    [Tooltip("Rayon des dégâts de zone autour du point d'impact.")]
    [SerializeField, Min(0.1f)] private float splashRadius = 1.5f;
    [Tooltip("Hauteur de la courbe du tir.")]
    [SerializeField, Min(0f)] private float shellArcHeight = 2.5f;
    [SerializeField] private Color shellColor = new Color(0.72f, 0.36f, 1f);
    [SerializeField] private Color impactColor = new Color(0.78f, 0.4f, 1f, 0.7f);

    protected override float MinRange => minRange;
    protected override float SplashRadius => splashRadius;

    public float GetMinRange() => minRange;
    public float GetSplashRadius() => splashRadius;
    public void SetMinRange(float value) { if (value >= 0f) minRange = value; }
    public void SetSplashRadius(float value) { if (value > 0f) splashRadius = value; }

    protected override void OnProjectileSpawned(Projectile projectile)
    {
        projectile.SetArcHeight(shellArcHeight);
        projectile.SetImpactColor(impactColor);
        foreach (SpriteRenderer spriteRenderer in projectile.GetComponentsInChildren<SpriteRenderer>())
            spriteRenderer.color = shellColor;
        // L'orbe par défaut est un petit disque : on la grossit un peu pour qu'elle se voie.
        projectile.transform.localScale = Vector3.one * 0.45f;
    }
}
