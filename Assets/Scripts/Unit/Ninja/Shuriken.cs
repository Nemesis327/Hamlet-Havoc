/// <summary>
/// Shuriken du Ninja : le déplacement et l'impact sont gérés par Projectile.
/// Le Shuriken conserve uniquement sa rotation.
/// </summary>
using UnityEngine;

/// <summary>Shuriken du ninja : projectile qui tourne sur lui-même.</summary>
public class Shuriken : Projectile
{
    private const float SpinSpeed = 720f;

    private float angle;

    // Après le déplacement de Projectile, qui oriente le sprite vers la cible.
    private void LateUpdate()
    {
        angle += SpinSpeed * Time.deltaTime;

        transform.rotation =
            Quaternion.Euler(
                0f,
                0f,
                angle
            );
    }
}