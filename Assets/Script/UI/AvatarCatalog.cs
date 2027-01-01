using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Avatares del perfil (issue #110): las 4 naves en dos variantes. La variante a es el dibujo de
// serie y la b lleva el recoloreado de la primera skin del personaje, como en la tienda. Los
// ids son los mismos que valida el servidor (AvatarCatalog en el backend); un id desconocido
// (versión más nueva) se enseña con el de serie.
public static class AvatarCatalog
{
    public const string Default = "violet-a";

    // En orden de columnas: las dos variantes de cada personaje seguidas.
    public static readonly string[] Ids =
    {
        "violet-a", "violet-b", "cyrus-a", "cyrus-b",
        "atlas-a", "atlas-b", "nyx-a", "nyx-b"
    };

    private static readonly Dictionary<string, Sprite> Sprites = new();

    public static bool IsValid(string avatarId) =>
        !string.IsNullOrEmpty(avatarId) && System.Array.IndexOf(Ids, avatarId) >= 0;

    // Personaje de un avatar ("nyx-b" -> "nyx"); con un id desconocido, el de serie.
    public static string CharacterOf(string avatarId) =>
        (IsValid(avatarId) ? avatarId : Default).Split('-')[0];

    public static bool IsVariantB(string avatarId) =>
        IsValid(avatarId) && avatarId.EndsWith("-b");

    // Dibujo de la nave, recortado del arte del personaje y guardado en Resources/Avatars.
    public static Sprite SpriteOf(string character)
    {
        if (Sprites.TryGetValue(character, out var cached) && cached != null) return cached;
        var sprite = Resources.Load<Sprite>($"Avatars/{character}");
        Sprites[character] = sprite;
        return sprite;
    }

    // Pone el avatar en una imagen: dibujo y, en la variante b, el material recoloreado.
    public static void Apply(Image image, string avatarId)
    {
        if (image == null) return;
        string character = CharacterOf(avatarId);
        image.sprite = SpriteOf(character);
        image.enabled = image.sprite != null;
        image.preserveAspect = true;
        image.material = IsVariantB(avatarId) ? SkinLook.MaterialOf($"{character}-1") : null;
    }
}
