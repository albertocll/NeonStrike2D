namespace NeonStrike2D.Backend.Api.Security;

public sealed record Skin(string Id, string Character, int Price);

// Skins que se compran con diamantes (issue #115). Solo cambian el aspecto. El precio lo pone el
// servidor: el cliente manda el id y nada más.
public static class SkinCatalog
{
    private const int Basic = 150;
    private const int Rare = 400;

    public static readonly IReadOnlyList<Skin> All =
        new[] { "violet", "cyrus", "atlas", "nyx" }
            .SelectMany(c => new[] { new Skin($"{c}-1", c, Basic), new Skin($"{c}-2", c, Rare) })
            .ToList();

    public static Skin? Find(string? id) => All.FirstOrDefault(s => s.Id == id);
}
