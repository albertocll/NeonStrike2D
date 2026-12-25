using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Issue #319: el jugador recibia dano de enemigos que pasaban cerca sin tocar el dibujo.
// Casi todos los enemigos y jefes usan un BoxCollider2D que cubre el sprite entero,
// margenes transparentes incluidos. Esta herramienta ajusta la caja de cada prefab
// a la parte visible del sprite (pixeles con alfa) y la reduce un poco para que el
// contacto se sienta justo. Se ejecuta a mano una vez; los cambios quedan en git.
public static class FitEnemyColliders
{
    private static readonly string[] Folders = { "Assets/Prefab/Enemies", "Assets/Prefab/Bosses" };

    // Fraccion del rectangulo visible que ocupa la caja. 1 = rectangulo visible exacto.
    private const float Fit = 0.85f;
    private const float AlphaThreshold = 0.1f;

    [MenuItem("NeonStrike2D/Ajustar colliders de enemigos al dibujo")]
    public static void Run()
    {
        var guids = AssetDatabase.FindAssets("t:Prefab", Folders);
        int changed = 0;

        foreach (var guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (TryFit(root, out string report))
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    changed++;
                }
                Debug.Log($"[FitEnemyColliders] {Path.GetFileNameWithoutExtension(path)}: {report}");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        Debug.Log($"[FitEnemyColliders] Prefabs ajustados: {changed} de {guids.Length}.");
    }

    private static bool TryFit(GameObject root, out string report)
    {
        var box = root.GetComponent<BoxCollider2D>();
        if (box == null) { report = "sin BoxCollider2D en la raiz, se omite"; return false; }

        SpriteRenderer sr = FindSprite(root);
        if (sr == null) { report = "sin sprite, se omite"; return false; }

        if (!TryVisibleRect(sr.sprite, out Rect visible)) { report = "no se pudo leer el sprite, se omite"; return false; }

        // Esquinas del rectangulo visible: espacio local del sprite -> espacio local de la raiz.
        var corners = new List<Vector2>
        {
            new Vector2(visible.xMin, visible.yMin), new Vector2(visible.xMax, visible.yMin),
            new Vector2(visible.xMin, visible.yMax), new Vector2(visible.xMax, visible.yMax)
        };
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        foreach (var c in corners)
        {
            Vector3 world = sr.transform.TransformPoint(c);
            Vector2 local = root.transform.InverseTransformPoint(world);
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }

        Vector2 oldSize = box.size, oldOffset = box.offset;
        box.offset = (min + max) * 0.5f;
        box.size = (max - min) * Fit;

        report = $"caja {Fmt(oldSize)} offset {Fmt(oldOffset)} -> caja {Fmt(box.size)} offset {Fmt(box.offset)}";
        return true;
    }

    private static SpriteRenderer FindSprite(GameObject root)
    {
        foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.sprite != null) return sr;
        return null;
    }

    // Rectangulo de pixeles con alfa, en unidades locales del sprite (origen en el pivote).
    private static bool TryVisibleRect(Sprite sprite, out Rect rect)
    {
        rect = default;
        Texture2D readable = ReadableCopy(sprite.texture);
        if (readable == null) return false;

        Rect tr = sprite.textureRect;
        int x0 = Mathf.FloorToInt(tr.x), y0 = Mathf.FloorToInt(tr.y);
        int w = Mathf.FloorToInt(tr.width), h = Mathf.FloorToInt(tr.height);
        Color32[] px = readable.GetPixels32();
        int texW = readable.width;
        byte cut = (byte)(AlphaThreshold * 255f);

        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            if (px[(y0 + y) * texW + (x0 + x)].a <= cut) continue;
            if (x < minX) minX = x;
            if (y < minY) minY = y;
            if (x > maxX) maxX = x;
            if (y > maxY) maxY = y;
        }
        Object.DestroyImmediate(readable);
        if (maxX < 0) return false;

        float ppu = sprite.pixelsPerUnit;
        // textureRect va recortado al dibujo y el pivote cuenta desde el sprite entero: hay que sumar el recorte.
        Vector2 pivot = sprite.pivot - sprite.textureRectOffset;
        rect = Rect.MinMaxRect((minX - pivot.x) / ppu, (minY - pivot.y) / ppu,
                               (maxX + 1 - pivot.x) / ppu, (maxY + 1 - pivot.y) / ppu);
        return true;
    }

    // Copia legible de la textura sin tocar su importacion (no hace falta Read/Write).
    private static Texture2D ReadableCopy(Texture2D source)
    {
        if (source == null) return null;
        var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var previous = RenderTexture.active;
        Graphics.Blit(source, rt);
        RenderTexture.active = rt;
        var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        copy.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        return copy;
    }

    private static string Fmt(Vector2 v) => $"({v.x:0.##}, {v.y:0.##})";
}
