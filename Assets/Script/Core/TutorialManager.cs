using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Tutorial de la primera partida (issue #103): mensajes secuenciales en las tres primeras
// oleadas, con fundido de entrada y salida y sin bloquear el juego (el panel no recibe
// toques). Se crea por código al cargar una escena de nivel, sin tocar las escenas: si el
// tutorial ya se vio (PlayerPrefs) no aparece, y desde Opciones se puede volver a activar.
//
// Los textos se adaptan a los controles reales de hoy: en móvil la nave dispara sola con
// auto apuntado y solo se mueve con el joystick; en PC se mueve con WASD y se dispara
// manteniendo espacio (el apuntado sigue siendo automático).
public class TutorialManager : MonoBehaviour
{
    public const string CompletedPrefKey = "tutorial_completed";

    // True cuando el tutorial ya se ha visto entero: no vuelve a salir hasta reactivarlo
    // desde Opciones.
    public static bool Completed
    {
        get => PlayerPrefs.GetInt(CompletedPrefKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(CompletedPrefKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static bool ShouldShow => !Completed;

    // Interruptor de Opciones: activado = el tutorial se muestra en la próxima partida
    // (también sirve para repetirlo); desactivado = no se muestra.
    public static void SetEnabled(bool enabled) => Completed = !enabled;

    // Condición pura de corte al morir: si el jugador local está muerto (y no solo caído
    // en cooperativo, de donde puede revivir) o el Game Over ya se ve, el tutorial se
    // esconde y deja de avanzar sin marcarse completado, para repetirse en la próxima
    // partida. Sin esto, el panel (último hijo del Canvas) quedaba congelado encima del
    // Game Over: PauseUI.Lock deja IsPaused en false y timeScale 0 congela el fundido.
    public static bool ShouldStopForGameOver(bool playerDead, bool playerDowned, bool gameOverVisible) =>
        gameOverVisible || (playerDead && !playerDowned);

    private readonly TutorialSequence sequence = new TutorialSequence();
    private readonly bool mobile = Application.isMobilePlatform;

    private WaveManager waveManager;
    private PauseUI pauseUI;
    private PlayerHealth playerHealth;
    private GameOverUI gameOverUI;
    private GameObject panel;
    private CanvasGroup panelGroup;
    private TMP_Text label;
    private string shownKey;
    private bool started;
    private bool finished;
    private bool stoppedForGameOver;

    // Sin tocar escenas: al cargar un nivel con el tutorial pendiente se crea el manager.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate(SceneManager.GetActiveScene());
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryCreate(scene);

    private static void TryCreate(Scene scene)
    {
        if (!ShouldShow || !LevelManager.IsLevelScene(scene.name)) return;
        if (FindFirstObjectByType<TutorialManager>() != null) return;
        new GameObject("TutorialManager").AddComponent<TutorialManager>();
    }

    private void Start()
    {
        waveManager = FindFirstObjectByType<WaveManager>();
        pauseUI = FindFirstObjectByType<PauseUI>();
        playerHealth = FindLocalPlayer();
        gameOverUI = FindFirstObjectByType<GameOverUI>(FindObjectsInactive.Include);
        BuildOverlay();
        LanguageManager.Changed += RefreshText;
    }

    // El jugador de este cliente: en cooperativo hay copias remotas que no deben cortar
    // el tutorial si caen.
    private static PlayerHealth FindLocalPlayer()
    {
        foreach (var health in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None))
            if (!health.IsRemoteProxy) return health;
        return null;
    }

    // Lo llama GameOverUI.Show antes de congelar el tiempo, y también se comprueba en
    // Update por si el jugador muere antes de que salga el panel: esconde el tutorial y
    // para la secuencia sin marcarlo completado (se repite en la próxima partida).
    public void HideForGameOver()
    {
        if (stoppedForGameOver) return;
        stoppedForGameOver = true;
        if (panelGroup != null) panelGroup.alpha = 0f;
        if (panel != null) panel.SetActive(false);
    }

    private void OnDestroy() => LanguageManager.Changed -= RefreshText;

    private void Update()
    {
        if (finished || stoppedForGameOver || panel == null) return;

        // Muerte o Game Over visible: fuera el panel y la secuencia se para, sin marcar
        // el tutorial como visto. Va antes que la pausa porque GameOverUI.Show llama a
        // PauseUI.Lock (IsPaused queda en false) y timeScale 0 congelaría el fundido.
        if (playerHealth == null) playerHealth = FindLocalPlayer();
        if (gameOverUI == null)
            gameOverUI = FindFirstObjectByType<GameOverUI>(FindObjectsInactive.Include);
        if (ShouldStopForGameOver(
                playerHealth != null && playerHealth.IsDead,
                playerHealth != null && playerHealth.IsDowned,
                gameOverUI != null && gameOverUI.IsVisible))
        {
            HideForGameOver();
            return;
        }

        // Con la pausa abierta el mensaje se esconde y la secuencia no avanza.
        if (pauseUI != null && pauseUI.IsPaused)
        {
            panelGroup.alpha = 0f;
            return;
        }

        if (waveManager == null) waveManager = FindFirstObjectByType<WaveManager>();
        int wave = waveManager != null ? waveManager.CurrentWave : 0;

        // Partida ya avanzada (otro nivel tras la transición, escena abierta directamente):
        // no se enseña un tutorial a medias ni se marca como visto.
        if (!started && wave > TutorialSequence.LastWave)
        {
            Destroy(gameObject);
            return;
        }

        if (wave >= 1)
        {
            sequence.QueueUpToWave(wave, mobile);
            started = true;
        }

        sequence.Tick(Time.deltaTime);

        if (sequence.CurrentKey != shownKey)
        {
            shownKey = sequence.CurrentKey;
            RefreshText();
        }
        panel.SetActive(shownKey != null);
        panelGroup.alpha = sequence.Alpha;

        if (sequence.IsComplete)
        {
            finished = true;
            Completed = true;
            Destroy(gameObject);
        }
    }

    private void RefreshText()
    {
        if (label != null && shownKey != null)
            label.text = LanguageManager.Get(shownKey);
    }

    // Panel creado en runtime sobre el Canvas del HUD: fondo oscuro semitransparente y texto
    // grande centrado en la parte alta, lejos del joystick. Sin raycast: nunca bloquea.
    private void BuildOverlay()
    {
        Canvas canvas = FindHudCanvas();
        if (canvas == null) return;

        panel = new GameObject("TutorialPanel", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        panel.transform.SetParent(canvas.transform, false);
        var rect = (RectTransform)panel.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.8f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(1080f, 132f);

        var background = panel.GetComponent<Image>();
        background.color = new Color(0.02f, 0.05f, 0.12f, 0.72f);
        background.raycastTarget = false;

        var outline = panel.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0.9f, 1f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);

        panelGroup = panel.GetComponent<CanvasGroup>();
        panelGroup.alpha = 0f;
        panelGroup.blocksRaycasts = false;
        panelGroup.interactable = false;

        var labelObject = new GameObject("TutorialText", typeof(RectTransform));
        labelObject.transform.SetParent(panel.transform, false);
        label = labelObject.AddComponent<TextMeshProUGUI>();

        // Misma fuente que el resto del HUD (Orbitronio): los textos van en minúscula a-z.
        var template = canvas.GetComponentInChildren<TMP_Text>(true);
        if (template != null)
        {
            label.font = template.font;
            label.fontSharedMaterial = template.fontSharedMaterial;
        }
        // Texto más largo (EN, "your ship fires on its own at the nearest enemy"): con los
        // avances reales de Orbitronio mide 1113 px a 44 pt, así que envuelve a 2 líneas
        // (966 + 125 px) dentro de los 1024 px útiles (1080 - márgenes 28+28); 2 líneas a
        // altura 1,0 em son 88 px y caben en los 112 útiles (132 - 10 - 10). El auto-size
        // 32-44 es la garantía si la fuente cambia: encoge antes que salirse del panel.
        label.fontSize = 44f;
        label.enableAutoSizing = true;
        label.fontSizeMin = 32f;
        label.fontSizeMax = 44f;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.color = Color.white;
        label.raycastTarget = false;
        label.margin = new Vector4(28f, 10f, 28f, 10f);

        var labelRect = label.rectTransform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;

        panel.SetActive(false);
    }

    // El Canvas del HUD es el que lleva el joystick; si no se encuentra, el primer Canvas
    // de pantalla que haya en la escena.
    private static Canvas FindHudCanvas()
    {
        Canvas fallback = null;
        foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!canvas.isRootCanvas) continue;
            if (canvas.GetComponentInChildren<Joystick>(true) != null) return canvas;
            if (fallback == null) fallback = canvas;
        }
        return fallback;
    }
}

// Secuencia de mensajes del tutorial, sin Unity de por medio para poder probarla en
// EditMode: qué claves tocan en cada oleada, en qué orden salen y cuánto se ve cada una
// (fundido de entrada, tiempo legible, fundido de salida y una pausa entre mensajes).
public sealed class TutorialSequence
{
    public const int LastWave = 3;
    public const float FadeSeconds = 0.4f;
    public const float ShowSeconds = 3.2f;
    public const float GapSeconds = 0.3f;

    private readonly Queue<string> pending = new Queue<string>();
    private readonly HashSet<int> queuedWaves = new HashSet<int>();
    private float elapsed;

    public string CurrentKey { get; private set; }
    public float Alpha { get; private set; }
    public bool HasPending => pending.Count > 0;

    // Ya han salido todos los mensajes de la última oleada del tutorial.
    public bool IsComplete =>
        queuedWaves.Contains(LastWave) && CurrentKey == null && pending.Count == 0;

    // Claves de una oleada según la plataforma (los controles reales difieren).
    public static string[] KeysForWave(int wave, bool mobile)
    {
        switch (wave)
        {
            case 1:
                return mobile
                    ? new[] { "tutorial.move.mobile", "tutorial.shoot.mobile" }
                    : new[] { "tutorial.move.desktop", "tutorial.shoot.desktop" };
            case 2:
                return new[] { "tutorial.collectibles" };
            case 3:
                return new[] { "tutorial.healthOrb" };
            default:
                return new string[0];
        }
    }

    // Encola los mensajes de todas las oleadas del tutorial hasta la actual que aún no se
    // hayan encolado, en orden: si una oleada pasa muy rápido, sus mensajes no se pierden
    // ni se repiten al volver a preguntar por la misma oleada.
    public void QueueUpToWave(int wave, bool mobile)
    {
        for (int w = 1; w <= Mathf.Min(wave, LastWave); w++)
        {
            if (!queuedWaves.Add(w)) continue;
            foreach (var key in KeysForWave(w, mobile))
                pending.Enqueue(key);
        }
    }

    public void Tick(float deltaTime)
    {
        if (CurrentKey == null)
        {
            if (pending.Count == 0)
            {
                Alpha = 0f;
                return;
            }
            CurrentKey = pending.Dequeue();
            elapsed = 0f;
        }

        elapsed += Mathf.Max(0f, deltaTime);
        float total = FadeSeconds + ShowSeconds + FadeSeconds + GapSeconds;
        if (elapsed >= total)
        {
            CurrentKey = null;
            Alpha = 0f;
            return;
        }

        if (elapsed < FadeSeconds)
            Alpha = elapsed / FadeSeconds;
        else if (elapsed < FadeSeconds + ShowSeconds)
            Alpha = 1f;
        else if (elapsed < FadeSeconds + ShowSeconds + FadeSeconds)
            Alpha = 1f - (elapsed - FadeSeconds - ShowSeconds) / FadeSeconds;
        else
            Alpha = 0f;
    }
}
