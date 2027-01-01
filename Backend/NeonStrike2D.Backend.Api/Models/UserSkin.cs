namespace NeonStrike2D.Backend.Api.Models;

// Skin desbloqueada por un jugador (issue #115). SkinId es un id de SkinCatalog.
public class UserSkin
{
    public int UserId { get; set; }
    public User? User { get; set; }
    public string SkinId { get; set; } = string.Empty;
    public DateTime UnlockedAt { get; set; } = DateTime.UtcNow;
}
