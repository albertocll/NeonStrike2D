using System.Collections.Generic;
using UnityEngine;

// Iconos de logros dibujados por código (issue #112): insignia oscura con aro y símbolo en el
// color del logro, sin sprites generados. Bloqueado, el mismo dibujo en grises.
public static class AchievementIcon
{
    private const int Size = 96;
    private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

    private static readonly Color Badge = new Color(0.03f, 0.04f, 0.06f, 1f);
    private static readonly Color LockedBadge = new Color(0.08f, 0.09f, 0.11f, 1f);
    private static readonly Color LockedInk = new Color(0.45f, 0.48f, 0.55f, 1f);

    public static Sprite SpriteFor(AchievementDefinition definition, bool unlocked)
    {
        string key = definition.Id + (unlocked ? ":on" : ":off");
        if (Cache.TryGetValue(key, out var cached) && cached != null) return cached;

        var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
        };
        var pixels = new Color[Size * Size];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

        Color ink = unlocked ? definition.Color : LockedInk;
        Color badge = unlocked ? Badge : LockedBadge;

        FillCircle(pixels, 48f, 48f, 45f, badge);
        Ring(pixels, 48f, 48f, 45f, 4f, ink);
        DrawSymbol(pixels, definition.Icon, ink);

        texture.SetPixels(pixels);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
        Cache[key] = sprite;
        return sprite;
    }

    private static void DrawSymbol(Color[] pixels, AchievementIconKind icon, Color ink)
    {
        switch (icon)
        {
            case AchievementIconKind.Drop:
                FillCircle(pixels, 48f, 38f, 15f, ink);
                FillTriangle(pixels, new Vector2(48f, 76f), new Vector2(34f, 44f), new Vector2(62f, 44f), ink);
                FillCircle(pixels, 42f, 42f, 4f, Color.white);
                break;
            case AchievementIconKind.Waves:
                for (int row = 0; row < 3; row++)
                {
                    float baseY = 34f + row * 14f;
                    for (int x = 24; x <= 72; x++)
                    {
                        float y = baseY + Mathf.Sin((x - 24) / 48f * Mathf.PI * 2f) * 5f;
                        FillCircle(pixels, x, y, 3.2f, ink);
                    }
                }
                break;
            case AchievementIconKind.Crown:
                FillRect(pixels, 28f, 30f, 68f, 44f, ink);
                FillTriangle(pixels, new Vector2(28f, 44f), new Vector2(28f, 66f), new Vector2(42f, 44f), ink);
                FillTriangle(pixels, new Vector2(41f, 44f), new Vector2(48f, 70f), new Vector2(55f, 44f), ink);
                FillTriangle(pixels, new Vector2(54f, 44f), new Vector2(68f, 66f), new Vector2(68f, 44f), ink);
                FillCircle(pixels, 28f, 70f, 4f, Color.white);
                FillCircle(pixels, 48f, 74f, 4f, Color.white);
                FillCircle(pixels, 68f, 70f, 4f, Color.white);
                break;
            case AchievementIconKind.Crosshair:
                Ring(pixels, 48f, 48f, 20f, 4f, ink);
                FillCircle(pixels, 48f, 48f, 4f, ink);
                FillRect(pixels, 45f, 70f, 51f, 80f, ink);
                FillRect(pixels, 45f, 16f, 51f, 26f, ink);
                FillRect(pixels, 16f, 45f, 26f, 51f, ink);
                FillRect(pixels, 70f, 45f, 80f, 51f, ink);
                break;
            case AchievementIconKind.Gem:
                FillDiamond(pixels, 48f, 48f, 26f, ink);
                FillDiamond(pixels, 48f, 52f, 14f, Color.white);
                FillDiamond(pixels, 48f, 52f, 9f, ink);
                break;
            case AchievementIconKind.Duo:
                Ring(pixels, 38f, 48f, 16f, 5f, ink);
                Ring(pixels, 58f, 48f, 16f, 5f, Color.white);
                FillCircle(pixels, 38f, 48f, 4f, ink);
                FillCircle(pixels, 58f, 48f, 4f, Color.white);
                break;
            case AchievementIconKind.Bolt:
                FillPolygon(pixels, new[]
                {
                    new Vector2(54f, 80f), new Vector2(32f, 44f), new Vector2(45f, 44f),
                    new Vector2(40f, 16f), new Vector2(66f, 52f), new Vector2(52f, 52f),
                }, ink);
                break;
        }
    }

    private static void Set(Color[] pixels, int x, int y, Color color)
    {
        if (x < 0 || x >= Size || y < 0 || y >= Size) return;
        pixels[y * Size + x] = color;
    }

    private static void FillCircle(Color[] pixels, float cx, float cy, float radius, Color color)
    {
        int minX = Mathf.FloorToInt(cx - radius), maxX = Mathf.CeilToInt(cx + radius);
        int minY = Mathf.FloorToInt(cy - radius), maxY = Mathf.CeilToInt(cy + radius);
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
                if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= radius * radius)
                    Set(pixels, x, y, color);
    }

    private static void Ring(Color[] pixels, float cx, float cy, float radius, float thickness, Color color)
    {
        int minX = Mathf.FloorToInt(cx - radius), maxX = Mathf.CeilToInt(cx + radius);
        int minY = Mathf.FloorToInt(cy - radius), maxY = Mathf.CeilToInt(cy + radius);
        float inner = radius - thickness;
        for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float distance = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                if (distance <= radius && distance >= inner) Set(pixels, x, y, color);
            }
    }

    private static void FillRect(Color[] pixels, float minX, float minY, float maxX, float maxY, Color color)
    {
        for (int y = Mathf.FloorToInt(minY); y <= Mathf.CeilToInt(maxY); y++)
            for (int x = Mathf.FloorToInt(minX); x <= Mathf.CeilToInt(maxX); x++)
                Set(pixels, x, y, color);
    }

    private static void FillDiamond(Color[] pixels, float cx, float cy, float radius, Color color)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (Mathf.Abs(x - cx) + Mathf.Abs(y - cy) <= radius)
                    Set(pixels, x, y, color);
    }

    private static void FillTriangle(Color[] pixels, Vector2 a, Vector2 b, Vector2 c, Color color) =>
        FillPolygon(pixels, new[] { a, b, c }, color);

    private static void FillPolygon(Color[] pixels, Vector2[] points, Color color)
    {
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
                if (InsidePolygon(new Vector2(x, y), points))
                    Set(pixels, x, y, color);
    }

    private static bool InsidePolygon(Vector2 point, Vector2[] points)
    {
        bool inside = false;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
        {
            Vector2 a = points[i], b = points[j];
            if ((a.y > point.y) != (b.y > point.y) &&
                point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                inside = !inside;
        }
        return inside;
    }
}
