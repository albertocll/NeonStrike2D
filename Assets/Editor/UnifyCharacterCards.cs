using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Herramienta de una sola vez para el issue #329: deja las cuatro tarjetas de
// CharacterSelect iguales, con el marco del menú de pausa, la X común,
// Orbitronio y el color de cada personaje en el subtítulo y las barras.
public static class UnifyCharacterCards
{
    private const string PanelSprite = "Assets/Art/UI/Panels/PanelOptionsBackground.png";
    private const string CloseSprite = "Assets/Art/UI/Buttons/UICloseButton.png";
    private const string ButtonSprite = "Assets/Art/UI/Panels/UIRoundedPanel.png";
    private const string FontPath = "Assets/Fonts/Orbitronio SDF.asset";

    private static readonly Vector2 CardSize = new Vector2(960f, 600f);
    private static readonly Vector2 CardPosition = new Vector2(0f, -60f);

    [MenuItem("NeonStrike2D/Unificar tarjetas de personaje")]
    public static void Run()
    {
        var controller = Object.FindFirstObjectByType<CharacterSelectController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            Debug.LogError("[Tarjetas] Abre la escena CharacterSelect primero.");
            return;
        }

        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        var panel = LoadSprite(PanelSprite);
        var close = LoadSprite(CloseSprite);
        var button = LoadSprite(ButtonSprite);

        Unify(controller.infoPanel_Violet, Hex("8C59FF"), font, panel, close, button);
        Unify(controller.infoPanel_Cyrus, Hex("FF2626"), font, panel, close, button);
        Unify(controller.infoPanel_Nyx, Hex("BF33F2"), font, panel, close, button);
        Unify(controller.infoPanel_Atlas, Hex("2699FF"), font, panel, close, button);

        EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        Debug.Log("[Tarjetas] Cuatro tarjetas unificadas. Guarda la escena.");
    }

    private static void Unify(GameObject card, Color color, TMP_FontAsset font, Sprite panel, Sprite close, Sprite button)
    {
        if (card == null) return;
        Undo.RegisterFullObjectHierarchyUndo(card, "Unificar tarjetas");

        var rt = (RectTransform)card.transform;
        rt.localScale = Vector3.one;
        Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), CardPosition, CardSize);

        var bg = card.GetComponent<Image>();
        if (bg != null)
        {
            bg.sprite = panel;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;
            Record(bg);
        }

        var frame = card.transform.Find("Frame");
        if (frame != null) frame.gameObject.SetActive(false);

        foreach (Transform child in card.transform)
        {
            var n = child.name;
            if (n == "Header") Header((RectTransform)child, color);
            else if (n == "Portrait") Portrait((RectTransform)child);
            else if (n == "StatsPanel") Stats((RectTransform)child, color);
            else if (n.StartsWith("ConfirmButton")) Confirm((RectTransform)child, button);
            else if (n.StartsWith("ExitButton")) Exit((RectTransform)child, close);
        }

        foreach (var text in card.GetComponentsInChildren<TMP_Text>(true))
        {
            if (font != null && text.font != font)
            {
                text.font = font;
                text.fontSharedMaterial = font.material;
            }
            text.enableAutoSizing = false;
            Record(text);
        }
    }

    private static void Header(RectTransform header, Color color)
    {
        Place(header, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(-230f, 250f), new Vector2(400f, 120f));

        var name = header.Find("NameText") as RectTransform;
        if (name != null)
        {
            Place(name, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 80f));
            Style(name, 72f, Color.white);
        }

        var role = header.Find("RoleText") as RectTransform;
        if (role != null)
        {
            Place(role, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(0f, 44f));
            Style(role, 34f, color);
        }
    }

    private static void Portrait(RectTransform portrait)
    {
        Place(portrait, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-230f, -10f), new Vector2(400f, 200f));
        var img = portrait.GetComponent<Image>();
        if (img != null)
        {
            img.preserveAspect = true;
            Record(img);
        }
    }

    private static void Stats(RectTransform stats, Color color)
    {
        Place(stats, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(220f, 190f), new Vector2(440f, 264f));

        for (int i = 0; i < stats.childCount; i++)
        {
            var row = (RectTransform)stats.GetChild(i);
            Place(row, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -i * 68f), new Vector2(0f, 52f));

            var labelText = row.GetComponentInChildren<TMP_Text>(true);
            var label = labelText != null ? (RectTransform)labelText.transform : null;
            if (label != null)
            {
                Place(label, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(170f, 52f));
                Style(label, 32f, Color.white, HorizontalAlignmentOptions.Left);
            }

            var barBg = row.Find("Bar_BG") as RectTransform;
            if (barBg != null)
                Place(barBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(180f, 0f), new Vector2(260f, 16f));

            var fill = row.Find("Bar_Fill") as RectTransform;
            if (fill != null)
            {
                Place(fill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(186f, 0f), new Vector2(248f, 16f));
                var img = fill.GetComponent<Image>();
                if (img != null)
                {
                    img.color = color;
                    Record(img);
                }
            }
        }
    }

    private static void Confirm(RectTransform confirm, Sprite button)
    {
        Place(confirm, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -205f), new Vector2(320f, 76f));
        var img = confirm.GetComponent<Image>();
        if (img != null && button != null)
        {
            img.sprite = button;
            img.type = Image.Type.Simple;
            img.color = Color.white;
            Record(img);
        }

        var text = confirm.GetComponentInChildren<TMP_Text>(true);
        if (text != null) Style((RectTransform)text.transform, 40f, Color.white);
    }

    private static void Exit(RectTransform exit, Sprite close)
    {
        Place(exit, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-82f, -82f), new Vector2(64f, 64f));
        var img = exit.GetComponent<Image>();
        if (img != null && close != null)
        {
            img.sprite = close;
            img.type = Image.Type.Simple;
            img.color = Color.white;
            img.preserveAspect = true;
            Record(img);
        }

        var text = exit.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.text = string.Empty;
            Record(text);
        }
    }

    private static void Style(RectTransform rt, float size, Color color, HorizontalAlignmentOptions align = HorizontalAlignmentOptions.Center)
    {
        var text = rt.GetComponent<TMP_Text>();
        if (text == null) return;
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.color = color;
        text.horizontalAlignment = align;
        text.verticalAlignment = VerticalAlignmentOptions.Middle;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.margin = Vector4.zero;
        Record(text);
    }

    private static void Place(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Record(rt);
    }

    private static void Record(Object o)
    {
        EditorUtility.SetDirty(o);
        if (PrefabUtility.IsPartOfPrefabInstance(o))
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }

    private static Sprite LoadSprite(string path)
    {
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is Sprite sprite) return sprite;
        return null;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        return c;
    }
}
