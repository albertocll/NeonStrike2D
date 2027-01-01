using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Aviso en pantalla al desbloquear un logro (issue #112): icono, «logro desbloqueado» en
// Orbitronio y el nombre en Roboto. Va en su propio canvas por encima de todo y usa tiempo
// sin escalar, porque al acabar la partida el juego queda en pausa (timeScale 0).
// Si se desbloquean varios a la vez, salen uno tras otro.
public class AchievementToast : MonoBehaviour
{
    private static AchievementToast instance;

    private readonly Queue<AchievementDefinition> queue = new Queue<AchievementDefinition>();
    private bool showing;

    private CanvasGroup group;
    private RectTransform panel;
    private Image border;
    private Image icon;
    private TMP_Text header;
    private TMP_Text title;

    private static readonly Vector2 PanelSize = new Vector2(620f, 110f);
    private const float FinalY = -28f;
    private const float StartY = 90f;

    public static void Show(AchievementDefinition definition)
    {
        if (definition == null) return;
        EnsureInstance();
        instance.queue.Enqueue(definition);
        if (!instance.showing) instance.StartCoroutine(instance.ShowQueue());
    }

    private static void EnsureInstance()
    {
        if (instance != null) return;
        var go = new GameObject("AchievementToast");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<AchievementToast>();
        instance.Build();
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        border = CreateImage(transform, "Border", Color.white);
        panel = border.rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.sizeDelta = PanelSize;
        panel.anchoredPosition = new Vector2(0f, StartY);

        var background = CreateImage(panel, "Background", AchievementUiStyle.Window);
        MenuUiFactory.Stretch(background.rectTransform);
        background.rectTransform.offsetMin = new Vector2(3f, 3f);
        background.rectTransform.offsetMax = new Vector2(-3f, -3f);

        icon = CreateImage(panel, "Icon", Color.white);
        AchievementUiStyle.Place(icon.rectTransform, new Vector2(0f, 0.5f),
            new Vector2(70f, 0f), new Vector2(84f, 84f));

        header = CreateHeader();
        AchievementUiStyle.Place(header.rectTransform, new Vector2(0f, 0.5f),
            new Vector2(360f, 26f), new Vector2(460f, 36f));

        title = AchievementUiStyle.CreateRobotoLabel(panel, "Name", 40f, Color.white);
        AchievementUiStyle.Place(title.rectTransform, new Vector2(0f, 0.5f),
            new Vector2(360f, -24f), new Vector2(460f, 48f));

        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
        panel.gameObject.SetActive(false);
    }

    // Cabecera en Orbitronio copiada de un texto de la escena que ya use esa fuente; si no hay
    // ninguno, en Roboto en minúscula, que también se lee.
    private TMP_Text CreateHeader()
    {
        foreach (var text in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!HudNumberFont.IsOrbitronio(text)) continue;
            var clone = Instantiate(text, panel);
            clone.name = "Header";
            MenuUiFactory.RemoveKey(clone);
            clone.enableAutoSizing = false;
            clone.fontSize = 30f;
            clone.alignment = TextAlignmentOptions.MidlineLeft;
            clone.textWrappingMode = TextWrappingModes.NoWrap;
            clone.raycastTarget = false;
            return clone;
        }

        return AchievementUiStyle.CreateRobotoLabel(panel, "Header", 30f, Color.white);
    }

    private static Image CreateImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private IEnumerator ShowQueue()
    {
        showing = true;
        while (queue.Count > 0)
        {
            var definition = queue.Dequeue();
            border.color = definition.Color;
            icon.sprite = AchievementIcon.SpriteFor(definition, true);
            header.text = LanguageManager.Get("achievements.unlocked");
            header.color = definition.Color;
            title.text = LanguageManager.Get(definition.NameKey);

            panel.gameObject.SetActive(true);
            yield return Animate(StartY, FinalY, 0f, 1f, 0.25f);
            yield return new WaitForSecondsRealtime(2.6f);
            yield return Animate(FinalY, FinalY, 1f, 0f, 0.3f);
            panel.gameObject.SetActive(false);
        }
        showing = false;
    }

    private IEnumerator Animate(float fromY, float toY, float fromAlpha, float toAlpha, float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(elapsed / seconds);
            panel.anchoredPosition = new Vector2(0f, Mathf.Lerp(fromY, toY, k));
            group.alpha = Mathf.Lerp(fromAlpha, toAlpha, k);
            yield return null;
        }
        panel.anchoredPosition = new Vector2(0f, toY);
        group.alpha = toAlpha;
    }
}
