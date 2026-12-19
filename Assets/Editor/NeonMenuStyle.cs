using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Herramienta del issue #344: lleva el estilo del menú de pausa al Game Over
// de los siete niveles y al panel de amigos de CharacterSelect.
// Orbitronio en los textos fijos, tamaños iguales, marco neón y X común.
public static class NeonMenuStyle
{
    private const string FontPath = "Assets/Fonts/Orbitronio SDF.asset";
    private const string PanelSprite = "Assets/Art/UI/Panels/PanelOptionsBackground.png";
    private const string ButtonSprite = "Assets/Art/UI/Panels/UIRoundedPanel.png";
    private const string InputSprite = "Assets/Art/UI/Panels/UIInputFrame.png";
    private const string CloseSprite = "Assets/Art/UI/Buttons/UICloseButton.png";

    private static readonly string[] Levels =
    {
        "Assets/Scenes/Level1.unity",
        "Assets/Scenes/TheGrid.unity",
        "Assets/Scenes/PlasmaFrontier.unity",
        "Assets/Scenes/DroneHive.unity",
        "Assets/Scenes/CorruptedSignalZone.unity",
        "Assets/Scenes/CoreChamber.unity",
        "Assets/Scenes/Sector7.unity",
    };

    [MenuItem("NeonStrike2D/Estilo neón de menús (todas las escenas)")]
    public static void RunAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var original = EditorSceneManager.GetActiveScene().path;

        foreach (var path in Levels)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (GameOver()) EditorSceneManager.SaveScene(scene);
        }

        var select = EditorSceneManager.OpenScene("Assets/Scenes/CharacterSelect.unity", OpenSceneMode.Single);
        if (Friends()) EditorSceneManager.SaveScene(select);

        if (!string.IsNullOrEmpty(original))
            EditorSceneManager.OpenScene(original, OpenSceneMode.Single);

        Debug.Log("[Neón] Game Over de los siete niveles y panel de amigos actualizados.");
    }

    private static bool GameOver()
    {
        var ui = Object.FindFirstObjectByType<GameOverUI>(FindObjectsInactive.Include);
        if (ui == null) return false;
        var font = Font();
        var panel = ui.transform;

        var title = panel.Find("TitleText");
        if (title != null)
        {
            Text(title.GetComponent<TMP_Text>(), font, 72f, Color.white);
            // El título va centrado en su marco.
            var frame = panel.Find("TtitlePanel") as RectTransform;
            var rt = (RectTransform)title;
            if (frame != null) Place(rt, frame.anchoredPosition, new Vector2(rt.sizeDelta.x, 140f));
        }

        var row = panel.Find("ButtonsRow");
        if (row != null)
            foreach (var t in row.GetComponentsInChildren<TMP_Text>(true))
                Text(t, font, 36f, Color.white);

        // Oleada y puntos llevan cifras: siguen en su fuente, solo con el mismo tamaño.
        foreach (var name in new[] { "ContainerWave/WaveText", "ContainerScore/ScoreText" })
        {
            var t = panel.Find(name);
            var tmp = t != null ? t.GetComponent<TMP_Text>() : null;
            if (tmp == null) continue;
            tmp.enableAutoSizing = false;
            tmp.fontSize = 32f;
            Dirty(tmp);
        }

        return true;
    }

    private static bool Friends()
    {
        var all = Resources.FindObjectsOfTypeAll<RectTransform>();
        RectTransform panel = null;
        foreach (var rt in all)
            if (rt.name == "FriendsPanel" && rt.gameObject.scene.IsValid()) { panel = rt; break; }
        if (panel == null) return false;

        var font = Font();
        Place(panel, new Vector2(0f, -30f), new Vector2(860f, 580f));
        var bg = panel.GetComponent<Image>();
        Sprite(bg, Load(PanelSprite), Image.Type.Sliced);

        var opaque = panel.Find("FondoOpaco");
        if (opaque != null) opaque.gameObject.SetActive(false);

        var title = panel.Find("Title") as RectTransform;
        if (title != null)
        {
            title.anchoredPosition = new Vector2(0f, -78f);
            title.sizeDelta = new Vector2(500f, 70f);
            Text(title.GetComponent<TMP_Text>(), font, 60f, Color.white);
            Dirty(title);
        }

        var input = panel.Find("InputFriendUsername") as RectTransform;
        if (input != null)
        {
            Place(input, new Vector2(-170f, 115f), new Vector2(340f, 68f));
            Sprite(input.GetComponent<Image>(), Load(InputSprite), Image.Type.Sliced);
            var area = input.Find("Text Area") as RectTransform;
            if (area != null)
            {
                area.sizeDelta = new Vector2(-44f, -16f);
                Dirty(area);
                foreach (var t in area.GetComponentsInChildren<TMP_Text>(true))
                {
                    t.enableAutoSizing = false;
                    t.fontSize = 30f;
                    t.color = t.name == "Placeholder" ? new Color(0.75f, 0.78f, 0.92f, 0.5f) : Color.white;
                    Dirty(t);
                }
            }
        }

        Button(panel.Find("ButtonSendInvite") as RectTransform, new Vector2(90f, 115f), font);
        Button(panel.Find("ButtonAddFriend") as RectTransform, new Vector2(275f, 115f), font);

        var list = panel.Find("FriendsOnlineList") as RectTransform;
        if (list != null)
        {
            Place(list, new Vector2(0f, -50f), new Vector2(720f, 220f));
            var img = list.GetComponent<Image>();
            if (img != null) { img.color = new Color(0.03f, 0.04f, 0.08f, 0.6f); Dirty(img); }
        }

        var status = panel.Find("TextInviteStatus") as RectTransform;
        if (status != null) Place(status, new Vector2(0f, -195f), new Vector2(640f, 50f));

        var close = panel.Find("ButtonClose") as RectTransform;
        if (close != null)
        {
            close.anchorMin = close.anchorMax = new Vector2(1f, 1f);
            close.pivot = new Vector2(0.5f, 0.5f);
            Place(close, new Vector2(-72f, -72f), new Vector2(64f, 64f));
            Sprite(close.GetComponent<Image>(), Load(CloseSprite), Image.Type.Simple);
            var text = close.GetComponentInChildren<TMP_Text>(true);
            if (text != null)
            {
                var loc = text.GetComponent<LocalizedText>();
                if (loc != null) Object.DestroyImmediate(loc);
                text.text = string.Empty;
                Dirty(text);
            }
        }

        foreach (var rt in all)
            if ((rt.name == "ReceiveInvitePanel" || rt.name == "ReceiveFriendRequestPanel") && rt.gameObject.scene.IsValid())
                Popup(rt, font);

        return true;
    }

    // Avisos de invitación y de solicitud de amistad: mismo marco, centrados y con la X común.
    private static void Popup(RectTransform popup, TMP_FontAsset font)
    {
        Place(popup, new Vector2(0f, 40f), new Vector2(740f, 380f));
        Sprite(popup.GetComponent<Image>(), Load(PanelSprite), Image.Type.Sliced);

        foreach (Transform child in popup)
        {
            var rt = (RectTransform)child;
            if (child.name == "Title")
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                Place(rt, new Vector2(0f, -78f), new Vector2(520f, 64f));
                Text(child.GetComponent<TMP_Text>(), font, 40f, Color.white);
            }
            else if (child.name.StartsWith("Text"))
            {
                Place(rt, new Vector2(0f, 20f), new Vector2(560f, 56f));
                var t = child.GetComponent<TMP_Text>();
                if (t != null)
                {
                    t.enableAutoSizing = false;
                    t.fontSize = 32f;
                    t.color = Color.white;
                    t.horizontalAlignment = HorizontalAlignmentOptions.Center;
                    Dirty(t);
                }
            }
            else if (child.name == "ButtonAccept") Button(rt, new Vector2(-115f, -90f), font, 210f);
            else if (child.name == "ButtonDecline") Button(rt, new Vector2(115f, -90f), font, 210f);
            else if (child.name == "ButtonClose")
            {
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                Place(rt, new Vector2(-66f, -66f), new Vector2(56f, 56f));
                Sprite(rt.GetComponent<Image>(), Load(CloseSprite), Image.Type.Simple);
                var t = rt.GetComponentInChildren<TMP_Text>(true);
                if (t != null) { t.text = string.Empty; Dirty(t); }
            }
        }
    }

    private static void Button(RectTransform button, Vector2 pos, TMP_FontAsset font, float width = 170f)
    {
        if (button == null) return;
        Place(button, pos, new Vector2(width, 68f));
        Sprite(button.GetComponent<Image>(), Load(ButtonSprite), Image.Type.Simple);
        var text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null) Text(text, font, 32f, Color.white);
    }

    private static void Text(TMP_Text t, TMP_FontAsset font, float size, Color color)
    {
        if (t == null) return;
        if (font != null && t.font != font)
        {
            t.font = font;
            t.fontSharedMaterial = font.material;
        }
        t.enableAutoSizing = false;
        t.enableVertexGradient = false;
        t.fontSize = size;
        t.color = color;
        // Orbitronio solo se lee bien en minúsculas.
        t.fontStyle = (t.fontStyle & ~FontStyles.UpperCase) | FontStyles.LowerCase;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.horizontalAlignment = HorizontalAlignmentOptions.Center;
        t.verticalAlignment = VerticalAlignmentOptions.Middle;
        Dirty(t);
    }

    private static void Sprite(Image img, Sprite sprite, Image.Type type)
    {
        if (img == null || sprite == null) return;
        img.sprite = sprite;
        img.type = type;
        img.color = Color.white;
        Dirty(img);
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Dirty(rt);
    }

    private static void Dirty(Object o)
    {
        EditorUtility.SetDirty(o);
        if (PrefabUtility.IsPartOfPrefabInstance(o))
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }

    private static TMP_FontAsset Font() => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);

    private static Sprite Load(string path)
    {
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is Sprite s) return s;
        return null;
    }
}
