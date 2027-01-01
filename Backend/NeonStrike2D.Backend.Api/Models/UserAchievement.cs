namespace NeonStrike2D.Backend.Api.Models;

// Logro desbloqueado por un jugador (issue #112). AchievementId es un id de AchievementCatalog.
// La clave (UserId, AchievementId) hace el desbloqueo idempotente: un logro se guarda una sola vez.
public class UserAchievement
{
    public int UserId { get; set; }
    public User? User { get; set; }
    public string AchievementId { get; set; } = string.Empty;
    public DateTime UnlockedAt { get; set; } = DateTime.UtcNow;
}
