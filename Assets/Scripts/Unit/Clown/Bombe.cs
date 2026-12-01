using UnityEngine;

/// <summary>
/// Bombe du clown : projectile tournant qui explose en zone.
/// </summary>
public class Bombe : Projectile
{
    private const float SpinSpeed = 720f;

    [SerializeField, Min(0f)]
    private float explosionRadius = 2f;

    private int damageOnBuilding;
    private float angle;

    public float ExplosionRadius => explosionRadius;

    public void SetDamageOnBuilding(int value)
    {
        damageOnBuilding = value;
    }

    protected override int GetDamageAgainst(Combattant hit)
    {
        return hit.IsBuilding
            ? damageOnBuilding
            : base.GetDamageAgainst(hit);
    }

    // Projectile oriente déjà le projectile vers sa cible.
    // La bombe ajoute simplement sa rotation propre.
    private void LateUpdate()
    {
        angle += SpinSpeed * Time.deltaTime;

        transform.rotation =
            Quaternion.Euler(0f, 0f, angle);
    }
}