using UnityEngine;

// Escalado de dificultad del cooperativo (issue #78). Con 1 o 2 jugadores no cambia nada:
// el cooperativo de 2 queda exactamente como estaba. Con 3-4 hay más enemigos por oleada y
// los jefes tienen más vida, en proporción a las naves que disparan.
public static class CoopScaling
{
    // 2 jugadores o menos: 1. 3: 1,5. 4: 2.
    public static float Factor(int playerCount) =>
        playerCount <= 2 ? 1f : 1f + 0.5f * (playerCount - 2);

    public static int EnemiesForWave(int baseEnemies, int playerCount) =>
        Mathf.CeilToInt(baseEnemies * Factor(playerCount));

    public static int BossHealth(int baseHealth, int playerCount) =>
        Mathf.RoundToInt(baseHealth * Factor(playerCount));
}
