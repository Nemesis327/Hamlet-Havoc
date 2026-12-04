using UnityEngine;

/// <summary>
/// Sprites simples générés à l'exécution (carré blanc, disque) pour les barres de vie,
/// les projectiles par défaut et les effets, sans dépendre d'un asset.
/// </summary>
public static class SpriteFactory
{
    private static Sprite square;
    private static Sprite circle;

    public static Sprite Square
    {
        get
        {
            if (square == null)
            {
                Texture2D texture = new Texture2D(4, 4) { filterMode = FilterMode.Point, name = "RuntimeSquare" };
                Color[] pixels = new Color[16];
                for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
                texture.SetPixels(pixels);
                texture.Apply();
                square = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                square.name = "RuntimeSquare";
            }
            return square;
        }
    }

    public static Sprite Circle
    {
        get
        {
            if (circle == null)
            {
                const int size = 32;
                Texture2D texture = new Texture2D(size, size) { filterMode = FilterMode.Bilinear, name = "RuntimeCircle" };
                float radius = size / 2f;
                for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius));
                    float alpha = Mathf.Clamp01(radius - distance);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
                texture.Apply();
                circle = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
                circle.name = "RuntimeCircle";
            }
            return circle;
        }
    }
}
