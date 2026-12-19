using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Herramienta del issue #350: mete la tabla del ranking en un panel con el
// marco del menú de pausa en los siete niveles.
public static class RankingStyle
{
    private const string FontPath = "Assets/Fonts/Orbitronio SDF.asset";
    private const string PanelSprite = "Assets/Art/UI/Panels/PanelOptionsBackground.png";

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

    [MenuItem("NeonStrike2D/Panel del ranking (siete niveles)")]
    public static void RunAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var original = EditorSceneManager.GetActiveScene().path;

        foreach (var path in Levels)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            if (Apply()) EditorSceneManager.SaveScene(scene);
        }

        if (!string.IsNullOrEmpty(original))
            EditorSceneManager.OpenScene(original, OpenSceneMode.Single);

        Debug.Log("[Ranking] Panel del ranking actualizado en los siete niveles.");
    }

    private static bool Apply()
    {
        var ui = Object.FindFirstObjectByType<RankingUI>(FindObjectsInactive.Include);
        if (ui == null) return false;
        var panel = ui.transform;

        // Fondo casi opaco para que el Game Over no se vea detrás.
        var shade = panel.GetComponent<Image>();
        if (shade != null) { shade.color = new Color(0.02f, 0.03f, 0.06f, 1f); Dirty(shade); }

        var table = panel.Find("TableBackground") as RectTransform;
        if (table != null)
        {
            table.anchoredPosition = new Vector2(0f, -50f);
            table.sizeDelta = new Vector2(-520f, -440f);
            Dirty(table);

            var img = table.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = Load(PanelSprite);
                img.type = Image.Type.Sliced;
                img.color = Color.white;
                Dirty(img);
            }

            var scroll = table.Find("Scroll View") as RectTransform;
            if (scroll != null)
            {
                scroll.anchoredPosition = Vector2.zero;
                scroll.sizeDelta = new Vector2(-120f, -110f);
                Dirty(scroll);
                var bg = scroll.GetComponent<Image>();
                if (bg != null) { bg.color = new Color(0f, 0f, 0f, 0f); Dirty(bg); }
            }

            var status = table.Find("StatusText") as RectTransform;
            if (status != null)
            {
                status.sizeDelta = new Vector2(1100f, 120f);
                Dirty(status);
                var t = status.GetComponent<TMP_Text>();
                if (t != null)
                {
                    t.enableAutoSizing = false;
                    t.fontSize = 36f;
                    Dirty(t);
                }
            }
        }

        var close = panel.Find("CloseButton") as RectTransform;
        if (close != null)
        {
            close.anchoredPosition = new Vector2(0f, -430f);
            close.sizeDelta = new Vector2(300f, 76f);
            Dirty(close);
            var t = close.GetComponentInChildren<TMP_Text>(true);
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (t != null)
            {
                if (font != null && t.font != font)
                {
                    t.font = font;
                    t.fontSharedMaterial = font.material;
                }
                t.enableAutoSizing = false;
                t.fontSize = 36f;
                t.fontStyle = (t.fontStyle & ~FontStyles.UpperCase) | FontStyles.LowerCase;
                Dirty(t);
            }
        }

        return true;
    }

    private static void Dirty(Object o)
    {
        EditorUtility.SetDirty(o);
        if (PrefabUtility.IsPartOfPrefabInstance(o))
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }

    private static Sprite Load(string path)
    {
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is Sprite s) return s;
        return null;
    }
}
