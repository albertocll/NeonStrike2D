namespace NeonStrike2D.Backend.Api.Security;

// Límites de un resultado de partida, sacados de los datos del juego:
// - Enemigos por oleada: niveles 1 y 2 con 3 + (oleada - 1); del 3 al 6, 18-24 + 1 por oleada;
//   Sector 7 (desde la 61, sin fin) con tope de 35. Para cualquier oleada: como mucho min(oleada + 2, 35).
// - El enemigo que más da son 150 puntos (Anvil), por 3 con el combo al máximo (KillCombo en el cliente).
// - Al limpiar la oleada w se suman 50 * w.
// - Jefe: como mucho 3000 (Nexus Core), uno cada 10 oleadas y 6 en total.
// - Coleccionables: uno cada 4,5 s y como mucho 150 cada uno: 2000 puntos por minuto. Junto con los
//   enemigos que invocan Herald y algunos jefes, depende del tiempo; se cuenta 1 minuto por oleada.
// El tope es el doble de la suma de todo eso.
public static class MatchResultRules
{
    public const int MaxWave = 1000;

    private const int MaxEnemiesPerWave = 35;
    private const int MaxEnemyScore = 150;
    private const int MaxCombo = 3;
    private const int WaveBonusPerWave = 50;
    private const int MaxBossScore = 3000;
    private const int BossCount = 6;
    private const int TimedPointsPerWave = 2000;
    private const int Margin = 2;

    public static long MaxScoreFor(int wave)
    {
        int waves = Math.Max(wave, 1);
        long total = 0;
        for (int w = 1; w <= waves; w++)
        {
            total += (long)MaxEnemyScore * MaxCombo * Math.Min(w + 2, MaxEnemiesPerWave);
            total += (long)WaveBonusPerWave * w;
            total += TimedPointsPerWave;
        }
        total += (long)MaxBossScore * Math.Min(waves / 10, BossCount);
        return total * Margin;
    }

    public static bool IsValid(int bestWave, int score) =>
        bestWave >= 0 && bestWave <= MaxWave && score >= 0 && score <= MaxScoreFor(bestWave);

    // Estadísticas de la partida (issues #111/#112), con los mismos datos del juego:
    // - Enemigos: los que salen hasta esa oleada, el doble por los invocados (Herald y jefes),
    //   más 100 por jefe por lo que invoca durante el combate, más un término por duración:
    //   los invocadores no paran mientras dure la pelea (Herald 1 cada 5 s, Hivemind 5 cada
    //   3,5 s, Nexus 5 cada 4 s en su fase), así que una partida larga legítima mata muchos
    //   más de los que salen por oleada. 2 por segundo va holgado sobre el ritmo máximo
    //   sostenido (Hivemind, ~1,43/s) y evita rechazar la partida entera, con sus diamantes
    //   y su ranking, por un estadístico que solo alimenta los logros.
    // - Coleccionables: sale uno cada 4,5 s como mucho, con 5 ya en pantalla y lo que suelta
    //   cada jefe; el tope va con la duración, no con la oleada, porque una oleada puede durar.
    // - Duración: como mucho 12 h.
    public const int MaxDurationSeconds = 12 * 60 * 60;

    public static long MaxEnemiesFor(int wave, int durationSeconds)
    {
        int waves = Math.Max(wave, 1);
        long total = 0;
        for (int w = 1; w <= waves; w++)
            total += Math.Min(w + 2, MaxEnemiesPerWave);
        return total * Margin + 100L * Math.Min(waves / 10, BossCount)
            + 2L * Math.Max(durationSeconds, 0);
    }

    public static long MaxCollectiblesFor(int wave, int durationSeconds) =>
        Math.Max(durationSeconds, 0) / 4 + 10 + 10L * Math.Min(Math.Max(wave, 1) / 10, BossCount);

    public static bool AreStatsValid(int bestWave, int enemiesKilled, int collectiblesCollected, int durationSeconds) =>
        durationSeconds >= 0 && durationSeconds <= MaxDurationSeconds &&
        enemiesKilled >= 0 && enemiesKilled <= MaxEnemiesFor(bestWave, durationSeconds) &&
        collectiblesCollected >= 0 && collectiblesCollected <= MaxCollectiblesFor(bestWave, durationSeconds);
}
