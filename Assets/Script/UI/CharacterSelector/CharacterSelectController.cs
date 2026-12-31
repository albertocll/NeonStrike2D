using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CharacterSelectController : MonoBehaviour
{
    [Header("Info Panels")]
    public GameObject infoPanel_Violet;
    public GameObject infoPanel_Cyrus;
    public GameObject infoPanel_Nyx;
    public GameObject infoPanel_Atlas;

    [Header("Diamantes (issue #201)")]
    [SerializeField] private TMP_Text titleText;

    private TMP_Text diamondsText;
    private int diamondsAmount;
    private bool diamondsShown;

    private void Awake()
    {
        CharacterLock.Attach(infoPanel_Cyrus, "Cyrus");
        CharacterLock.Attach(infoPanel_Nyx, "Nyx");
        CharacterLock.Attach(infoPanel_Atlas, "Atlas");
    }

    private void OnEnable() => LanguageManager.Changed += RefreshDiamonds;

    private void OnDisable() => LanguageManager.Changed -= RefreshDiamonds;

    private async void Start()
    {
        FullVersionStore.Connect();

        if (ApiManager.Instance == null) return;
        int? diamonds = await ApiManager.Instance.GetDiamondsAsync();
        if (this != null && diamonds.HasValue) ShowDiamonds(diamonds.Value);
    }

    // Saldo arriba a la derecha, con la fuente del título. Sin sesión no aparece.
    public void ShowDiamonds(int amount)
    {
        if (titleText == null) return;
        diamondsAmount = amount;
        diamondsShown = true;
        if (diamondsText == null)
        {
            diamondsText = Instantiate(titleText, titleText.canvas.rootCanvas.transform);
            diamondsText.name = "DiamondsText";
            if (diamondsText.TryGetComponent(out LocalizedText localized)) Destroy(localized);
            // Justo encima del título y debajo de los paneles.
            diamondsText.transform.SetSiblingIndex(titleText.transform.parent.GetSiblingIndex() + 1);
            var rect = diamondsText.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-40f, -40f);
            rect.sizeDelta = new Vector2(700f, 60f);
            diamondsText.fontSize = 44f;
            diamondsText.alignment = TextAlignmentOptions.MidlineRight;
            diamondsText.color = new Color(0f, 0.898f, 1f, 1f);
        }
        RefreshDiamonds();
    }

    // Al cambiar de idioma con el saldo ya en pantalla, el texto se rehace en el nuevo idioma.
    private void RefreshDiamonds()
    {
        if (!diamondsShown || diamondsText == null) return;
        diamondsText.text = LanguageManager.Format("select.diamonds", HudNumberFont.Wrap(diamondsAmount));
    }

    public void ClickViolet() => ShowPanel(infoPanel_Violet);
    public void ClickCyrus()  => ShowPanel(infoPanel_Cyrus);
    public void ClickNyx()    => ShowPanel(infoPanel_Nyx);
    public void ClickAtlas()  => ShowPanel(infoPanel_Atlas);

    public void DeployViolet() => Deploy("Violet");
    public void DeployCyrus()  => Deploy("Cyrus");
    public void DeployNyx()    => Deploy("Nyx");
    public void DeployAtlas()  => Deploy("Atlas");

    public void CloseAllCharacterPanels()
    {
        SafeSetActive(infoPanel_Violet, false);
        SafeSetActive(infoPanel_Cyrus,  false);
        SafeSetActive(infoPanel_Nyx,    false);
        SafeSetActive(infoPanel_Atlas,  false);
    }

    private void Deploy(string characterName)
    {
        if (!FullVersion.CanPlay(characterName))
        {
            FullVersionStore.Buy();
            return;
        }

        GameData.SelectedCharacter = characterName;

        if (!string.IsNullOrEmpty(GameData.RoomId))
        {
            // Multijugador: avisamos al backend que estamos listos.
            // La escena se carga cuando llegue OnGameStart (cuando el rival también esté listo).
            _ = NetworkManager.Instance.SendPlayerReadyAsync(GameData.RoomId, characterName);
        }
        else
        {
            // Single player: cargar directamente.
            LevelManager.StartNewRun();
        }
    }

    private void ShowPanel(GameObject target)
    {
        CloseAllCharacterPanels();
        SafeSetActive(target, true);
    }

    private void SafeSetActive(GameObject go, bool value)
    {
        if (go != null) go.SetActive(value);
    }
}