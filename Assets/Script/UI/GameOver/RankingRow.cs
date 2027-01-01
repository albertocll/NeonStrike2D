using UnityEngine;
using TMPro;

// Una fila del ranking: posición, nombre, puntos y oleada (issue #350).
// Colores de la paleta neón y cada columna con su alineación.
public class RankingRow : MonoBehaviour
{
    private static readonly Color Cyan = new Color(0f, 0.898f, 1f, 1f);       // #00e5ff
    private static readonly Color Magenta = new Color(0.784f, 0.314f, 0.753f); // #c850c0
    private static readonly Color Light = new Color(0.86f, 0.9f, 1f, 1f);

    [SerializeField] private TextMeshProUGUI positionText;
    [SerializeField] private TextMeshProUGUI usernameText;
    [SerializeField] private TextMeshProUGUI bestWaveText;
    [SerializeField] private TextMeshProUGUI scoreText;

    public void Setup(int position, string username, int bestWave, int score)
    {
        Set(positionText, $"#{position}", TextAlignmentOptions.Center, Cyan);
        Set(usernameText, username, TextAlignmentOptions.Left, Color.white);
        Set(scoreText, score.ToString(), TextAlignmentOptions.Right, Magenta);
        Set(bestWaveText, LanguageManager.Format("ranking.wave", HudNumberFont.Wrap(bestWave)), TextAlignmentOptions.MidlineRight, Light);
    }

    private static void Set(TextMeshProUGUI text, string value, TextAlignmentOptions alignment, Color color)
    {
        if (text == null) return;
        text.text = value;
        text.alignment = alignment;
        text.color = color;
    }
}
