using UnityEngine;

/// <summary>
/// Limites de la caméra : son centre reste sur la carte et ce qu'elle montre ne dépasse jamais
/// la forêt décorative qui entoure la carte (on ne voit donc jamais le fond).
/// Calculs purs, testables sans scène.
/// </summary>
public static class CameraBounds
{
    /// <summary>Épaisseur de la forêt autour de la carte, en cases.</summary>
    public const float ForestBorder = 24f;

    /// <summary>Rectangle de la carte jouable, en coordonnées du monde.</summary>
    public static Rect PlayableRect()
    {
        GridManager grid = GridManager.Instance;
        if (grid == null) return new Rect(0f, 0f, 40f, 40f);

        Vector3 min = new Vector3(grid.Origin.x, grid.Origin.y, 0f);
        Vector3 max = new Vector3(grid.Origin.x + grid.width, grid.Origin.y + grid.height, 0f);
        if (grid.Grid != null)
        {
            min = grid.Grid.CellToWorld(new Vector3Int(grid.Origin.x, grid.Origin.y, 0));
            max = grid.Grid.CellToWorld(new Vector3Int(grid.Origin.x + grid.width, grid.Origin.y + grid.height, 0));
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    /// <summary>Rectangle de la carte et de sa forêt.</summary>
    public static Rect OuterRect(Rect playable, float border = ForestBorder)
    {
        return Rect.MinMaxRect(playable.xMin - border, playable.yMin - border,
                               playable.xMax + border, playable.yMax + border);
    }

    /// <summary>Plus grand zoom (taille orthographique) dont la vue tient dans <paramref name="outer"/>.</summary>
    public static float MaxSize(float aspect, Rect outer)
    {
        aspect = Mathf.Max(0.01f, aspect);
        return Mathf.Min(outer.height * 0.5f, outer.width * 0.5f / aspect);
    }

    /// <summary>Zoom borné entre <paramref name="min"/> et <paramref name="max"/>, sans dépasser la forêt.</summary>
    public static float ClampSize(float size, float aspect, Rect outer, float min, float max)
    {
        float limit = Mathf.Min(max, MaxSize(aspect, outer));
        return Mathf.Clamp(size, Mathf.Min(min, limit), limit);
    }

    /// <summary>
    /// Centre de la caméra : sur la carte, et assez loin du bord de la forêt pour que la vue
    /// (demi-hauteur <paramref name="size"/>) n'en sorte pas.
    /// </summary>
    public static Vector2 ClampCenter(Vector2 center, float size, float aspect, Rect playable, Rect outer)
    {
        float halfHeight = size;
        float halfWidth = size * Mathf.Max(0.01f, aspect);
        return new Vector2(
            ClampAxis(center.x, playable.xMin, playable.xMax, outer.xMin + halfWidth, outer.xMax - halfWidth),
            ClampAxis(center.y, playable.yMin, playable.yMax, outer.yMin + halfHeight, outer.yMax - halfHeight));
    }

    private static float ClampAxis(float value, float playMin, float playMax, float viewMin, float viewMax)
    {
        // Vue plus grande que la forêt : on centre (n'arrive pas si le zoom a été borné).
        if (viewMin > viewMax) return (viewMin + viewMax) * 0.5f;

        float min = Mathf.Max(playMin, viewMin);
        float max = Mathf.Min(playMax, viewMax);
        if (min > max) return Mathf.Clamp(value, viewMin, viewMax);
        return Mathf.Clamp(value, min, max);
    }
}
