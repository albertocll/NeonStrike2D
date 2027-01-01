using System;
using System.Collections.Generic;

// Un jugador de la sala cooperativa (issue #78). Slot es su orden de entrada en la sala
// (0 = anfitrión) y decide su punto de aparición en todos los clientes.
[Serializable]
public class RemotePlayerInfo
{
    public string Username;
    public string Character;
    public int Slot;

    public RemotePlayerInfo() { }

    public RemotePlayerInfo(string username, string character, int slot)
    {
        Username = username;
        Character = character;
        Slot = slot;
    }
}

public static class GameData
{
    public static string SelectedCharacter { get; set; } = "Violet";
    public static string RoomId { get; set; } = "";
    public static string Username { get; set; } = "";
    public static bool IsHost { get; set; } = false;

    // Cooperativo de 3-4 jugadores (#78): todos los demás jugadores de la sala.
    public static List<RemotePlayerInfo> RemotePlayers { get; private set; } = new List<RemotePlayerInfo>();
    // Posición de este jugador en la sala (0 = anfitrión). Sin lista del servidor se deduce
    // de IsHost, como en el cooperativo de 2.
    public static int LocalSlot { get; private set; } = 0;
    // Jugadores en la sala al empezar (1 en solitario, 2-4 en cooperativo).
    public static int PlayerCount { get; private set; } = 1;

    // Compatibilidad con el cooperativo de 2: el primer remoto de la lista. Antes de que
    // llegue GameStart guarda a quién se ha invitado, como hasta ahora.
    private static string pendingRemoteUsername = "";
    private static string pendingRemoteCharacter = "";

    public static string RemoteUsername
    {
        get => RemotePlayers.Count > 0 ? RemotePlayers[0].Username : pendingRemoteUsername;
        set => pendingRemoteUsername = value ?? "";
    }

    public static string RemoteCharacter
    {
        get => RemotePlayers.Count > 0 ? RemotePlayers[0].Character : pendingRemoteCharacter;
        set => pendingRemoteCharacter = value ?? "";
    }

    public static bool IsCoop => !string.IsNullOrEmpty(RoomId) && NetworkManager.Instance != null && NetworkManager.Instance.IsConnected;

    // Lista completa de la sala que manda el servidor en GameStart, en orden de entrada.
    // Separa al jugador local del resto y deja RemoteUsername/RemoteCharacter como el primer
    // remoto, para que el cooperativo de 2 se comporte exactamente igual que antes.
    public static void SetCoopPlayers(IList<RemotePlayerInfo> players, string localUsername)
    {
        RemotePlayers = new List<RemotePlayerInfo>();
        PlayerCount = players != null && players.Count > 0 ? players.Count : 1;
        LocalSlot = IsHost ? 0 : 1;

        if (players == null) return;
        for (int i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (player == null || string.IsNullOrEmpty(player.Username)) continue;
            player.Slot = i;
            if (player.Username == localUsername)
                LocalSlot = i;
            else
                RemotePlayers.Add(player);
        }
    }

    // Un jugador se ha ido de la partida: deja de contar para muerte/revive y escalado.
    public static void RemoveRemotePlayer(string username)
    {
        int removed = RemotePlayers.RemoveAll(p => p.Username == username);
        if (removed > 0 && PlayerCount > 1)
            PlayerCount -= removed;
    }

    public static void ClearCoopSession()
    {
        RoomId = "";
        pendingRemoteUsername = "";
        pendingRemoteCharacter = "";
        RemotePlayers = new List<RemotePlayerInfo>();
        LocalSlot = 0;
        PlayerCount = 1;
        IsHost = false;
    }
}
