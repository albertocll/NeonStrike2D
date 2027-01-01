namespace NeonStrike2D.Backend.Api.Models;

// Nivel de mejora de una stat de un personaje para un jugador (issue #202). Character y Stat son
// ids de UpgradeCatalog; sin fila, el nivel es 0.
public class UserCharacterUpgrade
{
    public int UserId { get; set; }
    public User? User { get; set; }
    public string Character { get; set; } = string.Empty;
    public string Stat { get; set; } = string.Empty;

    // Token de concurrencia: dos compras a la vez no se pisan el nivel (ver UpgradePurchase).
    public int Level { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
