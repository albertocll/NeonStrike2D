using UnityEngine;
using TMPro;

public class GameOverUI : MonoBehaviour
{
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private TMP_Text waveReachedText;
    [SerializeField] private TMP_Text scoreReachedText;
    [SerializeField] private WaveManager waveManager;
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Ranking")]
    [SerializeField] private RankingUI rankingUI;

    [SerializeField] private GameObject joystickContainer;
    [SerializeField] private GameObject dashButton;
    [SerializeField] private GameObject pauseButton;
    [SerializeField] private GameObject pausePanel;

    // Textos del HUD (vida, puntos y oleada) que se ocultan con el fin de la partida.
    // Al reiniciar se recarga la escena y vuelven a verse.
    [SerializeField] private GameObject[] hudToHide;

    private void OnEnable() => LanguageManager.Changed += RefreshDiamonds;

    private void OnDisable() => LanguageManager.Changed -= RefreshDiamonds;

    public void Show()
    {
        var pauseUI = FindFirstObjectByType<PauseUI>();
        if (pauseUI != null)
            pauseUI.Lock();

        var bossBar = FindFirstObjectByType<BossHealthBarUI>();
        if (bossBar != null)
            bossBar.Hide();

        if (DamageOverlay.Instance != null)
            DamageOverlay.Instance.Hide();

        if (joystickContainer != null)
            joystickContainer.SetActive(false);

        if (dashButton != null)
            dashButton.SetActive(false);

        if (pauseButton != null)
            pauseButton.SetActive(false);

        if (pausePanel != null)
            pausePanel.SetActive(false);

        if (hudToHide != null)
            foreach (var hud in hudToHide)
                if (hud != null) hud.SetActive(false);

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        if (waveReachedText != null && waveManager != null)
            waveReachedText.text = LanguageManager.Format("gameOver.wave", HudNumberFont.Wrap(waveManager.CurrentWave));

        if (scoreReachedText != null && ScoreManager.Instance != null)
            scoreReachedText.text = LanguageManager.Format("gameOver.score", HudNumberFont.Wrap(ScoreManager.Instance.CurrentScore));

        if (rankingUI != null)
            rankingUI.Show();

        var joystick = FindFirstObjectByType<Joystick>();
        if (joystick != null)
            joystick.gameObject.SetActive(false);
    }

    private TMP_Text diamondsText;
    private int diamondsEarned;
    private int diamondsTotal;
    private bool diamondsShown;

    // Diamantes de la partida (issue #201): línea centrada bajo los resultados. Llega con la respuesta
    // del servidor, un momento después de abrirse el panel; sin sesión no aparece.
    public void ShowDiamonds(int earned, int total)
    {
        if (gameOverPanel == null || scoreReachedText == null) return;
        diamondsEarned = earned;
        diamondsTotal = total;
        diamondsShown = true;
        if (diamondsText == null)
        {
            diamondsText = Instantiate(scoreReachedText, gameOverPanel.transform);
            diamondsText.name = "DiamondsText";
            var rect = diamondsText.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, -400f);
            rect.sizeDelta = new Vector2(1200f, 60f);
            diamondsText.color = new Color(0f, 0.898f, 1f, 1f);
        }
        RefreshDiamonds();
    }

    // Al cambiar de idioma con la línea ya en pantalla, el texto se rehace en el nuevo idioma.
    private void RefreshDiamonds()
    {
        if (!diamondsShown || diamondsText == null) return;
        diamondsText.text = LanguageManager.Format("gameOver.diamonds", HudNumberFont.Wrap(diamondsEarned), HudNumberFont.Wrap(diamondsTotal));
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

    public void ShowRanking()
    {
        if (rankingUI != null)
            rankingUI.Show();
    }
}