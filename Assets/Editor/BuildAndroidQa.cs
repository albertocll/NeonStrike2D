using System.IO;
using System.Linq;
using System.Xml;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// APK de prueba: juega solo (QaRunner) y se instala al lado del juego de Google Play,
// con otro identificador. Va firmado con la clave de depuración, sin la keystore de subida.
public class BuildAndroidQa : IPostGenerateGradleAndroidProject
{
    private const string AndroidNs = "http://schemas.android.com/apk/res/android";
    private static bool building;

    public int callbackOrder => 100;

    [MenuItem("NeonStrike2D/APK de prueba automática")]
    public static void Build() => Build(BuildOptions.None);

    [MenuItem("NeonStrike2D/APK de prueba automática (instalar y lanzar)")]
    public static void BuildAndRun() => Build(BuildOptions.AutoRunPlayer);

    [MenuItem("NeonStrike2D/Prueba automática en el Editor")]
    public static void RunInEditor()
    {
        SessionState.SetBool(QaRunner.EditorFlag, true);
        EditorApplication.isPlaying = true;
    }

    [MenuItem("NeonStrike2D/Grabar partida para redes")]
    public static void RunCapture()
    {
        SessionState.SetBool(GameplayCapture.EditorFlag, true);
        EditorApplication.isPlaying = true;
    }

    private static void Build(BuildOptions options)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            Debug.LogError("[BuildAndroidQa] Cambia antes la plataforma a Android.");
            return;
        }

        NamedBuildTarget android = NamedBuildTarget.Android;
        string id = PlayerSettings.GetApplicationIdentifier(android);
        string product = PlayerSettings.productName;
        ScriptingImplementation backend = PlayerSettings.GetScriptingBackend(android);
        AndroidArchitecture architectures = PlayerSettings.Android.targetArchitectures;
        bool keystore = PlayerSettings.Android.useCustomKeystore;
        bool bundle = EditorUserBuildSettings.buildAppBundle;

        const string path = "Builds/Android/NeonStrike2D-prueba.apk";
        Directory.CreateDirectory(Path.GetDirectoryName(path));

        try
        {
            building = true;
            PlayerSettings.SetApplicationIdentifier(android, id + ".qa");
            PlayerSettings.productName = product + " QA";
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.useCustomKeystore = false;
            EditorUserBuildSettings.buildAppBundle = false;

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = options,
                extraScriptingDefines = new[] { "NEONSTRIKE_QA" },
            });

            if (report.summary.result == BuildResult.Succeeded)
                Debug.Log($"[BuildAndroidQa] {path} ({report.summary.totalSize / (1024 * 1024)} MB)");
            else
                Debug.LogError($"[BuildAndroidQa] La build ha fallado: {report.summary.result}");
        }
        finally
        {
            building = false;
            PlayerSettings.SetApplicationIdentifier(android, id);
            PlayerSettings.productName = product;
            PlayerSettings.SetScriptingBackend(android, backend);
            PlayerSettings.Android.targetArchitectures = architectures;
            PlayerSettings.Android.useCustomKeystore = keystore;
            EditorUserBuildSettings.buildAppBundle = bundle;
            AssetDatabase.SaveAssets();
        }
    }

    // Firebase Test Lab arranca el juego con la acción TEST_LOOP. Solo se añade al APK de prueba.
    public void OnPostGenerateGradleAndroidProject(string path)
    {
        if (!building) return;

        string file = Path.Combine(path, "src/main/AndroidManifest.xml");
        var xml = new XmlDocument();
        xml.Load(file);

        foreach (XmlElement activity in xml.SelectNodes("/manifest/application/activity").Cast<XmlElement>().ToList())
        {
            if (!activity.GetAttribute("name", AndroidNs).StartsWith("com.unity3d.player.UnityPlayer")) continue;
            XmlElement filter = xml.CreateElement("intent-filter");
            filter.AppendChild(Node(xml, "action", "name", "com.google.intent.action.TEST_LOOP"));
            filter.AppendChild(Node(xml, "category", "name", "android.intent.category.DEFAULT"));
            filter.AppendChild(Node(xml, "data", "mimeType", "application/javascript"));
            activity.AppendChild(filter);
        }

        xml.Save(file);
    }

    private static XmlElement Node(XmlDocument xml, string tag, string attribute, string value)
    {
        XmlElement node = xml.CreateElement(tag);
        node.SetAttribute(attribute, AndroidNs, value);
        return node;
    }
}
