using UnityEngine;
using UnityEngine.UI;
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

    private Image avatarImage;

    public void Setup(int position, string username, int bestWave, int score, string avatarId = null)
    {
        SetupAvatar(avatarId);
        Set(positionText, $"#{position}", TextAlignmentOptions.Center, Cyan);
        Set(usernameText, username, TextAlignmentOptions.Left, Color.white);
        Set(scoreText, score.ToString(), TextAlignmentOptions.Right, Magenta);
        Set(bestWaveText, LanguageManager.Format("ranking.wave", HudNumberFont.Wrap(bestWave)), TextAlignmentOptions.MidlineRight, Light);
    }

    // Avatar del jugador (issue #110) entre la posición y el nombre, creado por código: el
    // nombre se estrecha y se corre a la derecha para hacerle sitio sin tocar el prefab.
    private void SetupAvatar(string avatarId)
    {
        if (avatarImage == null)
        {
            avatarImage = new GameObject("Avatar", typeof(RectTransform)).AddComponent<Image>();
            avatarImage.transform.SetParent(transform, false);
            avatarImage.raycastTarget = false;
            var rect = avatarImage.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(72f, 48f);
            rect.anchoredPosition = new Vector2(-388f, 0f);

            if (usernameText != null)
            {
                var nameRect = usernameText.rectTransform;
                nameRect.anchoredPosition = new Vector2(-140f, nameRect.anchoredPosition.y);
                nameRect.sizeDelta = new Vector2(400f, nameRect.sizeDelta.y);
            }
        }
        AvatarCatalog.Apply(avatarImage, avatarId);
    }

    private static void Set(TextMeshProUGUI text, string value, TextAlignmentOptions alignment, Color color)
    {
        if (text == null) return;
        text.text = value;
        text.alignment = alignment;
        text.color = color;
    }
}
