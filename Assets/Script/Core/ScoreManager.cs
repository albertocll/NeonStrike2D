using UnityEngine;
using TMPro;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Header("UI")]
    [SerializeField] private TMP_Text scoreText;

    [Header("Combo")]
    [SerializeField] private float comboOffsetY = -55f;
    [SerializeField] private Color comboX2Color = new Color(0f, 0.898f, 1f, 1f);
    [SerializeField] private Color comboX3Color = new Color(1f, 0.25f, 0.85f, 1f);

    private int currentScore;
    private readonly KillCombo combo = new KillCombo();
    private TMP_Text comboText;

    public int CurrentScore => currentScore;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        // Viniendo de otro nivel se conserva la puntuacion de la partida.
        currentScore = RunState.Active ? RunState.Score : 0;
        RunState.Score = currentScore;
        UpdateUI();
    }

    public void AddScore(int points)
    {
        currentScore += points;
        RunState.Score = currentScore;
        UpdateUI();
    }

    // Puntos de un enemigo abatido por este jugador: cuentan para el combo.
    public void AddKillScore(int points)
    {
        int multiplier = combo.RegisterKill();
        AddScore(points * multiplier);
        ShowCombo(multiplier);
    }

    // Al recibir daño o acabar la partida.
    public void BreakCombo()
    {
        combo.Break();
        ShowCombo(1);
    }

    private void Update()
    {
        if (combo.Tick(Time.deltaTime)) ShowCombo(1);
    }

    // Línea bajo los puntos, copiada de su texto. Con x1 no se ve.
    private void ShowCombo(int multiplier)
    {
        if (multiplier <= 1)
        {
            if (comboText != null) comboText.gameObject.SetActive(false);
            return;
        }
        if (scoreText == null) return;
        if (comboText == null)
        {
            comboText = Instantiate(scoreText, scoreText.transform.parent);
            comboText.name = "ComboText";
            comboText.rectTransform.anchoredPosition += new Vector2(0f, comboOffsetY);
        }
        comboText.gameObject.SetActive(true);
        comboText.color = multiplier >= KillCombo.MaxMultiplier ? comboX3Color : comboX2Color;
        comboText.text = LanguageManager.Format("hud.combo", HudNumberFont.Wrap(multiplier));
    }

    private void UpdateUI()
    {
        if (scoreText != null)
            scoreText.text = LanguageManager.Format("hud.score", HudNumberFont.Wrap(currentScore));
    }
}