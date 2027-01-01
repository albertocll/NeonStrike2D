namespace NeonStrike2D.Backend.Api.Models;

public class GameResult
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int GameSessionId { get; set; }
    public bool Won { get; set; }
    public int RoundsWon { get; set; }
    public int RoundsLost { get; set; }
    public int Score { get; set; }

    // Estadísticas de la partida (issues #111/#112): enemigos eliminados por este jugador,
    // coleccionables recogidos por él y duración. En las partidas antiguas quedan a 0.
    public int EnemiesKilled { get; set; }
    public int CollectiblesCollected { get; set; }
    public int DurationSeconds { get; set; }

    // Partida cooperativa (issue #112): cuenta para logros, no para el ranking ni da diamantes.
    public bool IsCoop { get; set; }

    public DateTime PlayedAt { get; set; } = DateTime.UtcNow;

    // Navegación
    public User User { get; set; } = null!;
    public GameSession GameSession { get; set; } = null!;
}