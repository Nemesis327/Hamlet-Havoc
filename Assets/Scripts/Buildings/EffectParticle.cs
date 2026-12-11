using UnityEngine;

/// <summary>
/// Petite particule d'effet (éclair de tir, fumée, poussière, flamme, débris) : joue ses images une fois sur sa
/// durée de vie, se déplace, tombe, tourne, grandit et s'efface. Purement visuel, sans collider.
/// </summary>
public class EffectParticle : MonoBehaviour
{
    private Sprite[] frames;
    private SpriteRenderer spriteRenderer;
    private Color color;
    private Vector3 velocity;
    private float gravity;
    private float spin;
    private float startScale;
    private float endScale;
    private float lifetime;
    private float age;
    private bool fade;

    public static EffectParticle Spawn(Sprite[] frames, Vector3 position, Color color, float lifetime,
        Vector3 velocity = default, float gravity = 0f, float spin = 0f, float startScale = 1f, float endScale = 1f,
        int sortingOrder = 45, bool fade = true)
    {
        if (frames == null || frames.Length == 0 || frames[0] == null) return null;
        GameObject go = new GameObject("Effet");
        position.z = 0f;
        go.transform.position = position;
        go.transform.localScale = Vector3.one * startScale;
        EffectParticle particle = go.AddComponent<EffectParticle>();
        particle.spriteRenderer = go.AddComponent<SpriteRenderer>();
        particle.spriteRenderer.sprite = frames[0];
        particle.spriteRenderer.color = color;
        particle.spriteRenderer.sortingOrder = sortingOrder;
        particle.frames = frames;
        particle.color = color;
        particle.velocity = velocity;
        particle.gravity = gravity;
        particle.spin = spin;
        particle.startScale = startScale;
        particle.endScale = endScale;
        particle.lifetime = Mathf.Max(0.02f, lifetime);
        particle.fade = fade;
        return particle;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = Mathf.Clamp01(age / lifetime);
        int frame = Mathf.Min(frames.Length - 1, (int)(t * frames.Length));
        spriteRenderer.sprite = frames[frame];

        velocity.y -= gravity * Time.deltaTime;
        transform.position += velocity * Time.deltaTime;
        if (spin != 0f) transform.Rotate(0f, 0f, spin * Time.deltaTime);
        transform.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, t);
        if (fade)
        {
            float alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            spriteRenderer.color = new Color(color.r, color.g, color.b, color.a * alpha);
        }

        if (age >= lifetime) Destroy(gameObject);
    }
}
