using UnityEngine;

/// <summary>
/// Chemin de terre qui part d'un bord de la carte (l'entrée du village) et s'enfonce dans la forêt
/// en serpentant de plus en plus. Il est horizontal : sa hauteur dépend seulement de x.
/// </summary>
public class ForestPath
{
    public readonly float fromX;
    public readonly float toX;
    public readonly float baseY;
    public readonly float halfWidth;
    private readonly float amplitude;
    private readonly float phase1;
    private readonly float phase2;

    public ForestPath(float fromX, float toX, float baseY, float halfWidth, float amplitude, float phase1, float phase2)
    {
        this.fromX = fromX;
        this.toX = toX;
        this.baseY = baseY;
        this.halfWidth = halfWidth;
        this.amplitude = amplitude;
        this.phase1 = phase1;
        this.phase2 = phase2;
    }

    public float MinX => Mathf.Min(fromX, toX);
    public float MaxX => Mathf.Max(fromX, toX);

    /// <summary>Hauteur du milieu du chemin en x. Droit à l'entrée, sinueux en s'éloignant.</summary>
    public float YAt(float x)
    {
        float t = Mathf.Clamp01(Mathf.Abs(x - fromX) / 12f);
        float wave = Mathf.Sin(x * 0.35f + phase1) * 0.6f + Mathf.Sin(x * 0.13f + phase2) * 0.7f;
        return baseY + amplitude * t * t * wave;
    }

    /// <summary>Écart vertical d'un point au milieu du chemin (infini hors de sa longueur).</summary>
    public float DistanceY(Vector2 point)
    {
        if (point.x < MinX || point.x > MaxX) return float.PositiveInfinity;
        return Mathf.Abs(point.y - YAt(point.x));
    }

    /// <summary>
    /// Vrai si le rectangle touche le chemin, élargi de <paramref name="margin"/> de chaque côté
    /// (une marge négative tolère un léger débord, par exemple le feuillage d'un arbre).
    /// </summary>
    public bool Overlaps(Rect rect, float margin)
    {
        if (rect.xMax < MinX || rect.xMin > MaxX) return false;
        float start = Mathf.Max(rect.xMin, MinX);
        float end = Mathf.Min(rect.xMax, MaxX);
        float half = halfWidth + margin;
        for (float x = start; ; x += 0.25f)
        {
            float sample = Mathf.Min(x, end);
            float y = YAt(sample);
            if (rect.yMin < y + half && rect.yMax > y - half) return true;
            if (sample >= end) return false;
        }
    }
}
