using UnityEngine;

/// <summary>Petit cercle qui grandit et s'efface : retour visuel des explosions et dégâts de zone.</summary>
public class ImpactEffect : MonoBehaviour
{
    private const float Duration = 0.35f;

    private SpriteRenderer spriteRenderer;
    private Color color;
    private float maxScale;
    private float timer;

    public static void Play(Vector3 position, float radius, Color color)
    {
        GameObject go = new GameObject("Impact Effect");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        ImpactEffect effect = go.AddComponent<ImpactEffect>();
        effect.spriteRenderer = go.AddComponent<SpriteRenderer>();
        effect.spriteRenderer.sprite = SpriteFactory.Circle;
        effect.spriteRenderer.sortingOrder = 45;
        effect.color = color;
        effect.maxScale = Mathf.Max(0.3f, radius * 2f);
        go.transform.localScale = Vector3.one * effect.maxScale * 0.3f;
    }

    private void Update()
    {
        timer += Time.deltaTime;
        float t = Mathf.Clamp01(timer / Duration);
        transform.localScale = Vector3.one * Mathf.Lerp(maxScale * 0.3f, maxScale, t);
        spriteRenderer.color = new Color(color.r, color.g, color.b, color.a * (1f - t));
        if (t >= 1f) Destroy(gameObject);
    }
}
