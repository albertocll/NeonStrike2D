using UnityEngine;

// Mejor puntuación del jugador en este dispositivo, una por cuenta (y otra para el invitado).
// Solo sirve para enseñarla al acabar la partida: el ranking lo lleva el servidor.
public static class PersonalBest
{
    private const string KeyPrefix = "PersonalBest_";

    private static string Key
    {
        get
        {
            var network = NetworkManager.Instance;
            return KeyPrefix + (network == null || network.IsGuest || network.UserId <= 0 ? "guest" : network.UserId.ToString());
        }
    }

    // Guarda la puntuación si es récord. Devuelve los puntos que han faltado para superarlo (0 = récord nuevo).
    public static int Submit(int score)
    {
        int missing = MissingFor(PlayerPrefs.GetInt(Key, 0), score);
        if (missing == 0)
        {
            PlayerPrefs.SetInt(Key, score);
            PlayerPrefs.Save();
        }
        return missing;
    }

    public static int MissingFor(int best, int score) => score > best ? 0 : best - score + 1;
}
