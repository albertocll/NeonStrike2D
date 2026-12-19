using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Herramienta del issue #344: HUD de los siete niveles con las etiquetas en
// Orbitronio y las cifras en Roboto (vía HudNumberFont).
public static class HudStyle
{
    private const string LabelFont = "Assets/Fonts/Orbitronio SDF.asset";
    private const string NumberFont = "Assets/Fonts/Roboto-VariableFont_wdth,wght SDF.asset";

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

    [MenuItem("NeonStrike2D/Fuentes del HUD (siete niveles)")]
    public static void RunAll()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var original = EditorSceneManager.GetActiveScene().path;
        var label = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(LabelFont);
        var number = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(NumberFont);

        foreach (var path in Levels)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var texts = new[]
            {
                Field<PlayerHealthUI>("healthText"),
                Field<ScoreManager>("scoreText"),
                Field<WaveManager>("waveText"),
            };

            Canvas canvas = null;
            foreach (var t in texts)
            {
                if (t == null) continue;
                t.font = label;
                t.fontSharedMaterial = label.material;
                t.fontStyle = (t.fontStyle & ~FontStyles.UpperCase) | FontStyles.LowerCase;
                t.enableAutoSizing = false;
                t.fontSize = 48f;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.overflowMode = TextOverflowModes.Overflow;
                t.richText = true;
                Dirty(t);
                if (canvas == null) canvas = t.canvas != null ? t.canvas.rootCanvas : t.GetComponentInParent<Canvas>(true);
            }

            if (canvas != null)
            {
                var holder = canvas.GetComponent<HudNumberFont>();
                if (holder == null) holder = canvas.gameObject.AddComponent<HudNumberFont>();
                var so = new SerializedObject(holder);
                so.FindProperty("numberFont").objectReferenceValue = number;
                so.ApplyModifiedPropertiesWithoutUndo();
                Dirty(holder);
                EditorSceneManager.SaveScene(scene);
            }
        }

        if (!string.IsNullOrEmpty(original))
            EditorSceneManager.OpenScene(original, OpenSceneMode.Single);

        Debug.Log("[HUD] Etiquetas en Orbitronio y cifras en Roboto en los siete niveles.");
    }

    private static TMP_Text Field<T>(string field) where T : Component
    {
        var owner = Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
        if (owner == null) return null;
        var prop = new SerializedObject(owner).FindProperty(field);
        return prop != null ? prop.objectReferenceValue as TMP_Text : null;
    }

    private static void Dirty(Object o)
    {
        EditorUtility.SetDirty(o);
        if (PrefabUtility.IsPartOfPrefabInstance(o))
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);
    }
}
