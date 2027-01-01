namespace NeonStrike2D.Backend.Api.Security;

// Avatares del perfil (issue #110): las 4 naves en dos variantes de color. El cliente dibuja la
// variante b con el recoloreado de la primera skin del personaje; el servidor solo guarda el id,
// nunca una URL ni un archivo que mande el cliente.
public static class AvatarCatalog
{
    public const string Default = "violet-a";

    public static readonly IReadOnlyList<string> All =
        new[] { "violet", "cyrus", "atlas", "nyx" }
            .SelectMany(c => new[] { $"{c}-a", $"{c}-b" })
            .ToList();

    public static bool IsValid(string? id) => id != null && All.Contains(id);
}
