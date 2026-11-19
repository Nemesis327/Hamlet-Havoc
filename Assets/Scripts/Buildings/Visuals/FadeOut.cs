using UnityEngine;

/// <summary>Attend puis efface progressivement le sprite avant de détruire l'objet.</summary>
public class FadeOut : MonoBehaviour
{
    private float delay;
    private float duration;
    private float timer;
    private SpriteRenderer[] renderers;
    private Color[] colors;

    public void Begin(float totalDuration, float fadeDuration)
    {
        duration = Mathf.Max(0.05f, fadeDuration);
        delay = Mathf.Max(0f, totalDuration - duration);
        renderers = GetComponentsInChildren<SpriteRenderer>();
        colors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) colors[i] = renderers[i].color;
    }

    private void Update()
    {
        timer += Time.deltaTime;
        float t = Mathf.Clamp01((timer - delay) / duration);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Color c = colors[i];
            renderers[i].color = new Color(c.r, c.g, c.b, c.a * (1f - t));
        }
        if (t >= 1f) Destroy(gameObject);
    }
}
