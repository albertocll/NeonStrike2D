using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Build para Google Play (issue #276): AAB con IL2CPP y solo ARM64, firmado con la clave de subida.
// El menu abre una ventana que pide la contrasena. Se usa para esa build y se borra: no se guarda
// en el proyecto ni en el repo. Los ajustes de firma vuelven a como estaban al terminar.
public class BuildAndroidAab : EditorWindow
{
    private string keystore;
    private string alias = "subida";
    private string password = "";

    [MenuItem("NeonStrike2D/Build Android (AAB)")]
    public static void Open()
    {
        var window = GetWindow<BuildAndroidAab>(true, "Firmar para Google Play");
        window.minSize = new Vector2(460, 210);
    }

    private void OnEnable()
    {
        bool configured = PlayerSettings.Android.useCustomKeystore && File.Exists(PlayerSettings.Android.keystoreName);
        keystore = configured
            ? PlayerSettings.Android.keystoreName
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ClavesAndroid", "neonstrike2d-subida.keystore");
        if (configured && !string.IsNullOrEmpty(PlayerSettings.Android.keyaliasName))
            alias = PlayerSettings.Android.keyaliasName;
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Version", PlayerSettings.bundleVersion + " (codigo " + PlayerSettings.Android.bundleVersionCode + ")");
        keystore = EditorGUILayout.TextField("Clave de subida", keystore);
        if (GUILayout.Button("Buscar la clave"))
        {
            string chosen = EditorUtility.OpenFilePanel("Clave de subida", "", "");
            if (!string.IsNullOrEmpty(chosen)) keystore = chosen;
        }
        alias = EditorGUILayout.TextField("Alias", alias);
        password = EditorGUILayout.PasswordField("Contrasena", password);

        bool found = File.Exists(keystore);
        if (!found) EditorGUILayout.HelpBox("No encuentro la clave en esa ruta.", MessageType.Warning);

        EditorGUI.BeginDisabledGroup(!found || string.IsNullOrEmpty(alias) || string.IsNullOrEmpty(password));
        if (GUILayout.Button("Generar version firmada"))
        {
            string file = keystore, name = alias, secret = password;
            password = "";
            Close();
            EditorApplication.delayCall += () => Build(file, name, secret);
        }
        EditorGUI.EndDisabledGroup();
    }

    private static void Build(string keystoreFile, string keyAlias, string secret)
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            EditorUtility.DisplayDialog("Firmar para Google Play", "Cambia antes la plataforma a Android en Build Profiles.", "Vale");
            return;
        }

        bool oldCustom = PlayerSettings.Android.useCustomKeystore;
        string oldKeystore = PlayerSettings.Android.keystoreName;
        string oldAlias = PlayerSettings.Android.keyaliasName;
        bool oldBundle = EditorUserBuildSettings.buildAppBundle;
        string path = Path.Combine("Builds", "Android", "NeonStrike2D-" + PlayerSettings.bundleVersion + ".aab");
        bool ok = false;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            EditorUserBuildSettings.buildAppBundle = true;

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystoreFile;
            PlayerSettings.Android.keyaliasName = keyAlias;
            PlayerSettings.Android.keystorePass = secret;
            PlayerSettings.Android.keyaliasPass = secret;

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = path,
                target = BuildTarget.Android,
                options = BuildOptions.None,
            });
            ok = report.summary.result == BuildResult.Succeeded;
            if (ok) Debug.Log("[BuildAndroidAab] " + path + " firmado");
            else Debug.LogError("[BuildAndroidAab] La build ha fallado: " + report.summary.result);
        }
        finally
        {
            PlayerSettings.Android.keystorePass = "";
            PlayerSettings.Android.keyaliasPass = "";
            PlayerSettings.Android.keystoreName = oldKeystore;
            PlayerSettings.Android.keyaliasName = oldAlias;
            PlayerSettings.Android.useCustomKeystore = oldCustom;
            EditorUserBuildSettings.buildAppBundle = oldBundle;
        }

        if (ok) EditorUtility.RevealInFinder(path);
        EditorUtility.DisplayDialog("Firmar para Google Play",
            ok ? "Lista y firmada:\n" + path : "No ha salido. Mira la consola; si habla de keystore, es la contrasena.", "Vale");
    }
}
