using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Ajuste "disparo manual" de Opciones (issue #252): activado, en movil se apunta y se
// dispara con el segundo joystick; desactivado, el disparo es automatico como siempre.
// Se guarda en PlayerPrefs (ManualFireSettings) y se mantiene al reiniciar.
//
// Va en su propio componente, creado por codigo al cargar la escena del menu, para no
// tocar OptionsMenu.cs: hay varios PR abiertos que lo modifican y asi no chocan.
[RequireComponent(typeof(OptionsMenu))]
public class ManualFireOptionsToggle : MonoBehaviour
{
    private const string KeyManualFire = "options.manualFire";
    private const float ToggleFontSize = 34f;
    private static readonly Vector2 ToggleSize = new Vector2(330f, 40f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        var options = FindFirstObjectByType<OptionsMenu>(FindObjectsInactive.Include);
        if (options != null && options.GetComponent<ManualFireOptionsToggle>() == null)
            options.gameObject.AddComponent<ManualFireOptionsToggle>();
    }

    private void Start()
    {
        var options = GetComponent<OptionsMenu>();
        if (options.sfxToggle == null || options.leftHandedRow == null)
        {
            Debug.LogWarning("[ManualFireOptionsToggle] Falta el toggle de efectos o la fila de modo zurdo; no se crea el ajuste de disparo manual.");
            return;
        }
        if (options.leftHandedRow.parent.Find("FilaDisparoManual") != null) return;

        // Fila nueva clonada de la de modo zurdo, justo debajo de ella: la ventana de
        // Opciones crece con su layout, sin tocar la escena.
        var row = Instantiate(options.leftHandedRow.gameObject, options.leftHandedRow.parent);
        row.name = "FilaDisparoManual";
        for (int i = row.transform.childCount - 1; i >= 0; i--)
            Destroy(row.transform.GetChild(i).gameObject);
        row.transform.SetSiblingIndex(options.leftHandedRow.GetSiblingIndex() + 1);

        var toggle = Instantiate(options.sfxToggle, row.transform);
        toggle.name = "ManualFireToggle";
        toggle.onValueChanged = new Toggle.ToggleEvent(); // sin los listeners del toggle de efectos
        ((RectTransform)toggle.transform).sizeDelta = ToggleSize;

        var label = toggle.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            MenuUiFactory.SetKey(label, KeyManualFire);
            label.enableAutoSizing = false;
            label.fontSize = ToggleFontSize;
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }

        toggle.isOn = ManualFireSettings.Manual;
        toggle.onValueChanged.AddListener(isOn => ManualFireSettings.Manual = isOn);
    }
}
