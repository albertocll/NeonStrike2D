using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class PlayerSpawner : MonoBehaviour
{
    [SerializeField] private CharacterData[] characters;
    [SerializeField] private Transform spawnPointLocal;
    [SerializeField] private Transform spawnPointRemote;
    // Puntos del tercer y cuarto jugador (#78). Si la escena no los tiene, se calculan
    // prolongando la fila de los dos primeros, sin tocar las escenas.
    [SerializeField] private Transform spawnPointThird;
    [SerializeField] private Transform spawnPointFourth;
    [SerializeField] private string roomId;

    // Una copia por jugador remoto, por nombre (#78). _remotePlayer es la primera, como antes.
    private readonly Dictionary<string, GameObject> _remotePlayers = new Dictionary<string, GameObject>();
    private GameObject _remotePlayer;

    void Awake()
    {
        roomId = GameData.RoomId;
        PlayerTargets.Local = null;
        PlayerTargets.ClearRemotes();
        PlayerTargets.LocalDown = false;
        SpawnLocalPlayer();

        if (GameData.RemotePlayers.Count > 0)
        {
            foreach (var remote in GameData.RemotePlayers)
                SpawnRemotePlayer(remote.Character, remote.Username, remote.Slot);
        }
        else if (!string.IsNullOrEmpty(GameData.RemoteCharacter))
        {
            // Servidor anterior a #78 o partida de 2 sin lista: un solo remoto, como siempre.
            SpawnRemotePlayer(GameData.RemoteCharacter);
        }

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnReceiveGameState += OnReceiveGameState;
            NetworkManager.Instance.OnPlayerLeft += OnPlayerLeft;
            NetworkManager.Instance.OnPlayerJoined += OnPlayerJoined;
        }

        // Enemigos compartidos en cooperativo: el anfitrion los simula y los invitados ven copias (#206).
        if (GameData.IsCoop)
            gameObject.AddComponent<CoopEnemySync>().Init(roomId);
    }

    private void OnDestroy()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnReceiveGameState -= OnReceiveGameState;
            NetworkManager.Instance.OnPlayerLeft -= OnPlayerLeft;
            NetworkManager.Instance.OnPlayerJoined -= OnPlayerJoined;
        }
    }

    // Posición de este jugador en la sala: con lista del servidor manda LocalSlot; sin ella,
    // anfitrión en el punto local e invitado en el remoto, como en el cooperativo de 2.
    private int LocalSlot()
    {
        if (GameData.PlayerCount > 1) return GameData.LocalSlot;
        if (string.IsNullOrEmpty(GameData.RoomId)) return 0;
        return GameData.IsHost ? 0 : 1;
    }

    // Punto de aparición por posición en la sala. Las posiciones 0 y 1 son exactamente los
    // puntos de siempre; la 2 y la 3 prolongan la fila a la misma distancia, sin solaparse.
    public Vector3 SpawnPosition(int slot)
    {
        Vector3 local = spawnPointLocal != null ? spawnPointLocal.position : transform.position;
        Vector3 remote = spawnPointRemote != null ? spawnPointRemote.position : local + Vector3.right * 3f;
        switch (slot)
        {
            case 0: return local;
            case 1: return remote;
            case 2:
                if (spawnPointThird != null) return spawnPointThird.position;
                return local - (remote - local);
            default:
                if (spawnPointFourth != null) return spawnPointFourth.position;
                return remote + (remote - local) * (slot - 2);
        }
    }

    private void SpawnLocalPlayer()
    {
        string selected = GameData.SelectedCharacter;
        Vector3 spawnPos = SpawnPosition(LocalSlot());

        foreach (var data in characters)
        {
            if (data.characterName == selected)
            {
                GameObject player = Instantiate(data.prefab, spawnPos, Quaternion.identity);
                player.transform.localScale = data.scale;

                var health = player.GetComponent<PlayerHealth>();
                if (health) health.Init(data.maxHealth);

                var controller = player.GetComponent<PlayerController>();
                if (controller) controller.Init(data.speed, data.damage, data.characterName);

                var weapon = player.GetComponent<WeaponController>();
                if (weapon) weapon.SetBulletSprite(data.bulletSprite, data.bulletScale);

                var anim = player.GetComponentInChildren<Animator>();
                if (anim && data.animatorController)
                    anim.runtimeAnimatorController = data.animatorController;

                // Skin equipada (issue #115). El sprite del cuerpo es el de la raíz del prefab.
                SkinLook.Apply(player.GetComponent<SpriteRenderer>(), data.characterName);

                var sync = player.AddComponent<PlayerSync>();
                sync.Init(roomId, true);
                PlayerTargets.Local = player.transform;

                PlayerPickupRange.Create(player);

                var nameText = player.GetComponentInChildren<TMP_Text>();
                if (nameText != null) nameText.text = GameData.Username;

                var healthUI = FindFirstObjectByType<PlayerHealthUI>(FindObjectsInactive.Include);
                if (healthUI != null) healthUI.playerHealth = health;

                return;
            }
        }
    }

    // Compatibilidad: el único remoto del cooperativo de 2.
    private void SpawnRemotePlayer(string character)
    {
        SpawnRemotePlayer(character, GameData.RemoteUsername, GameData.IsHost ? 1 : 0);
    }

    private void SpawnRemotePlayer(string character, string username, int slot)
    {
        if (!string.IsNullOrEmpty(username) && _remotePlayers.ContainsKey(username)) return;
        Vector3 spawnPos = SpawnPosition(slot);

        foreach (var data in characters)
        {
            if (data.characterName == character)
            {
                GameObject remote = Instantiate(data.prefab, spawnPos, Quaternion.identity);
                remote.transform.localScale = data.scale;

                // Los enemigos del anfitrion tambien atacan a esta copia; el dano se reenvia a su dueño (#206).
                var remoteHealth = remote.GetComponent<PlayerHealth>();
                if (remoteHealth != null) remoteHealth.MakeRemoteProxy(username);

                remote.tag = "Untagged";

                var anim = remote.GetComponentInChildren<Animator>();
                if (anim && data.animatorController)
                    anim.runtimeAnimatorController = data.animatorController;

                var sync = remote.AddComponent<PlayerSync>();
                sync.Init(roomId, false);

                var nameText = remote.GetComponentInChildren<TMP_Text>();
                if (nameText != null) nameText.text = username;

                if (!string.IsNullOrEmpty(username))
                {
                    _remotePlayers[username] = remote;
                    PlayerTargets.RegisterRemote(username, remote.transform);
                }
                if (_remotePlayer == null)
                    _remotePlayer = remote;

                return;
            }
        }
    }

    private void OnPlayerJoined(string username, int count, string character)
    {
        // Solo se crea la copia si ese jugador estaba en la lista de la partida y faltaba su nave.
        if (string.IsNullOrEmpty(username) || _remotePlayers.ContainsKey(username)) return;
        foreach (var remote in GameData.RemotePlayers)
        {
            if (remote.Username == username)
            {
                SpawnRemotePlayer(remote.Character, remote.Username, remote.Slot);
                return;
            }
        }
    }

    private void OnPlayerLeft(string username)
    {
        // Servidor anterior a #78: no dice quién se ha ido; si solo hay un remoto, es ese.
        if ((string.IsNullOrEmpty(username) || username == "opponent") && _remotePlayers.Count == 1)
        {
            foreach (var key in _remotePlayers.Keys) username = key;
        }

        if (!string.IsNullOrEmpty(username) && _remotePlayers.TryGetValue(username, out var remote))
        {
            _remotePlayers.Remove(username);
            PlayerTargets.UnregisterRemote(username);
            if (_remotePlayer == remote)
            {
                _remotePlayer = null;
                foreach (var other in _remotePlayers.Values) { _remotePlayer = other; break; }
            }
            Destroy(remote);
            GameData.RemoveRemotePlayer(username);
            if (CoopEnemySync.Instance != null) CoopEnemySync.Instance.OnRemoteLeft(username);
        }
        else if (_remotePlayer != null && _remotePlayers.Count == 0)
        {
            Destroy(_remotePlayer);
            _remotePlayer = null;
        }
    }

    private void OnReceiveGameState(string stateJson)
    {
        var state = JsonUtility.FromJson<PlayerState>(stateJson);
        if (state == null || state.kind != PlayerState.PositionKind) return;

        GameObject remote = null;
        if (!string.IsNullOrEmpty(state.u))
            _remotePlayers.TryGetValue(state.u, out remote);
        else if (_remotePlayers.Count == 1)
        {
            // Cliente anterior a #78: no manda su nombre y solo puede ser el único remoto.
            foreach (var only in _remotePlayers.Values) remote = only;
        }
        else
        {
            remote = _remotePlayer;
        }
        if (remote == null) return;

        var sync = remote.GetComponent<PlayerSync>();
        if (sync != null)
        {
            sync.SetTargetPosition(new Vector2(state.x, state.y));
            sync.SetTargetFacing(new Vector2(state.dx, state.dy)); // (0,0) de un cliente anterior: se ignora
        }
    }
}

[System.Serializable]
public class PlayerState
{
    public const string PositionKind = "pos";

    public string kind;
    // Nombre del jugador que manda su posición (#78); vacío en clientes anteriores.
    public string u;
    public float x;
    public float y;
    public float dx;
    public float dy;
}
