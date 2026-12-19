using UnityEngine;
using UnityEngine.UI;

public class PauseUI : MonoBehaviour
{
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject joystickContainer;
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private Toggle muteToggle;

    public bool IsPaused { get; private set; }

    // Con el Game Over abierto la pausa queda bloqueada: ni Escape ni el botón atrás
    // de Android pueden abrirla ni cerrarla (issue #343).
    private bool locked;

    // Solo es multijugador si hay sala cooperativa. Con la sesión iniciada el WebSocket
    // queda abierto también en solitario, así que la conexión por sí sola no basta.
    private bool IsMultiplayer => GameData.IsCoop;

    private void Start()
    {
        if (muteToggle != null)
        {
            if (MusicManager.Instance != null)
                muteToggle.SetIsOnWithoutNotify(MusicManager.Instance.IsMuted);

            muteToggle.onValueChanged.AddListener(OnMuteToggleChanged);
        }
    }

    private void OnMuteToggleChanged(bool isMuted)
    {
        if (MusicManager.Instance != null)
            MusicManager.Instance.SetMuted(isMuted);
    }

    private void Update()
    {
        if (locked) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (IsPaused)
                Resume();
            else
                Pause();
        }
    }

    public void TogglePause()
    {
        if (locked) return;

        if (IsPaused)
            Resume();
        else
            Pause();
    }

    public void Pause()
    {
        if (locked || IsPaused) return;
        IsPaused = true;

        if (pausePanel != null)
            pausePanel.SetActive(true);

        if (joystickContainer != null)
            joystickContainer.SetActive(false);

        // En multijugador no detenemos el tiempo real para no desincronizar al otro jugador.
        // Solo se pausa el tiempo (Time.timeScale) en partidas en solitario.
        if (!IsMultiplayer)
            Time.timeScale = 0f;
    }

    public void Resume()
    {
        if (locked || !IsPaused) return;
        IsPaused = false;

        if (pausePanel != null)
            pausePanel.SetActive(false);

        if (joystickContainer != null)
            joystickContainer.SetActive(true);

        Time.timeScale = 1f;
    }

    // Lo llama GameOverUI al mostrarse. Cierra la pausa si estaba abierta sin tocar
    // el tiempo ni el joystick, que ya gestiona el Game Over.
    public void Lock()
    {
        locked = true;
        IsPaused = false;

        if (pausePanel != null)
            pausePanel.SetActive(false);
    }

    public void RestartScene()
    {
        Time.timeScale = 1f;
        LevelManager.StartNewRun();
    }

    public void LoadMainMenu()
    {
        Time.timeScale = 1f;
        SceneLoader.Load(mainMenuSceneName);
    }
}