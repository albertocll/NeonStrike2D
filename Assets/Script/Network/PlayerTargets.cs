using System.Collections.Generic;
using UnityEngine;

// Jugadores a los que pueden atacar los enemigos (issue #206). En solitario solo esta el local;
// en cooperativo el anfitrion simula los enemigos y estos atacan tambien a las copias de los
// invitados, cuyo PlayerHealth reenvia el dano por la red (PlayerHealth.MakeRemoteProxy).
// Con 3-4 jugadores (issue #78) hay una copia por invitado, identificada por su nombre.
public static class PlayerTargets
{
    public static Transform Local { get; set; }

    // Fuera de combate en cooperativo (#296): los enemigos no los persiguen ni les hacen dano.
    public static bool LocalDown { get; set; }

    private static readonly Dictionary<string, Transform> Remotes = new Dictionary<string, Transform>();
    private static readonly HashSet<string> DownRemotes = new HashSet<string>();

    // Compatibilidad con el cooperativo de 2: la primera copia remota registrada.
    private static Transform legacyRemote;
    private static bool legacyRemoteDown;

    public static Transform Remote
    {
        get
        {
            if (legacyRemote != null) return legacyRemote;
            foreach (var remote in Remotes.Values)
                if (remote != null) return remote;
            return null;
        }
        set
        {
            legacyRemote = value;
            if (value == null) legacyRemoteDown = false;
        }
    }

    public static bool RemoteDown
    {
        get => legacyRemoteDown || (Remotes.Count == 1 && DownRemotes.Count == 1);
        set
        {
            legacyRemoteDown = value;
            if (Remotes.Count == 1)
            {
                foreach (var username in Remotes.Keys)
                    SetRemoteDown(username, value);
            }
        }
    }

    public static int RemoteCount => Remotes.Count + (legacyRemote != null ? 1 : 0);

    public static void RegisterRemote(string username, Transform remote)
    {
        if (string.IsNullOrEmpty(username) || remote == null) return;
        Remotes[username] = remote;
    }

    public static void UnregisterRemote(string username)
    {
        if (string.IsNullOrEmpty(username)) return;
        Remotes.Remove(username);
        DownRemotes.Remove(username);
    }

    public static Transform RemoteOf(string username) =>
        !string.IsNullOrEmpty(username) && Remotes.TryGetValue(username, out var remote) ? remote : null;

    public static void SetRemoteDown(string username, bool down)
    {
        if (string.IsNullOrEmpty(username)) return;
        if (down) DownRemotes.Add(username);
        else DownRemotes.Remove(username);
    }

    public static bool IsRemoteDown(string username) =>
        !string.IsNullOrEmpty(username) && DownRemotes.Contains(username);

    // Todos los remotos fuera de combate (sin contar al local).
    public static bool AllRemotesDown
    {
        get
        {
            if (legacyRemote != null && !legacyRemoteDown) return false;
            foreach (var username in Remotes.Keys)
                if (!DownRemotes.Contains(username)) return false;
            return RemoteCount > 0;
        }
    }

    public static IEnumerable<KeyValuePair<string, Transform>> AllRemotes => Remotes;

    // Primera copia remota que sigue en combate, para recompensas con imán y similares.
    public static Transform FirstAliveRemote()
    {
        if (legacyRemote != null && !legacyRemoteDown) return legacyRemote;
        foreach (var pair in Remotes)
            if (pair.Value != null && !DownRemotes.Contains(pair.Key)) return pair.Value;
        return null;
    }

    public static void ClearRemotes()
    {
        Remotes.Clear();
        DownRemotes.Clear();
        legacyRemote = null;
        legacyRemoteDown = false;
    }

    // Sustituye a CompareTag("Player") donde se hace dano: las copias de los invitados no llevan
    // la etiqueta (si la llevaran recogerian consumibles y FindGameObjectWithTag podria devolverlas).
    public static bool IsPlayer(Component c)
    {
        if (c.CompareTag("Player")) return true;
        if (legacyRemote != null && !legacyRemoteDown && c.transform.IsChildOf(legacyRemote)) return true;
        foreach (var pair in Remotes)
            if (pair.Value != null && !DownRemotes.Contains(pair.Key) && c.transform.IsChildOf(pair.Value))
                return true;
        return false;
    }

    // El jugador mas cercano a from que no este fuera de combate; si no hay ninguno, el objetivo que ya tenia.
    public static Transform Nearest(Vector2 from, Transform current)
    {
        Transform best = Local != null && !LocalDown ? Local : null;
        if (legacyRemote != null && !legacyRemoteDown
            && (best == null || SqrDist(legacyRemote, from) < SqrDist(best, from)))
            best = legacyRemote;
        foreach (var pair in Remotes)
        {
            if (pair.Value == null || DownRemotes.Contains(pair.Key)) continue;
            if (best == null || SqrDist(pair.Value, from) < SqrDist(best, from))
                best = pair.Value;
        }
        return best != null ? best : current;
    }

    private static float SqrDist(Transform t, Vector2 from) => ((Vector2)t.position - from).sqrMagnitude;
}
