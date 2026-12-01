/// <summary>
/// Shuriken du Ninja : le déplacement et l'impact sont gérés par Projectile.
/// Le Shuriken conserve uniquement sa rotation.
/// </summary>
using UnityEngine;

public class Shuriken : Projectile
{
    private const float SpinSpeed = 720f;

    private float angle;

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