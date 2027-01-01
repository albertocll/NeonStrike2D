namespace NeonStrike2D.Backend.Api.Dtos;

public class MatchResultRequest
{
    public int BestWave { get; set; }
    public int Score { get; set; }

    // Estadísticas de la partida (issues #111/#112). Los clientes antiguos no las mandan: llegan a 0.
    public int EnemiesKilled { get; set; }
    public int CollectiblesCollected { get; set; }
    public int DurationSeconds { get; set; }
    public bool IsCoop { get; set; }
}