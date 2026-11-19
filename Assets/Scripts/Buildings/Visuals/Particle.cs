using UnityEngine;

/// <summary>Particule simple : vitesse, gravité, rebond au sol puis disparition.</summary>
public class Particle : MonoBehaviour
{
    private Vector2 velocity;
    private float gravity;
    private float groundY;
    private float lifetime;
    private float age;
    private SpriteRenderer spriteRenderer;
    private Color color;
    private bool landed;

    public static Particle Spawn(Vector3 position, Vector2 velocity, Color color, float size, float lifetime, float gravity, int sortingOrder, float fallDistance)
    {
        GameObject go = new GameObject("Particle");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        go.transform.localScale = Vector3.one * size;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
        Particle particle = go.AddComponent<Particle>();
        particle.spriteRenderer = go.AddComponent<SpriteRenderer>();
        particle.spriteRenderer.sprite = SpriteFactory.Square;
        particle.spriteRenderer.color = color;
        particle.spriteRenderer.sortingOrder = sortingOrder;
        particle.velocity = velocity;
        particle.gravity = gravity;
        particle.lifetime = lifetime;
        particle.color = color;
        // Sol "fictif" un peu sous le point de départ : donne une impression de profondeur.
        particle.groundY = position.y - fallDistance;
        return particle;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (!landed)
        {
            velocity.y -= gravity * Time.deltaTime;
            transform.position += (Vector3)(velocity * Time.deltaTime);
            transform.Rotate(0f, 0f, velocity.x * 120f * Time.deltaTime);
            if (transform.position.y <= groundY && velocity.y < 0f)
            {
                transform.position = new Vector3(transform.position.x, groundY, 0f);
                landed = true;
            }
        }

        float remaining = lifetime - age;
        if (remaining < 0.4f)
            spriteRenderer.color = new Color(color.r, color.g, color.b, color.a * Mathf.Clamp01(remaining / 0.4f));
        if (age >= lifetime) Destroy(gameObject);
    }
}
