using UnityEngine;

/// <summary>
/// Barre de vie au-dessus d'un combattant. Ajoutée automatiquement par <see cref="Combatant"/>.
/// Cachée tant que le combattant a tous ses PV.
/// </summary>
public class HealthBar : MonoBehaviour
{
    private const float Height = 0.12f;
    private const int SortingOrder = 50;

    private Transform root;
    private Transform fill;
    private SpriteRenderer fillRenderer;
    private float width = 1f;

    private void Awake()
    {
        Combatant owner = GetComponent<Combatant>();
        Bounds bounds = owner != null ? owner.VisualBounds : new Bounds(transform.position, Vector3.one);
        width = Mathf.Clamp(bounds.size.x * 0.8f, 0.6f, 3f);
        // La barre se place au-dessus du dessin (toit, tête...), pas seulement de la zone de collision.
        foreach (SpriteRenderer spriteRenderer in GetComponentsInChildren<SpriteRenderer>())
            if (spriteRenderer.sprite != null) bounds.Encapsulate(spriteRenderer.bounds.max);

        root = new GameObject("Health Bar").transform;
        root.SetParent(transform, false);
        root.position = new Vector3(bounds.center.x, bounds.max.y + 0.2f, transform.position.z);

        SpriteRenderer background = CreateBar("Background", root, new Color(0.1f, 0.1f, 0.1f, 0.85f), SortingOrder);
        background.transform.localScale = new Vector3(width + 0.06f, Height + 0.06f, 1f);

        fillRenderer = CreateBar("Fill", root, Color.green, SortingOrder + 1);
        fill = fillRenderer.transform;
        root.gameObject.SetActive(false);
    }

    private static SpriteRenderer CreateBar(string name, Transform parent, Color color, int order)
    {
        GameObject bar = new GameObject(name);
        bar.transform.SetParent(parent, false);
        SpriteRenderer renderer = bar.AddComponent<SpriteRenderer>();
        renderer.sprite = SpriteFactory.Square;
        renderer.color = color;
        renderer.sortingOrder = order;
        return renderer;
    }

    public void Refresh(int current, int max)
    {
        if (root == null) return;
        float ratio = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
        root.gameObject.SetActive(ratio < 1f && ratio > 0f);

        // La barre se vide par la droite : on garde le bord gauche fixe.
        fill.localScale = new Vector3(width * ratio, Height, 1f);
        fill.localPosition = new Vector3(-width * (1f - ratio) / 2f, 0f, 0f);
        fillRenderer.color = Color.Lerp(new Color(0.9f, 0.15f, 0.1f), new Color(0.2f, 0.85f, 0.2f), ratio);
    }

    private void LateUpdate()
    {
        // Garde la barre droite même si l'entité est retournée (flipX via scale négative).
        if (root != null && root.lossyScale.x < 0f)
            root.localScale = new Vector3(-root.localScale.x, root.localScale.y, 1f);
    }
}
