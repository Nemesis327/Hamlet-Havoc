using UnityEngine;

/// <summary>
/// Lisière de la carte, purement décorative : l'herbe déborde un peu sur le sol de la forêt,
/// avec quelques brins et une ombre, pour que la carte ne s'arrête pas sur une ligne droite.
/// Dessinée juste à l'extérieur de la grille (rien n'y devient constructible), une bande par côté
/// et un coin à chaque angle. Créée au lancement. Sprites générés par Tools/ArtGen/terrain.py,
/// câblés par SAE > Installer le terrain.
/// </summary>
public class MapEdge : MonoBehaviour
{
    /// <summary>Au-dessus du sol et des chemins de la forêt, sous ses mares et décors (voir ForestBorder).</summary>
    public const int SortingOrder = -31999;

    [Tooltip("Bande d'un côté : carte en bas, forêt en haut, pivot au milieu du bord bas.")]
    [SerializeField] private Sprite side;
    [Tooltip("Coin extérieur : coin de la carte en bas à gauche, pivot à ce coin.")]
    [SerializeField] private Sprite corner;

    private Transform root;

    /// <summary>Câblage par l'outil éditeur.</summary>
    public void Configure(Sprite sideSprite, Sprite cornerSprite)
    {
        side = sideSprite;
        corner = cornerSprite;
    }

    private void Start()
    {
        // Le simulateur en ligne (sans écran) n'a pas besoin du décor.
        if (Application.isBatchMode) return;
        Build();
    }

    /// <summary>(Re)crée la lisière autour de la carte.</summary>
    public void Build()
    {
        if (root != null) Destroy(root.gameObject);
        root = new GameObject("Lisière (générée)").transform;
        root.SetParent(transform, false);

        Rect map = CameraBounds.PlayableRect();
        if (side != null)
        {
            // L'angle fait tourner le haut de la bande (l'extérieur) vers le côté voulu.
            CreateSide(new Vector2(map.center.x, map.yMax), 0f, map.width);
            CreateSide(new Vector2(map.xMin, map.center.y), 90f, map.height);
            CreateSide(new Vector2(map.center.x, map.yMin), 180f, map.width);
            CreateSide(new Vector2(map.xMax, map.center.y), 270f, map.height);
        }
        if (corner != null)
        {
            CreateCorner(new Vector2(map.xMax, map.yMax), 0f);
            CreateCorner(new Vector2(map.xMin, map.yMax), 90f);
            CreateCorner(new Vector2(map.xMin, map.yMin), 180f);
            CreateCorner(new Vector2(map.xMax, map.yMin), 270f);
        }
    }

    private void CreateSide(Vector2 position, float angle, float length)
    {
        SpriteRenderer renderer = CreateRenderer("Bord", side, position, angle);
        renderer.drawMode = SpriteDrawMode.Tiled;
        renderer.tileMode = SpriteTileMode.Continuous;
        renderer.size = new Vector2(length, side.bounds.size.y);
    }

    private void CreateCorner(Vector2 position, float angle)
    {
        CreateRenderer("Coin", corner, position, angle);
    }

    private SpriteRenderer CreateRenderer(string objectName, Sprite sprite, Vector2 position, float angle)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = SortingOrder;
        return renderer;
    }
}
