using System.Collections.Generic;
using UnityEngine;

// Aspecto de cada skin (issue #115): los colores que se aplican sobre los dibujos del personaje.
// Así valen todas las animaciones (vuelo, disparo, daño, muerte) sin duplicar arte.
public static class SkinLook
{
    private const string ShaderPath = "SkinRecolor"; // en Resources, para que entre en la compilación

    private readonly struct Look
    {
        public readonly float Hue;      // giro del tono de los neones, en grados
        public readonly Vector3? Body;  // tinte del casco; null lo deja como está

        public Look(float hue, Vector3? body = null)
        {
            Hue = hue;
            Body = body;
        }
    }

    private static readonly Dictionary<string, Look> Looks = new()
    {
        { "violet-1", new Look(-130f) },
        { "violet-2", new Look(140f, new Vector3(1.75f, 1.25f, 0.5f)) },
        { "cyrus-1", new Look(215f) },
        { "cyrus-2", new Look(170f, new Vector3(1.5f, 1.75f, 2f)) },
        { "atlas-1", new Look(195f) },
        { "atlas-2", new Look(170f, new Vector3(1.9f, 1.35f, 0.5f)) },
        { "nyx-1", new Look(85f, new Vector3(1.7f, 0.8f, 1f)) },
        { "nyx-2", new Look(-130f, new Vector3(2.3f, 2.3f, 2.5f)) },
    };

    private static readonly Dictionary<string, Material> Materials = new();

    public static bool Exists(string skinId) => !string.IsNullOrEmpty(skinId) && Looks.ContainsKey(skinId);

    // Material de una skin. null si no existe: quien lo pide deja el suyo.
    public static Material MaterialOf(string skinId)
    {
        if (!Exists(skinId)) return null;
        if (Materials.TryGetValue(skinId, out var cached) && cached != null) return cached;

        var shader = Resources.Load<Shader>(ShaderPath);
        if (shader == null) return null;

        Look look = Looks[skinId];
        var material = new Material(shader) { name = $"Skin_{skinId}" };
        material.SetFloat("_HueShift", Mathf.Repeat(look.Hue / 360f, 1f));
        material.SetVector("_BodyTint", look.Body ?? Vector3.one);
        material.SetFloat("_BodyAmount", look.Body.HasValue ? 1f : 0f);
        Materials[skinId] = material;
        return material;
    }

    // Nave en partida con la skin equipada. Sin skin se queda el material del prefab.
    public static void Apply(SpriteRenderer ship, string character)
    {
        var material = MaterialOf(SkinShop.EquippedFor(character));
        if (ship != null && material != null) ship.sharedMaterial = material;
    }

    // La estela y el propulsor giran de tono igual que los neones de la nave.
    public static Color Tint(Color color, string character)
    {
        string skinId = SkinShop.EquippedFor(character);
        if (!Exists(skinId)) return color;
        Color.RGBToHSV(color, out float h, out float s, out float v);
        var tinted = Color.HSVToRGB(Mathf.Repeat(h + Looks[skinId].Hue / 360f, 1f), s, v);
        tinted.a = color.a;
        return tinted;
    }
}
