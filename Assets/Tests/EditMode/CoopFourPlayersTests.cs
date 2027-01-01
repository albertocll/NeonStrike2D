using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// Cooperativo de 3-4 jugadores (issue #78): lista de sala, objetivos remotos, puntos de
// aparición, escalado y textos de la sala.
public class CoopFourPlayersTests
{
    private readonly List<GameObject> created = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (var go in created)
            if (go != null) Object.DestroyImmediate(go);
        created.Clear();
        PlayerTargets.Local = null;
        PlayerTargets.ClearRemotes();
        PlayerTargets.LocalDown = false;
        GameData.ClearCoopSession();
    }

    private Transform MakePlayer(string name, Vector2 position)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        created.Add(go);
        return go.transform;
    }

    private static List<RemotePlayerInfo> Players(params string[] names)
    {
        var players = new List<RemotePlayerInfo>();
        foreach (var name in names)
            players.Add(new RemotePlayerInfo(name, "Violet", players.Count));
        return players;
    }

    [Test]
    public void SetCoopPlayers_CuatroJugadores_SeparaLocalYRemotosEnOrden()
    {
        GameData.IsHost = false;
        GameData.SetCoopPlayers(Players("Ana", "Beto", "Cora", "Dario"), "Cora");

        Assert.AreEqual(4, GameData.PlayerCount);
        Assert.AreEqual(2, GameData.LocalSlot);
        Assert.AreEqual(3, GameData.RemotePlayers.Count);
        Assert.AreEqual("Ana", GameData.RemotePlayers[0].Username);
        Assert.AreEqual(0, GameData.RemotePlayers[0].Slot);
        Assert.AreEqual("Beto", GameData.RemotePlayers[1].Username);
        Assert.AreEqual("Dario", GameData.RemotePlayers[2].Username);
        Assert.AreEqual(3, GameData.RemotePlayers[2].Slot);
        // Compatibilidad de 2: RemoteUsername es el primer remoto.
        Assert.AreEqual("Ana", GameData.RemoteUsername);
    }

    [Test]
    public void SetCoopPlayers_DosJugadores_ComoSiempre()
    {
        GameData.IsHost = true;
        GameData.SetCoopPlayers(Players("Ana", "Beto"), "Ana");
        Assert.AreEqual(2, GameData.PlayerCount);
        Assert.AreEqual(0, GameData.LocalSlot);
        Assert.AreEqual(1, GameData.RemotePlayers.Count);
        Assert.AreEqual("Beto", GameData.RemoteUsername);
        Assert.AreEqual(1, GameData.RemotePlayers[0].Slot);

        GameData.IsHost = false;
        GameData.SetCoopPlayers(Players("Ana", "Beto"), "Beto");
        Assert.AreEqual(1, GameData.LocalSlot);
        Assert.AreEqual("Ana", GameData.RemoteUsername);
        Assert.AreEqual(0, GameData.RemotePlayers[0].Slot);
    }

    [Test]
    public void FormatoLegado_DosJugadores_DanoYMuerteSinNombre()
    {
        // Con 2, el cliente anterior a #78 solo entiende "cantidad" y "id+g".
        Assert.AreEqual("7", CoopEnemySync.FormatPlayerDamage(7, "Beto", 2));
        Assert.AreEqual("12g", CoopEnemySync.FormatDeath(12, true, "Beto", 2));
        Assert.AreEqual("12", CoopEnemySync.FormatDeath(12, false, "Beto", 2));

        // El formato con nombre solo sale con 3-4 jugadores.
        Assert.AreEqual("7,Beto", CoopEnemySync.FormatPlayerDamage(7, "Beto", 3));
        Assert.AreEqual("7,Beto", CoopEnemySync.FormatPlayerDamage(7, "Beto", 4));
        Assert.AreEqual("12gBeto", CoopEnemySync.FormatDeath(12, true, "Beto", 3));
        Assert.AreEqual("12gBeto", CoopEnemySync.FormatDeath(12, true, "Beto", 4));
        Assert.AreEqual("12", CoopEnemySync.FormatDeath(12, false, "Beto", 4));
        Assert.AreEqual("7", CoopEnemySync.FormatPlayerDamage(7, "", 3));
        Assert.AreEqual("12g", CoopEnemySync.FormatDeath(12, true, "", 3));
    }

    [Test]
    public void SetLegacyCoopPlayers_GameStartSinPlayers_PlayerCountDos()
    {
        // Servidor anterior a #78: GameStart sin players, solo user1/user2. Sin fijar
        // PlayerCount = 2, EveryoneDown nunca se cumpliría al caer los dos.
        GameData.IsHost = true;
        GameData.SetLegacyCoopPlayers("Ana", "Violet", "Beto", "Cyrus", "Ana");
        Assert.AreEqual(2, GameData.PlayerCount);
        Assert.AreEqual(0, GameData.LocalSlot);
        Assert.AreEqual(1, GameData.RemotePlayers.Count);
        Assert.AreEqual("Beto", GameData.RemoteUsername);
        Assert.AreEqual("Cyrus", GameData.RemoteCharacter);
        Assert.AreEqual(1, GameData.RemotePlayers[0].Slot);

        GameData.IsHost = false;
        GameData.SetLegacyCoopPlayers("Ana", "Violet", "Beto", "Cyrus", "Beto");
        Assert.AreEqual(2, GameData.PlayerCount);
        Assert.AreEqual(1, GameData.LocalSlot);
        Assert.AreEqual(1, GameData.RemotePlayers.Count);
        Assert.AreEqual("Ana", GameData.RemoteUsername);
        Assert.AreEqual("Violet", GameData.RemoteCharacter);
        Assert.AreEqual(0, GameData.RemotePlayers[0].Slot);
    }

    [Test]
    public void RemoveRemotePlayer_DescuentaDelTotal()
    {
        GameData.SetCoopPlayers(Players("Ana", "Beto", "Cora"), "Ana");
        GameData.RemoveRemotePlayer("Cora");
        Assert.AreEqual(2, GameData.PlayerCount);
        Assert.AreEqual(1, GameData.RemotePlayers.Count);
        GameData.RemoveRemotePlayer("Nadie");
        Assert.AreEqual(2, GameData.PlayerCount);
    }

    [Test]
    public void PlayerTargets_TresRemotos_NearestEIsPlayerPorNombre()
    {
        PlayerTargets.Local = MakePlayer("Local", new Vector2(10f, 0f));
        var ana = MakePlayer("Ana", new Vector2(6f, 0f));
        var beto = MakePlayer("Beto", new Vector2(2f, 0f));
        var cora = MakePlayer("Cora", new Vector2(-4f, 0f));
        PlayerTargets.RegisterRemote("Ana", ana);
        PlayerTargets.RegisterRemote("Beto", beto);
        PlayerTargets.RegisterRemote("Cora", cora);

        Assert.AreEqual(3, PlayerTargets.RemoteCount);
        Assert.AreSame(beto, PlayerTargets.Nearest(Vector2.zero, PlayerTargets.Local));
        Assert.IsTrue(PlayerTargets.IsPlayer(cora));

        // Beto fuera de combate: los enemigos van a por el siguiente más cercano vivo.
        PlayerTargets.SetRemoteDown("Beto", true);
        Assert.AreSame(cora, PlayerTargets.Nearest(new Vector2(-3f, 0f), PlayerTargets.Local));
        Assert.IsFalse(PlayerTargets.IsPlayer(beto), "Al caido no se le hace dano");
        Assert.IsFalse(PlayerTargets.AllRemotesDown);

        PlayerTargets.SetRemoteDown("Ana", true);
        PlayerTargets.SetRemoteDown("Cora", true);
        Assert.IsTrue(PlayerTargets.AllRemotesDown);
        Assert.IsNull(PlayerTargets.FirstAliveRemote());

        // Si uno se va, deja de contar.
        PlayerTargets.UnregisterRemote("Cora");
        Assert.AreEqual(2, PlayerTargets.RemoteCount);
        Assert.IsNull(PlayerTargets.RemoteOf("Cora"));
    }

    [Test]
    public void SpawnPosition_CuatroPuntosSinSolaparYDosPrimerosExactos()
    {
        var go = new GameObject("Spawner");
        go.SetActive(false);
        created.Add(go);
        var spawner = go.AddComponent<PlayerSpawner>();
        var local = MakePlayer("SpawnLocal", new Vector2(0f, 0f));
        var remote = MakePlayer("SpawnRemote", new Vector2(3f, 0f));
        var type = typeof(PlayerSpawner);
        type.GetField("spawnPointLocal", BindingFlags.NonPublic | BindingFlags.Instance)
            .SetValue(spawner, local);
        type.GetField("spawnPointRemote", BindingFlags.NonPublic | BindingFlags.Instance)
            .SetValue(spawner, remote);

        Assert.AreEqual(new Vector3(0f, 0f, 0f), spawner.SpawnPosition(0));
        Assert.AreEqual(new Vector3(3f, 0f, 0f), spawner.SpawnPosition(1));
        Assert.AreEqual(new Vector3(-3f, 0f, 0f), spawner.SpawnPosition(2));
        Assert.AreEqual(new Vector3(6f, 0f, 0f), spawner.SpawnPosition(3));

        var positions = new HashSet<Vector3>();
        for (int slot = 0; slot < 4; slot++)
            Assert.IsTrue(positions.Add(spawner.SpawnPosition(slot)), "Puntos de aparicion repetidos");
    }

    [Test]
    public void CoopScaling_ConDosNoCambiaNadaYConTresOCuatroEscala()
    {
        Assert.AreEqual(1f, CoopScaling.Factor(1));
        Assert.AreEqual(1f, CoopScaling.Factor(2));
        Assert.AreEqual(1.5f, CoopScaling.Factor(3));
        Assert.AreEqual(2f, CoopScaling.Factor(4));

        Assert.AreEqual(10, CoopScaling.EnemiesForWave(10, 2));
        Assert.AreEqual(15, CoopScaling.EnemiesForWave(10, 3));
        Assert.AreEqual(20, CoopScaling.EnemiesForWave(10, 4));
        Assert.AreEqual(3000, CoopScaling.BossHealth(3000, 2));
        Assert.AreEqual(4500, CoopScaling.BossHealth(3000, 3));
        Assert.AreEqual(6000, CoopScaling.BossHealth(3000, 4));
    }

    [Test]
    public void PlayerState_LlevaElNombreDelEmisor()
    {
        var state = new PlayerState
        {
            kind = PlayerState.PositionKind,
            u = "Cora",
            x = 1.5f,
            y = -2f,
            dx = 1f,
            dy = 0f
        };
        var roundTrip = JsonUtility.FromJson<PlayerState>(JsonUtility.ToJson(state));
        Assert.AreEqual("pos", roundTrip.kind);
        Assert.AreEqual("Cora", roundTrip.u);
        Assert.AreEqual(1.5f, roundTrip.x);
    }

    [Test]
    public void TextosDeSala_OrbitronioSoloLetrasMinusculasEnEspanolEIngles()
    {
        string[] keys =
        {
            "friends.room", "friends.pending", "friends.inRoom",
            "friends.start", "friends.cancel", "friends.leave"
        };
        foreach (var key in keys)
        {
            foreach (var language in new[] { LanguageManager.Language.Spanish, LanguageManager.Language.English })
            {
                Assert.IsTrue(LocalizedTexts.TryGet(key, language, out var text), key + " sin texto");
                foreach (char c in text)
                    Assert.IsTrue((c >= 'a' && c <= 'z') || c == ' ',
                        key + " tiene un caracter que Orbitronio no pinta: " + text);
            }
        }
    }

    [Test]
    public void TextosDeSala_RobotoEnEspanolEIngles()
    {
        string[] keys =
        {
            "mp.lobbyStarted", "mp.inviteCancelled", "mp.roomCancelled", "mp.roomFull",
            "mp.alreadyInvited", "mp.roomClosed", "mp.playerLeft", "mp.waitingHost"
        };
        foreach (var key in keys)
        {
            Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.Spanish, out var es), key);
            Assert.IsTrue(LocalizedTexts.TryGet(key, LanguageManager.Language.English, out var en), key);
            Assert.IsNotEmpty(es);
            Assert.IsNotEmpty(en);
            Assert.AreNotEqual(es, en, key + " sin traducir");
        }
    }
}
