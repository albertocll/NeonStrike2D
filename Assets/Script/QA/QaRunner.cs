#if NEONSTRIKE_QA || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Prueba automática del juego en un móvil. Solo existe en la compilación de prueba
// (símbolo NEONSTRIKE_QA): recorre los menús en los dos idiomas, una partida y la muerte
// contra cada jefe, y deja capturas y un informe en persistentDataPath/qa.
// En el Editor se lanza desde NeonStrike2D > Prueba automática en el Editor (Builds/qa).
public class QaRunner : MonoBehaviour
{
    public const string EditorFlag = "NeonStrikeQa";
    private const float SceneTimeout = 30f;

    private readonly List<string> report = new List<string>();
    private string folder;
    private int shots;
    private int failures;
    private int exceptions;
    private bool finished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
#if UNITY_EDITOR
        if (!UnityEditor.SessionState.GetBool(EditorFlag, false)) return;
        UnityEditor.SessionState.SetBool(EditorFlag, false);
#endif
        var go = new GameObject("QaRunner");
        DontDestroyOnLoad(go);
        go.AddComponent<QaRunner>();
    }

    private void Awake()
    {
#if UNITY_EDITOR
        folder = "Builds/qa";
#else
        folder = Path.Combine(Application.persistentDataPath, "qa");
#endif
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Application.logMessageReceived += OnLog;
    }

    private void OnDestroy() => Application.logMessageReceived -= OnLog;

    private IEnumerator Start()
    {
        Note($"INFO {SystemInfo.deviceModel} {Screen.width}x{Screen.height} {SystemInfo.operatingSystem} v{Application.version}");
        var original = LanguageManager.Current;

        foreach (LanguageManager.Language language in Enum.GetValues(typeof(LanguageManager.Language)))
            yield return Safe($"menús {language}", Menus(language));

        foreach (LanguageManager.Language language in Enum.GetValues(typeof(LanguageManager.Language)))
            yield return Safe($"partida {language}", DeathWithBack(language));

        foreach (string character in new[] { "Violet", "Cyrus", "Atlas", "Nyx" })
            yield return Safe($"skin {character}", PlayWithSkin(character));

        foreach (LevelData level in LevelManager.Levels)
            if (level.bossPrefab != null)
                yield return Safe($"jefe {level.sceneName}", BossDeath(level));

        LanguageManager.SetLanguage(original);
        Check("sin excepciones durante la prueba", exceptions == 0);
        Note($"FIN fallos={failures}");
        File.WriteAllLines(Path.Combine(folder, "informe.txt"), report);
        finished = true;
        yield return new WaitForSecondsRealtime(30f);
        Finish();
    }

    // Si un bloque falla, se apunta y la prueba sigue con el siguiente.
    private IEnumerator Safe(string block, IEnumerator routine)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(routine);
        while (stack.Count > 0)
        {
            object current;
            try
            {
                if (!stack.Peek().MoveNext())
                {
                    stack.Pop();
                    continue;
                }
                current = stack.Peek().Current;
            }
            catch (Exception e)
            {
                Check($"{block}: {e.GetType().Name} {e.Message}", false);
                Debug.LogWarning($"[QA] {e}");
                yield break;
            }

            if (current is IEnumerator nested && !(current is CustomYieldInstruction)) stack.Push(nested);
            else yield return current;
        }
    }

    private IEnumerator Menus(LanguageManager.Language language)
    {
        string tag = language.ToString().ToLowerInvariant();

        LanguageManager.SetLanguage(language);
        SceneLoader.Load("MainMenu");
        yield return LoadingLegends(tag);
        yield return WaitScene("MainMenu");

        var menu = FindFirstObjectByType<MenuManager>();
        yield return Screenshot($"{tag}-menu");
        menu.AbrirOpciones();
        yield return Screenshot($"{tag}-opciones");
        menu.AbrirRegister();
        yield return Screenshot($"{tag}-registro");
        menu.AbrirSalir();
        yield return Screenshot($"{tag}-salir");
        menu.AbrirLogin();
        yield return Screenshot($"{tag}-login");

        FindFirstObjectByType<ChooseUsernamePanel>()?.ShowAsync(new LoginResponse { username = "Player" });
        yield return Screenshot($"{tag}-elegir-nombre");

        SceneLoader.Load("CharacterSelect");
        yield return WaitScene("CharacterSelect");
        var select = FindFirstObjectByType<CharacterSelectController>();
        select.ShowDiamonds(1250); // sin sesión no hay saldo: se enseña uno de prueba
        yield return Screenshot($"{tag}-personajes");
        select.ClickViolet();
        yield return Screenshot($"{tag}-violet");
        select.ClickCyrus();
        yield return Screenshot($"{tag}-cyrus");
        select.ClickNyx();
        yield return Screenshot($"{tag}-nyx");
        select.ClickAtlas();
        yield return Screenshot($"{tag}-atlas");
        select.CloseAllCharacterPanels();

        GameObject friends = FindInScene("FriendsPanel");
        if (friends != null)
        {
            friends.SetActive(true);
            yield return Screenshot($"{tag}-amigos");
            friends.SetActive(false);
        }

        select.OpenShop(); // sin sesión no hay catálogo: primero el aviso y luego uno de prueba
        yield return Screenshot($"{tag}-tienda-sin-sesion");
        SkinShop.Use(TestShop());
        SkinShop.Equip("violet", "violet-2");
        yield return Screenshot($"{tag}-tienda");

        // El primer toque en comprar solo pide confirmación.
        var buy = FindInScene("Skin_violet-1").GetComponentInChildren<UnityEngine.UI.Button>();
        buy.onClick.Invoke();
        Check($"comprar pide confirmación ({tag})",
            buy.GetComponentInChildren<TMP_Text>().text == LanguageManager.Get("shop.confirm") && !SkinShop.Owns("violet-1"));
        yield return Screenshot($"{tag}-tienda-confirmar");
        FindInScene("SkinShopPanel")?.GetComponent<SkinShopController>().Close();
        yield return Screenshot($"{tag}-personajes-con-skin");
        SkinShop.Equip("violet", "");
    }

    // Catálogo como el del servidor: la primera skin de cada personaje sin comprar y la segunda comprada.
    private static ShopSkinsResponse TestShop() => new()
    {
        diamonds = 1250,
        skins = new[] { "violet", "cyrus", "atlas", "nyx" }.SelectMany(c => new[]
        {
            new ShopSkinDto { id = $"{c}-1", character = c, price = 150, owned = false },
            new ShopSkinDto { id = $"{c}-2", character = c, price = 400, owned = true },
        }).ToArray()
    };

    // Una partida corta con cada personaje y su skin puesta: la nave tiene que llevar el material.
    private IEnumerator PlayWithSkin(string character)
    {
        string id = character.ToLowerInvariant();
        SkinShop.Use(TestShop());
        SkinShop.Equip(id, $"{id}-2");
        GameData.SelectedCharacter = character;
        LevelManager.StartNewRun();
        yield return WaitScene(LevelManager.FirstLevel.sceneName);
        PlayerHealth player = LocalPlayer();
        if (player != null) player.SetInvulnerable(true);
        yield return new WaitForSecondsRealtime(3f);
        var ship = player != null ? player.GetComponent<SpriteRenderer>() : null;
        Check($"{character} juega con su skin", ship != null && ship.sharedMaterial.name.StartsWith($"Skin_{id}-2"));
        yield return Screenshot($"partida-skin-{id}");
        SkinShop.Equip(id, "");
        GameData.SelectedCharacter = "Violet";
    }

    // Las tres leyendas de la pantalla de carga, con el tiempo parado para que no pase al menú.
    private IEnumerator LoadingLegends(string tag)
    {
        yield return null;
        yield return null;
        Time.timeScale = 0f;
        string[] legends = { "CollectiblesLegend", "PowerUpsLegend", "DashLegend" };
        foreach (string shown in legends)
        {
            foreach (string legend in legends) FindInScene(legend)?.SetActive(legend == shown);
            yield return Screenshot($"{tag}-carga-{shown}");
        }
        Time.timeScale = 1f;
    }

    private IEnumerator DeathWithBack(LanguageManager.Language language)
    {
        string tag = language.ToString().ToLowerInvariant();
        LanguageManager.SetLanguage(language);
        GameData.SelectedCharacter = "Violet";
        LevelManager.StartNewRun();
        yield return WaitScene(LevelManager.FirstLevel.sceneName);
        // La nave no se mueve: sin esto, a veces muere antes de llegar a probar la pausa.
        PlayerHealth player = LocalPlayer();
        if (player != null) player.SetInvulnerable(true);
        yield return new WaitForSecondsRealtime(6f);
        yield return Screenshot($"{tag}-partida");

        var pause = FindFirstObjectByType<PauseUI>();
        yield return PressBack();
        Check("atrás abre la pausa", pause.IsPaused && Time.timeScale == 0f);
        yield return Screenshot($"{tag}-pausa");
        yield return PressBack();
        Check("atrás cierra la pausa", !pause.IsPaused && Time.timeScale == 1f);

        yield return FightAndCombo(player, tag);

        yield return Kill();
        yield return Screenshot($"{tag}-ranking");
        yield return PressBack();
        yield return PressBack();
        Check("atrás no reanuda tras morir", Time.timeScale == 0f && !pause.IsPaused);

        var ranking = FindFirstObjectByType<RankingUI>(FindObjectsInactive.Include);
        if (ranking != null) ranking.Hide();
        FindFirstObjectByType<GameOverUI>(FindObjectsInactive.Include)?.ShowDiamonds(12, 1262);
        yield return Screenshot($"{tag}-fin-de-partida");
    }

    // Combate real hasta la primera baja y, después, el combo en su tope.
    private IEnumerator FightAndCombo(PlayerHealth player, string tag)
    {
        var weapon = player != null ? player.GetComponent<WeaponController>() : null;
        if (weapon == null || ScoreManager.Instance == null) yield break;
        // En el Editor el disparo espera una tecla; en el móvil es automático.
        typeof(WeaponController).GetField("requireFireKeyOnDesktop",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(weapon, false);

        float limit = Time.realtimeSinceStartup + 25f;
        while (ScoreManager.Instance.CurrentScore == 0 && Time.realtimeSinceStartup < limit) yield return null;
        Check("abatir a un enemigo da puntos", ScoreManager.Instance.CurrentScore > 0);

        for (int i = 0; i < 12; i++) ScoreManager.Instance.AddKillScore(10);
        yield return Screenshot($"{tag}-combo");
    }

    private IEnumerator BossDeath(LevelData level)
    {
        RunState.Clear();
        RunState.Capture(null, level.bossWave - 1);
        SceneLoader.Load(level.sceneName);
        yield return WaitScene(level.sceneName);

        bool spawned = false;
        Action<IBoss> onSpawn = _ => spawned = true;
        BossEvents.OnBossSpawned += onSpawn;
        float limit = Time.realtimeSinceStartup + 15f;
        while (!spawned && Time.realtimeSinceStartup < limit) yield return null;
        BossEvents.OnBossSpawned -= onSpawn;
        Check($"{level.sceneName}: aparece el jefe", spawned);

        yield return new WaitForSecondsRealtime(3f);
        yield return Screenshot($"jefe-{level.sceneName}");
        yield return Kill();
        yield return Screenshot($"jefe-{level.sceneName}-ranking");

        // La barra del jefe se reconoce por su slider: tras morir no debe quedar ninguno a la vista.
        var bar = FindFirstObjectByType<BossHealthBarUI>(FindObjectsInactive.Include);
        bool visible = false;
        if (bar != null)
        {
            var field = typeof(BossHealthBarUI).GetField("panel",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var panel = field?.GetValue(bar) as GameObject;
            visible = panel != null && panel.activeInHierarchy;
        }
        Check($"{level.sceneName}: la barra del jefe se oculta al morir", !visible);
    }

    private IEnumerator Kill()
    {
        PlayerHealth player = LocalPlayer();
        if (player == null)
        {
            Check("hay jugador en la escena", false);
            yield break;
        }

        float limit = Time.realtimeSinceStartup + 10f;
        while (!player.IsDead && Time.realtimeSinceStartup < limit)
        {
            player.SetInvulnerable(false);
            player.TakeDamage(99999);
            yield return null;
        }
        while (Time.timeScale != 0f && Time.realtimeSinceStartup < limit) yield return null;
        Check("morir para el juego", player.IsDead && Time.timeScale == 0f);
        yield return new WaitForSecondsRealtime(1f);
    }

    private IEnumerator WaitScene(string scene)
    {
        // La carga pedida empieza en el frame siguiente: sin esperar, valdría la escena anterior.
        yield return null;
        yield return null;
        float limit = Time.realtimeSinceStartup + SceneTimeout;
        while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartup < limit) yield return null;
        Check($"carga {scene}", SceneManager.GetActiveScene().name == scene);
        yield return new WaitForSecondsRealtime(1f);
    }

    private IEnumerator Screenshot(string shot)
    {
        yield return new WaitForSecondsRealtime(0.8f);
        CheckTexts(shot);
        yield return new WaitForEndOfFrame();
        Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(folder, $"{++shots:00}-{shot}.png"), image.EncodeToPNG());
        Destroy(image);
    }

    // Textos que no caben en su caja. Es un aviso y no un fallo: a veces se desbordan a propósito.
    private void CheckTexts(string shot)
    {
        foreach (TMP_Text text in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
        {
            if (string.IsNullOrWhiteSpace(text.text) || !(text is TextMeshProUGUI)) continue;
            Rect rect = text.rectTransform.rect;
            if (rect.width <= 0f || text.textBounds.size.x <= rect.width + 2f) continue;
            Note($"AVISO {shot}: \"{text.text}\" no cabe en {text.transform.parent?.name}/{text.name}");
        }
        CheckGlyphs(shot);
        CheckAlignment(shot);
    }

    // Letras que la fuente no tiene (saldrían como símbolos raros) y fuentes que no son del juego.
    private void CheckGlyphs(string shot)
    {
        foreach (TMP_Text text in FindObjectsByType<TMP_Text>(FindObjectsSortMode.None))
        {
            if (string.IsNullOrWhiteSpace(text.text) || text.font == null) continue;
            string where = $"{text.transform.parent?.name}/{text.name}";
            if (!text.font.name.Contains("Orbitronio") && !text.font.name.Contains("Roboto"))
                Fail($"{shot}: {where} usa la fuente {text.font.name}");
            string missing = new string(text.GetParsedText()
                .Where(c => c > ' ' && c != '\u200B' && c != '\u00A0' && !text.font.HasCharacter(c, true, true)).Distinct().ToArray());
            if (missing.Length > 0) Fail($"{shot}: {where} no puede pintar \"{missing}\"");

            // Orbitronio dibuja planetas en los signos y adornos en las mayúsculas: solo a-z, menos el logo.
            if (text.name == "TitleNeonStrike") continue;
            string odd = new string(text.textInfo.characterInfo.Take(text.textInfo.characterCount)
                .Where(c => c.isVisible && c.fontAsset != null && c.fontAsset.name.Contains("Orbitronio") && (c.character < 'a' || c.character > 'z'))
                .Select(c => c.character).Distinct().ToArray());
            if (odd.Length > 0) Fail($"{shot}: {where} pinta \"{odd}\" en Orbitronio");
        }
    }

    // Texto centrado en su botón y etiqueta a la altura de su casilla.
    private void CheckAlignment(string shot)
    {
        const float Tolerance = 4f;
        foreach (UnityEngine.UI.Button button in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
        {
            TMP_Text text = button.GetComponentInChildren<TMP_Text>();
            if (text == null || text.transform == button.transform || button.name.StartsWith("Slot_") || string.IsNullOrWhiteSpace(text.text)) continue;
            Vector2 off = Offset(text, (RectTransform)button.transform);
            if (Mathf.Abs(off.x) > Tolerance || Mathf.Abs(off.y) > Tolerance)
                Fail($"{shot}: \"{text.text}\" descentrado {off.x:0.#},{off.y:0.#} en {button.name}");
        }
        foreach (UnityEngine.UI.Toggle toggle in FindObjectsByType<UnityEngine.UI.Toggle>(FindObjectsSortMode.None))
        {
            TMP_Text text = toggle.GetComponentInChildren<TMP_Text>();
            if (text == null || toggle.targetGraphic == null) continue;
            float y = Offset(text, toggle.targetGraphic.rectTransform).y;
            if (Mathf.Abs(y) > Tolerance) Fail($"{shot}: \"{text.text}\" desalineado {y:0.#} de su casilla");
        }
    }

    // Distancia del centro del dibujo del texto al centro de la caja, en unidades de la caja.
    private static Vector2 Offset(TMP_Text text, RectTransform box)
    {
        // Por las letras que se ven: text.bounds arrastra las del texto anterior cuando este era más largo.
        var drawn = new Bounds();
        bool any = false;
        foreach (var c in text.textInfo.characterInfo.Take(text.textInfo.characterCount).Where(c => c.isVisible))
        {
            if (!any) drawn = new Bounds(c.vertex_BL.position, Vector3.zero);
            any = true;
            drawn.Encapsulate(c.vertex_BL.position);
            drawn.Encapsulate(c.vertex_TR.position);
        }
        Vector3 center = box.InverseTransformPoint(text.transform.TransformPoint(any ? drawn.center : text.bounds.center));
        return (Vector2)center - box.rect.center;
    }

    private void Fail(string what) => Check(what, false);

    private static PlayerHealth LocalPlayer() =>
        FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None).FirstOrDefault(p => !p.IsRemoteProxy);

    private static GameObject FindInScene(string objectName) =>
        FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(r => r.name == objectName)?.gameObject;

    private int backs;
    private string backError;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) backs++;
    }

    // Botón atrás de Android. Se comprueba que la tecla llega al juego: si no llega, las
    // comprobaciones que dependen de ella no valen. En el Editor se llama a la pausa.
    private IEnumerator PressBack()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        int before = backs;
        backError = null;
        var thread = new System.Threading.Thread(() =>
        {
            AndroidJNI.AttachCurrentThread();
            try
            {
                using (var instrumentation = new AndroidJavaObject("android.app.Instrumentation"))
                    instrumentation.Call("sendKeyDownUpSync", 4);
            }
            catch (Exception e) { backError = e.Message; }
            AndroidJNI.DetachCurrentThread();
        });
        thread.Start();
        yield return new WaitForSecondsRealtime(1f);

        if (backs == before)
        {
            Note($"INFO atrás por Instrumentation no llega ({backError ?? "sin error"}); se envía a la actividad");
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    for (int action = 0; action < 2; action++)
                        using (var key = new AndroidJavaObject("android.view.KeyEvent", action, 4))
                            activity.Call<bool>("dispatchKeyEvent", key);
                }));
            }
            yield return new WaitForSecondsRealtime(1f);
        }
        Check("la tecla atrás llega al juego", backs == before + 1);
#else
        FindFirstObjectByType<PauseUI>().TogglePause();
        yield return new WaitForSecondsRealtime(1f);
#endif
    }

    private void Check(string what, bool ok)
    {
        if (!ok) failures++;
        Note($"{(ok ? "OK" : "FALLO")} {what}");
    }

    private void Note(string line)
    {
        report.Add(line);
        Debug.Log($"[QA] {line}");
    }

    private void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Exception) return;
        exceptions++;
        report.Add($"EXCEPCION {message}");
    }

    // Resumen en pantalla al terminar, para leerlo en el móvil o en el vídeo de Test Lab.
    private void OnGUI()
    {
        if (!finished) return;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = failures == 0 ? Color.green : Color.red;
        var style = new GUIStyle(GUI.skin.label) { fontSize = Screen.height / 50 };
        GUI.Label(new Rect(20, 20, Screen.width / 2f - 30, Screen.height - 40),
            string.Join("\n", report.Where(l => !l.StartsWith("AVISO") && !l.StartsWith("OK carga"))), style);
        GUI.color = Color.yellow;
        GUI.Label(new Rect(Screen.width / 2f, 20, Screen.width / 2f - 20, Screen.height - 40),
            string.Join("\n", report.Where(l => l.StartsWith("AVISO"))), style);
    }

    private static void Finish()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#elif UNITY_ANDROID
        // Test Lab da la prueba por terminada cuando se cierra la actividad.
        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            activity.Call("finish");
#endif
    }
}
#endif
