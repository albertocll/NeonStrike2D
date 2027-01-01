namespace NeonStrike2D.Backend.Api.Security;

public sealed record UpgradeStat(string Id, int PercentPerLevel);

// Mejoras de stats con diamantes (issue #202). PROPUESTA AJUSTABLE por Alberto: precios, tope y
// porcentajes viven solo aquí, en el servidor; el cliente enseña lo que devuelve este catálogo y
// nunca pone precios. Hoy las cuatro naves tienen las mismas stats base (vida 100, velocidad 8,
// daño 1), así que las mejoras son porcentuales y pequeñas sobre esa base.
//
// Decisiones conservadoras de esta primera versión:
// - Ningún personaje existente se bloquea con diamantes: Violet, Cyrus, Atlas y Nyx siguen como
//   están (Violet gratis y el resto en la versión completa). Bloquearlos sería decisión de Alberto.
// - Tope bajo: nivel 5 por stat y personaje (vida +20 %, velocidad +10 %, daño +25 % como máximo).
// - Coste creciente por nivel: 75, 125, 200, 300 y 450 diamantes (1.150 por stat al máximo).
public static class UpgradeCatalog
{
    public const int MaxLevel = 5;

    // Coste de subir AL nivel 1, 2, 3, 4 y 5, en ese orden.
    private static readonly int[] Costs = { 75, 125, 200, 300, 450 };

    public static readonly IReadOnlyList<string> Characters =
        new[] { "violet", "cyrus", "atlas", "nyx" };

    public static readonly IReadOnlyList<UpgradeStat> Stats = new[]
    {
        new UpgradeStat("health", 4), // vida máxima: +4 % por nivel
        new UpgradeStat("speed", 2),  // velocidad: +2 % por nivel
        new UpgradeStat("damage", 5), // daño: +5 % por nivel
    };

    // El cliente puede mandar "Violet"; el catálogo guarda siempre minúsculas.
    public static string? FindCharacter(string? character) =>
        Characters.FirstOrDefault(c => string.Equals(c, character, StringComparison.OrdinalIgnoreCase));

    public static UpgradeStat? FindStat(string? stat) =>
        Stats.FirstOrDefault(s => string.Equals(s.Id, stat, StringComparison.OrdinalIgnoreCase));

    // Coste de subir desde el nivel dado, o null si ya está al tope.
    public static int? CostFromLevel(int level) =>
        level >= 0 && level < MaxLevel ? Costs[level] : null;
}
