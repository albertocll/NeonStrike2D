using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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

    private void OnEnable() => LanguageManager.Changed += RefreshDiamonds;

    private void OnDisable() => LanguageManager.Changed -= RefreshDiamonds;

    private static readonly string[] Characters = { "Violet", "Cyrus", "Nyx", "Atlas" };
    private SkinShopController shop;
    private UpgradesController upgrades;

    private void Awake()
    {
        CharacterLock.Attach(infoPanel_Cyrus, "Cyrus");
        CharacterLock.Attach(infoPanel_Nyx, "Nyx");
        CharacterLock.Attach(infoPanel_Atlas, "Atlas");
        BuildShop();
        SkinShop.Changed += OnShopChanged;
        CharacterUpgrades.Changed += OnUpgradesChanged;
        RefreshSkins();
    }

    private void OnDestroy()
    {
        SkinShop.Changed -= OnShopChanged;
        CharacterUpgrades.Changed -= OnUpgradesChanged;
    }

    private async void Start()
    {
        FullVersionStore.Connect();

        if (ApiManager.Instance == null) return;
        int? diamonds = await ApiManager.Instance.GetDiamondsAsync();
        if (this != null && diamonds.HasValue) ShowDiamonds(diamonds.Value);

        // Mejoras compradas (issue #202): se cargan aquí para aplicarlas al aparecer la nave.
        // Sin sesión no hay mejoras y se limpia lo que hubiera de otra cuenta.
        if (NetworkManager.Instance == null || string.IsNullOrEmpty(NetworkManager.Instance.Token))
            CharacterUpgrades.Clear();
        else
            await CharacterUpgrades.LoadAsync();
    }

    // Tienda de skins (issue #115): botón entre "volver" y "amigos", y el panel por encima de los demás
    // menos de las invitaciones, que tienen que poder aparecer siempre.
    private void BuildShop()
    {
        if (titleText == null || infoPanel_Violet == null) return;
        Transform canvas = titleText.canvas.rootCanvas.transform;
        Transform friends = canvas.Find("ButtonFriends"); // ButtonBack no vale de plantilla: lleva BackButton
        Transform close = infoPanel_Violet.transform.Find("ExitButtonViolet");
        if (friends == null || close == null) return;

        var template = friends.GetComponent<Button>();
        var size = ((RectTransform)friends).sizeDelta;
        float fontSize = friends.GetComponentInChildren<TMP_Text>(true).fontSize;
        var open = MenuUiFactory.CloneButton(template, canvas, "ButtonShop", "shop.open", size, fontSize, OpenShop);
        var rect = (RectTransform)open.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, ((RectTransform)friends).anchoredPosition.y);
        rect.SetSiblingIndex(friends.GetSiblingIndex() + 1);

        shop = SkinShopController.Create(canvas, infoPanel_Violet.GetComponent<Image>(), close.GetComponent<Button>(), template, ShipOf);
        Transform invite = canvas.Find("ReceiveInvitePanel");
        if (invite != null) shop.transform.SetSiblingIndex(invite.GetSiblingIndex());

        // Mejoras de stats (issue #202): botón a la izquierda del de la tienda y panel igual.
        var openUpgrades = MenuUiFactory.CloneButton(template, canvas, "ButtonUpgrades", "upgrades.open", size, fontSize, OpenUpgrades);
        var upgradesRect = (RectTransform)openUpgrades.transform;
        upgradesRect.anchorMin = upgradesRect.anchorMax = upgradesRect.pivot = new Vector2(0.5f, 0f);
        upgradesRect.anchoredPosition = new Vector2(-(size.x + 20f), ((RectTransform)friends).anchoredPosition.y);
        upgradesRect.SetSiblingIndex(friends.GetSiblingIndex() + 1);

        upgrades = UpgradesController.Create(canvas, infoPanel_Violet.GetComponent<Image>(), close.GetComponent<Button>(), template, ShipOf);
        if (invite != null) upgrades.transform.SetSiblingIndex(invite.GetSiblingIndex());
    }

    public void OpenShop()
    {
        CloseAllCharacterPanels();
        if (shop != null) shop.Open();
    }

    public void OpenUpgrades()
    {
        CloseAllCharacterPanels();
        if (upgrades != null) upgrades.Open();
    }

    // Tras comprar cambia el saldo, y tras equipar, los colores de las naves.
    private void OnShopChanged()
    {
        if (SkinShop.IsLoaded) ShowDiamonds(SkinShop.Diamonds);
        RefreshSkins();
    }

    // Comprar una mejora también cambia el saldo que se enseña arriba.
    private void OnUpgradesChanged()
    {
        if (CharacterUpgrades.IsLoaded) ShowDiamonds(CharacterUpgrades.Diamonds);
    }

    // Las naves de esta pantalla llevan puesta la skin equipada.
    private void RefreshSkins()
    {
        foreach (string character in Characters)
        {
            Material skin = SkinLook.MaterialOf(SkinShop.EquippedFor(character));
            foreach (Image portrait in PortraitsOf(character))
                if (portrait != null) portrait.material = skin; // null deja el material de siempre
        }
    }

    private Image[] PortraitsOf(string character)
    {
        Transform slot = titleText == null ? null : titleText.canvas.rootCanvas.transform.Find($"CharacterGrid/Slot_{character}/Portrait");
        return new[] { slot == null ? null : slot.GetComponent<Image>(), PanelPortrait(character) };
    }

    private Image PanelPortrait(string character)
    {
        GameObject panel = character switch
        {
            "Violet" => infoPanel_Violet,
            "Cyrus" => infoPanel_Cyrus,
            "Nyx" => infoPanel_Nyx,
            "Atlas" => infoPanel_Atlas,
            _ => null,
        };
        Transform portrait = panel == null ? null : panel.transform.Find("Portrait");
        return portrait == null ? null : portrait.GetComponent<Image>();
    }

    private Sprite PortraitSprite(string character)
    {
        Image portrait = PanelPortrait(character);
        return portrait == null ? null : portrait.sprite;
    }

    // El servidor manda el personaje en minúscula.
    private Sprite ShipOf(string character)
    {
        foreach (string name in Characters)
            if (string.Equals(name, character, System.StringComparison.OrdinalIgnoreCase)) return PortraitSprite(name);
        return null;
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
            // Encima de todo: la tienda oscurece el fondo y el saldo tiene que seguir viéndose.
            diamondsText.raycastTarget = false;
            diamondsText.transform.SetAsLastSibling();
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