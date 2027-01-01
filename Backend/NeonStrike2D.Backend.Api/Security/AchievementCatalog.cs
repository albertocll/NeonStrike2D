namespace NeonStrike2D.Backend.Api.Security;

// Qué mide cada logro (issue #112). El progreso se deriva de los GameResult del jugador:
// enemigos y coleccionables se suman entre partidas; oleada y puntos cuentan la mejor partida.
public enum AchievementMetric
{
    EnemiesKilled,
    BestWave,
    CollectiblesCollected,
    CoopMatches,
    BestScore,
}

public sealed record Achievement(string Id, AchievementMetric Metric, int Target);

// Logros del juego. Los nombres y descripciones viven en el cliente (LocalizedTexts, ES/EN);
// el servidor solo guarda el id desbloqueado y calcula el progreso.
public static class AchievementCatalog
{
    public static readonly IReadOnlyList<Achievement> All = new[]
    {
        new Achievement("first-blood", AchievementMetric.EnemiesKilled, 1),
        new Achievement("survivor", AchievementMetric.BestWave, 5),
        new Achievement("veteran", AchievementMetric.BestWave, 10),
        new Achievement("centurion", AchievementMetric.EnemiesKilled, 100),
        new Achievement("collector", AchievementMetric.CollectiblesCollected, 50),
        new Achievement("companion", AchievementMetric.CoopMatches, 1),
        new Achievement("unstoppable", AchievementMetric.BestScore, 5000),
    };

    public static Achievement? Find(string? id) => All.FirstOrDefault(a => a.Id == id);
}
