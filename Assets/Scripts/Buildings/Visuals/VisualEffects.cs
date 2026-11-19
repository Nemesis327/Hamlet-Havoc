using UnityEngine;

/// <summary>
/// Effets visuels ponctuels créés en code : animation jouée une fois (explosion, fumée),
/// décor qui s'efface (cratère, ruines), éclats et gouttes projetés.
/// Ce sont des objets indépendants : ils survivent à la destruction de l'entité.
/// </summary>
public static class VisualEffects
{
    /// <summary>Joue une animation une fois à une position, puis détruit l'objet.</summary>
    public static void PlayOnce(FrameAnimation animation, Vector3 position, float scale, int sortingOrder, Color tint)
    {
        if (animation == null || !animation.IsValid) return;
        GameObject go = new GameObject("Effect");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        go.transform.localScale = Vector3.one * scale;
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = sortingOrder;
        renderer.color = tint;
        renderer.sprite = animation.frames[0];
        SpriteAnimator animator = go.AddComponent<SpriteAnimator>();
        animator.PlayOnce(animation, () => Object.Destroy(go));
    }

    /// <summary>Affiche un sprite au sol qui s'efface après <paramref name="duration"/> secondes.</summary>
    public static void Decal(Sprite sprite, Vector3 position, float duration, int sortingOrder, float scale = 1f)
    {
        if (sprite == null) return;
        GameObject go = new GameObject("Decal");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        go.transform.localScale = Vector3.one * scale;
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = sortingOrder;
        go.AddComponent<FadeOut>().Begin(duration, duration * 0.4f);
    }

    /// <summary>
    /// Projette des éclats (petits carrés colorés) qui retombent au sol et s'effacent.
    /// </summary>
    public static void Debris(Vector3 center, Vector2 areaSize, int count, Color[] colors, float force, int sortingOrder)
    {
        if (colors == null || colors.Length == 0) return;
        for (int i = 0; i < count; i++)
        {
            Vector3 start = center + new Vector3(Random.Range(-0.5f, 0.5f) * areaSize.x, Random.Range(-0.5f, 0.5f) * areaSize.y, 0f);
            Vector2 velocity = new Vector2(Random.Range(-1f, 1f) * force, Random.Range(0.6f, 1.6f) * force);
            float size = Random.Range(0.08f, 0.22f);
            Particle.Spawn(start, velocity, colors[Random.Range(0, colors.Length)], size, Random.Range(0.6f, 1.2f), 9f, sortingOrder, Random.Range(0.2f, 0.7f));
        }
    }

    /// <summary>Petites bouffées de fumée ou de poussière.</summary>
    public static void Puffs(FrameAnimation puff, Vector3 center, Vector2 areaSize, int count, Color tint, float scale, int sortingOrder)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 position = center + new Vector3(Random.Range(-0.5f, 0.5f) * areaSize.x, Random.Range(-0.5f, 0.5f) * areaSize.y, 0f);
            PlayOnce(puff, position, scale * Random.Range(0.8f, 1.3f), sortingOrder, tint);
        }
    }
}
