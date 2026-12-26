#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

// Graba partida real en vertical (1080x1920, 30 fps) para los vídeos de redes (issue #346).
// Solo en el Editor: NeonStrike2D > Grabar partida para redes. Deja JPG por escena en Builds/captura.
// La nave la mueve un piloto automático por el mismo camino que el joystick; el resto es el juego tal cual.
public class GameplayCapture : MonoBehaviour
{
    public const string EditorFlag = "NeonStrikeCapture";
    private const string Folder = "Builds/captura";
    private const int Fps = 30, Width = 1080, Height = 1920;
    private const float ViewSize = 5.6f;

    private RenderTexture target;
    private Texture2D frame;
    private Camera view;
    private PlayerHealth player;
    private Joystick stick;
    private Transform boss;
    private IBoss bossInfo;
    private bool immortal = true;
    private bool fighting;
    private Rect? arena;
    private float bossHealth = 1f;
    private float side = 1f;
    private Vector2 smooth;
    private readonly List<string> log = new List<string>();

    private static readonly PropertyInfo StickDirection = typeof(Joystick).GetProperty("Direction");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!UnityEditor.SessionState.GetBool(EditorFlag, false)) return;
        UnityEditor.SessionState.SetBool(EditorFlag, false);
        var go = new GameObject("GameplayCapture");
        DontDestroyOnLoad(go);
        go.AddComponent<GameplayCapture>();
    }

    private IEnumerator Start()
    {
        if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
        Directory.CreateDirectory(Folder);
        target = new RenderTexture(Width, Height, 24);
        frame = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        BossEvents.OnBossSpawned += OnBoss;

        var levels = Resources.LoadAll<LevelData>("Levels").OrderBy(l => l.bossWave).ToList();
        foreach (LevelData level in levels.Where(l => l.bossWave > 0))
        {
            yield return Load(level, level.bossWave - 1);
            float limit = Time.realtimeSinceStartup + 40f;
            while (boss == null && Time.realtimeSinceStartup < limit) yield return null;
            if (boss == null) { log.Add($"{level.sceneName}: sin jefe"); continue; }
            limit = Time.realtimeSinceStartup + 20f;
            while (!fighting && Time.realtimeSinceStartup < limit) yield return null;
            yield return Record($"{level.bossWave:00}-{level.sceneName}-a", 7f);

            // Fase final del jefe y su muerte, con potenciadores.
            yield return Hurt(0.2f);
            PowerUps(true);
            yield return Record($"{level.bossWave:00}-{level.sceneName}-b", 9f, () => bossHealth <= 0f, 1.3f);
            yield return Hurt(0f);
        }

        LevelData hive = levels.First(l => l.sceneName == "DroneHive");
        yield return Load(hive, 36);
        PowerUps(true);
        yield return new WaitForSeconds(3f);
        yield return Record("oleada-DroneHive", 9f);

        LevelData core = levels.First(l => l.sceneName == "CoreChamber");
        yield return Load(core, core.bossWave - 1);
        float wait = Time.realtimeSinceStartup + 40f;
        while (boss == null && Time.realtimeSinceStartup < wait) yield return null;
        while (!fighting && Time.realtimeSinceStartup < wait) yield return null;
        immortal = false;
        yield return Record("muerte-CoreChamber", 14f, () => player == null || player.IsDead, 0.55f);

        BossEvents.OnBossSpawned -= OnBoss;
        Time.timeScale = 1f;
        File.WriteAllLines($"{Folder}/fin.txt", log);
        Debug.Log("[GameplayCapture] FIN");
        UnityEditor.EditorApplication.isPlaying = false;
    }

    private void OnBoss(IBoss spawned)
    {
        bossInfo = spawned;
        boss = ((MonoBehaviour)spawned).transform;
        bossHealth = 1f;
        fighting = false;
        spawned.OnCombatStarted += () => fighting = true;
        spawned.OnHealthChanged += value => bossHealth = value;
    }

    private IEnumerator Load(LevelData level, int wave)
    {
        Time.timeScale = 1f;
        boss = null;
        bossInfo = null;
        player = null;
        RunState.Clear();
        RunState.Capture(null, wave);
        SceneLoader.Load(level.sceneName);
        yield return null;
        yield return null;
        while (SceneManager.GetActiveScene().name != level.sceneName) yield return null;
        yield return null;

        player = FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None).First(p => !p.IsRemoteProxy);
        stick = FindFirstObjectByType<Joystick>();
        arena = PlayerController.FindArenaInner(SceneManager.GetActiveScene());
        // En el Editor el disparo espera una tecla; en el móvil es automático.
        typeof(WeaponController).GetField("requireFireKeyOnDesktop", BindingFlags.NonPublic | BindingFlags.Instance)
            .SetValue(player.GetComponent<WeaponController>(), false);
        GameObject copy = Instantiate(Camera.main.gameObject);
        copy.tag = "Untagged";
        Destroy(copy.GetComponent<AudioListener>());
        view = copy.GetComponent<Camera>();
        view.targetTexture = target;
        view.orthographicSize = ViewSize;
        view.aspect = (float)Width / Height;
    }

    // Disparo triple y arma pesada, los mismos potenciadores que se recogen jugando.
    private void PowerUps(bool active)
    {
        var weapon = player.GetComponent<WeaponController>();
        weapon.SetTripleShot(active, 15f);
        weapon.SetHeavyWeapon(active, 1.5f, 1);
    }

    // Baja la vida del jefe a base de golpes normales hasta la fracción pedida.
    private IEnumerator Hurt(float fraction)
    {
        float limit = Time.realtimeSinceStartup + 25f;
        while (boss != null && bossHealth > fraction && Time.realtimeSinceStartup < limit)
        {
            var body = boss.GetComponentInChildren<IDamageable>() ?? boss.GetComponentInParent<IDamageable>();
            body?.TakeDamage(3);
            yield return null;
        }
    }

    private IEnumerator Record(string scene, float seconds, Func<bool> stop = null, float tail = 0f)
    {
        string path = $"{Folder}/{scene}";
        Directory.CreateDirectory(path);
        Time.captureFramerate = Fps;
        int total = Mathf.RoundToInt(seconds * Fps), end = -1;
        for (int i = 0; i < total; i++)
        {
            yield return new WaitForEndOfFrame();
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            frame.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = previous;
            File.WriteAllBytes($"{path}/{i:0000}.jpg", frame.EncodeToJPG(93));
            if (end < 0 && stop != null && stop()) end = i + Mathf.RoundToInt(tail * Fps);
            if (end >= 0 && i >= end) break;
        }
        Time.captureFramerate = 0;
        log.Add($"{scene}: {Directory.GetFiles(path).Length} vida jefe {bossHealth:0.00}");
        File.WriteAllLines($"{Folder}/progreso.txt", log);
    }

    private void Update()
    {
        if (player == null || stick == null || player.IsDead) return;
        if (immortal) player.Heal(1000);
        StickDirection.SetValue(stick, Steer());
    }

    // Da vueltas al jefe (o al enemigo más cercano) sin salirse del encuadre y se aparta de las balas.
    private Vector2 Steer()
    {
        Vector2 me = player.transform.position;
        Transform focus = boss != null ? boss : NearestEnemy(me);
        Vector2 center = focus != null ? (Vector2)focus.position : me;
        Vector2 away = me - center;
        if (Mathf.Abs(away.x) > 2.2f) side = -Mathf.Sign(away.x);
        else if (UnityEngine.Random.value < 0.012f) side = -side;

        // En vertical, por el lado del jefe con más sitio. Sin inmortalidad, acaba yendo a por él.
        float middle = arena.HasValue ? arena.Value.center.y : center.y;
        Vector2 goal = immortal
            ? center + new Vector2(side * 1.9f, center.y >= middle ? -4.6f : 4.6f)
            : center + new Vector2(side * 1.2f, center.y >= middle ? -2f : 2f);
        Vector2 move = Vector2.ClampMagnitude(goal - me, 1f);
        foreach (Bullet bullet in FindObjectsByType<Bullet>(FindObjectsSortMode.None))
        {
            if (!bullet.name.Contains("Enemy") && !bullet.name.Contains("Boss")) continue;
            Vector2 gap = me - (Vector2)bullet.transform.position;
            if (gap.sqrMagnitude < 3f && gap.sqrMagnitude > 0.01f) move += gap.normalized * (1.2f / gap.magnitude);
        }
        smooth = Vector2.Lerp(smooth, Vector2.ClampMagnitude(move, 1f), 0.18f);
        return smooth;
    }

    private static Transform NearestEnemy(Vector2 from) =>
        FindObjectsByType<EnemyWaveMember>(FindObjectsSortMode.None)
            .OrderBy(e => ((Vector2)e.transform.position - from).sqrMagnitude).FirstOrDefault()?.transform;

    private void LateUpdate()
    {
        if (view == null || player == null) return;
        Vector3 focus = player.transform.position;
        if (boss != null) focus = Vector3.Lerp(focus, boss.position, 0.55f);
        Camera main = Camera.main;
        Vector3 at = view.transform.position;
        at.x = Mathf.Lerp(at.x, focus.x, 0.12f);
        if (Mathf.Abs(at.x - focus.x) > 4f) at.x = focus.x;
        float half = ViewSize * Width / Height;
        if (arena.HasValue) at.x = Mathf.Clamp(at.x, arena.Value.xMin + half - 0.6f, arena.Value.xMax - half + 0.6f);
        at.y = main != null ? main.transform.position.y : focus.y;
        view.transform.position = at;
    }
}
#endif
