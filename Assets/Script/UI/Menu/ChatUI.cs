using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Chat 1 a 1 entre amigos online (issue #67) con moderación (issue #209): reportar, bloquear,
// límite de longitud y enlace a las normas del chat. El panel se crea por código, sin tocar
// escenas ni prefabs, y solo existe donde está MultiplayerUI (selección de personaje), nunca
// durante una partida. Los mensajes viven solo en memoria de esta sesión: no se guardan en
// disco ni en el servidor.
public static class ChatClientRules
{
    // Mismo límite que en el servidor (ChatRules.MaxMessageLength).
    public const int MaxMessageLength = 300;

    // Deja el texto listo para enviar: sin caracteres de control, espacios seguidos en uno solo
    // y recortado al límite. Null si no queda nada.
    public static string Clean(string message)
    {
        if (string.IsNullOrEmpty(message)) return null;

        var builder = new StringBuilder(message.Length);
        bool lastWasSpace = true;
        foreach (char c in message)
        {
            if (char.IsWhiteSpace(c))
            {
                if (!lastWasSpace) builder.Append(' ');
                lastWasSpace = true;
                continue;
            }
            if (char.IsControl(c)) continue;
            builder.Append(c);
            lastWasSpace = false;
        }

        string clean = builder.ToString().TrimEnd();
        if (clean.Length == 0) return null;
        return clean.Length <= MaxMessageLength ? clean : clean.Substring(0, MaxMessageLength).TrimEnd();
    }
}

// Historial en memoria por amigo y mensajes sin leer. Es estático para que sobreviva a los
// cambios de escena de la sesión; se vacía al cerrar sesión.
public static class ChatSessionStore
{
    public class Line
    {
        public bool Mine;
        public string From;
        public string Text;
    }

    private const int MaxLinesPerFriend = 200;
    private static readonly Dictionary<string, List<Line>> LinesByFriend = new Dictionary<string, List<Line>>();
    private static readonly Dictionary<string, int> UnreadByFriend = new Dictionary<string, int>();

    // Avisa de cambios en la conversación de un amigo (mensaje nuevo o leídos).
    public static event Action<string> Changed;

    public static void AddIncoming(string fromUsername, string message, bool conversationOpen)
    {
        Add(fromUsername, new Line { Mine = false, From = fromUsername, Text = message });
        if (!conversationOpen)
            UnreadByFriend[fromUsername] = Unread(fromUsername) + 1;
        Changed?.Invoke(fromUsername);
    }

    public static void AddOwn(string toUsername, string message)
    {
        Add(toUsername, new Line { Mine = true, From = null, Text = message });
        Changed?.Invoke(toUsername);
    }

    private static void Add(string username, Line line)
    {
        if (!LinesByFriend.TryGetValue(username, out var lines))
        {
            lines = new List<Line>();
            LinesByFriend[username] = lines;
        }
        lines.Add(line);
        if (lines.Count > MaxLinesPerFriend)
            lines.RemoveRange(0, lines.Count - MaxLinesPerFriend);
    }

    public static IReadOnlyList<Line> Lines(string username) =>
        LinesByFriend.TryGetValue(username, out var lines) ? lines : Array.Empty<Line>();

    public static int Unread(string username) =>
        UnreadByFriend.TryGetValue(username, out var count) ? count : 0;

    public static void MarkRead(string username)
    {
        if (Unread(username) == 0) return;
        UnreadByFriend[username] = 0;
        Changed?.Invoke(username);
    }

    public static void ClearAll()
    {
        LinesByFriend.Clear();
        UnreadByFriend.Clear();
    }
}

public class ChatUI : MonoBehaviour
{
    private static readonly Color PanelColor = new Color(0.04f, 0.06f, 0.13f, 0.97f);
    private static readonly Color AccentColor = new Color(0f, 0.9f, 1f, 1f);
    private static readonly Color MineColor = new Color(0.55f, 0.95f, 1f, 1f);
    private static readonly Color InputColor = new Color(0.1f, 0.13f, 0.24f, 1f);

    private Button _templateButton;
    private TMP_FontAsset _robotoFont;
    private GameObject _overlay;
    private TMP_Text _partnerText;
    private TMP_Text _statusText;
    private TMP_Text _placeholderText;
    private Transform _messagesContent;
    private ScrollRect _scrollRect;
    private TMP_InputField _input;
    private Button _blockButton;
    private GameObject _reasonRow;

    private string _partner;
    private bool _partnerBlocked;
    private bool _confirmBlock;
    private bool _built;

    public bool IsOpenWith(string username) =>
        _overlay != null && _overlay.activeSelf && _partner == username;

    // Lo llama MultiplayerUI al arrancar: el botón plantilla da el estilo Orbitron del menú.
    public void Init(Button templateButton)
    {
        _templateButton = templateButton;
        var settings = Resources.Load<NumberFontSettings>(NumberFontSettings.ResourcePath);
        _robotoFont = settings != null ? settings.NumberFont : null;
        Build();
    }

    private void OnEnable()
    {
        ChatSessionStore.Changed += OnStoreChanged;
        LanguageManager.Changed += OnLanguageChanged;
        if (NetworkManager.Instance != null)
            NetworkManager.Instance.OnChatError += OnChatError;
    }

    private void OnDisable()
    {
        ChatSessionStore.Changed -= OnStoreChanged;
        LanguageManager.Changed -= OnLanguageChanged;
        if (NetworkManager.Instance != null)
            NetworkManager.Instance.OnChatError -= OnChatError;
    }

    public void OpenChatWith(string username)
    {
        if (!_built) return;
        _partner = username;
        _confirmBlock = false;
        _partnerBlocked = false;
        _overlay.SetActive(true);
        _partnerText.text = username;
        SetStatus("");
        RefreshBlockButton();
        RefreshMessages();
        ChatSessionStore.MarkRead(username);
        _ = RefreshBlockedAsync(username);
    }

    public void Close()
    {
        _partner = null;
        _confirmBlock = false;
        if (_reasonRow != null) _reasonRow.SetActive(false);
        if (_overlay != null) _overlay.SetActive(false);
    }

    private async System.Threading.Tasks.Task RefreshBlockedAsync(string username)
    {
        if (ApiManager.Instance == null) return;
        var blocked = await ApiManager.Instance.GetBlockedAsync();
        if (_partner != username || blocked == null) return;
        _partnerBlocked = Array.IndexOf(blocked, username) >= 0;
        RefreshBlockButton();
        if (_partnerBlocked) SetStatus(LanguageManager.Get("chat.blocked"));
    }

    private void OnStoreChanged(string username)
    {
        if (!IsOpenWith(username)) return;
        RefreshMessages();
        ChatSessionStore.MarkRead(username);
    }

    private void OnLanguageChanged()
    {
        if (_placeholderText != null) _placeholderText.text = LanguageManager.Get("chat.placeholder");
        RefreshBlockButton();
        if (_partner != null) RefreshMessages();
    }

    private void OnChatError(string code, string message)
    {
        if (_partner == null) return;
        SetStatus(LanguageManager.ServerError(code, message, "chat.error"));
    }

    private async void OnSendClicked()
    {
        string message = ChatClientRules.Clean(_input.text);
        if (message == null || _partner == null) return;
        if (_partnerBlocked)
        {
            SetStatus(LanguageManager.Get("chat.blocked"));
            return;
        }
        _input.text = "";
        SetStatus("");
        // El mensaje propio se pinta cuando el servidor confirma la entrega (ChatMessageSent):
        // si está bloqueado o no sois amigos, no aparece como enviado.
        await NetworkManager.Instance.SendChatMessageAsync(_partner, message);
    }

    private void OnReportClicked()
    {
        _reasonRow.SetActive(!_reasonRow.activeSelf);
        if (_reasonRow.activeSelf) SetStatus(LanguageManager.Get("chat.reportHint"));
    }

    private async void OnReasonClicked(string reason)
    {
        _reasonRow.SetActive(false);
        if (_partner == null || ApiManager.Instance == null) return;
        bool ok = await ApiManager.Instance.ReportUserAsync(_partner, reason);
        SetStatus(LanguageManager.Get(ok ? "chat.reportSent" : "chat.error"));
    }

    private async void OnBlockClicked()
    {
        if (_partner == null || ApiManager.Instance == null) return;

        if (_partnerBlocked)
        {
            bool ok = await ApiManager.Instance.UnblockUserAsync(_partner);
            if (ok)
            {
                _partnerBlocked = false;
                SetStatus(LanguageManager.Get("chat.unblockDone"));
            }
            else SetStatus(LanguageManager.Get("chat.error"));
            RefreshBlockButton();
            return;
        }

        // Bloquear pide un segundo toque de confirmación.
        if (!_confirmBlock)
        {
            _confirmBlock = true;
            RefreshBlockButton();
            return;
        }

        bool blocked = await ApiManager.Instance.BlockUserAsync(_partner);
        _confirmBlock = false;
        if (blocked)
        {
            _partnerBlocked = true;
            SetStatus(LanguageManager.Get("chat.blockDone"));
        }
        else SetStatus(LanguageManager.Get("chat.error"));
        RefreshBlockButton();
    }

    private void RefreshBlockButton()
    {
        if (_blockButton == null) return;
        string key = _partnerBlocked ? "chat.unblock" : _confirmBlock ? "chat.confirm" : "chat.block";
        var label = _blockButton.GetComponentInChildren<TMP_Text>(true);
        MenuUiFactory.SetupLabel(label, LanguageManager.Get(key), 30f);
        MenuUiFactory.SetKey(label, key);
        if (_input != null) _input.interactable = !_partnerBlocked;
    }

    private void SetStatus(string text)
    {
        if (_statusText != null) _statusText.text = text;
    }

    private void RefreshMessages()
    {
        if (_messagesContent == null || _partner == null) return;
        foreach (Transform child in _messagesContent)
            Destroy(child.gameObject);

        var lines = ChatSessionStore.Lines(_partner);
        if (lines.Count == 0)
            AddLineText(LanguageManager.Get("chat.empty"), false, true);
        foreach (var line in lines)
        {
            string who = line.Mine ? LanguageManager.Get("chat.you") : line.From;
            AddLineText(who + ": " + line.Text, line.Mine, false);
        }

        Canvas.ForceUpdateCanvases();
        if (_scrollRect != null) _scrollRect.verticalNormalizedPosition = 0f;
    }

    private void AddLineText(string text, bool mine, bool dimmed)
    {
        var go = new GameObject("Line", typeof(RectTransform));
        go.transform.SetParent(_messagesContent, false);
        var label = go.AddComponent<TextMeshProUGUI>();
        if (_robotoFont != null) label.font = _robotoFont;
        label.text = text;
        label.richText = false; // lo que escribe un jugador es texto, nunca etiquetas TMP
        label.fontSize = 34f;
        label.enableAutoSizing = false;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.alignment = mine ? TextAlignmentOptions.Right : TextAlignmentOptions.Left;
        label.color = dimmed ? new Color(1f, 1f, 1f, 0.55f) : mine ? MineColor : Color.white;
        label.raycastTarget = false;
    }

    // ── Construcción del panel por código ────────────────────────────────────

    private void Build()
    {
        if (_built || _templateButton == null) return;
        var canvas = GetComponentInParent<Canvas>();
        if (canvas == null) return;
        _built = true;

        _overlay = CreateRect("ChatOverlay", canvas.transform);
        Stretch(_overlay.GetComponent<RectTransform>());
        var dim = _overlay.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0.02f, 0.7f);

        var panel = CreateRect("ChatPanel", _overlay.transform);
        var panelRect = panel.GetComponent<RectTransform>();
        panelRect.anchorMin = panelRect.anchorMax = panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(1150f, 920f);
        panel.AddComponent<Image>().color = PanelColor;
        var outline = panel.AddComponent<Outline>();
        outline.effectColor = AccentColor;
        outline.effectDistance = new Vector2(2f, -2f);

        // Título en Orbitron y nombre del amigo en Roboto (puede llevar mayúsculas y cifras).
        var templateLabel = _templateButton.GetComponentInChildren<TMP_Text>(true);
        var title = MenuUiFactory.CreateText(templateLabel, panel.transform, "Title", "chat.title",
            new Vector2(300f, 60f), 44f, false);
        Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -85f), new Vector2(330f, -25f));
        title.alignment = TextAlignmentOptions.MidlineLeft;
        title.richText = false; // cabecera sin etiquetas TMP, igual que los mensajes

        _partnerText = CreateRobotoText(panel.transform, "Partner", 40f, Color.white);
        Place(_partnerText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(340f, -85f), new Vector2(-30f, -25f));
        _partnerText.alignment = TextAlignmentOptions.MidlineLeft;

        // Mensajes con scroll.
        var scrollGo = CreateRect("Messages", panel.transform);
        Place(scrollGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(30f, 285f), new Vector2(-30f, -105f));
        scrollGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
        _scrollRect = scrollGo.AddComponent<ScrollRect>();
        _scrollRect.horizontal = false;
        _scrollRect.vertical = true;
        _scrollRect.movementType = ScrollRect.MovementType.Clamped;

        var viewport = CreateRect("Viewport", scrollGo.transform);
        Stretch(viewport.GetComponent<RectTransform>());
        viewport.AddComponent<RectMask2D>();

        var content = CreateRect("Content", viewport.transform);
        var contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.offsetMin = new Vector2(16f, 0f);
        contentRect.offsetMax = new Vector2(-16f, 0f);
        var layout = content.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        _messagesContent = content.transform;
        _scrollRect.viewport = viewport.GetComponent<RectTransform>();
        _scrollRect.content = contentRect;

        _statusText = CreateRobotoText(panel.transform, "Status", 30f, new Color(1f, 0.85f, 0.4f, 1f));
        Place(_statusText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(30f, 175f), new Vector2(-30f, 220f));
        _statusText.alignment = TextAlignmentOptions.MidlineLeft;

        // Motivos del reporte (ocultos hasta pulsar reportar).
        _reasonRow = CreateRect("ReasonRow", panel.transform);
        Place(_reasonRow.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(30f, 225f), new Vector2(-30f, 277f));
        var reasonLayout = _reasonRow.AddComponent<HorizontalLayoutGroup>();
        reasonLayout.spacing = 16f;
        reasonLayout.childAlignment = TextAnchor.MiddleLeft;
        reasonLayout.childControlWidth = false;
        reasonLayout.childControlHeight = false;
        reasonLayout.childForceExpandWidth = false;
        reasonLayout.childForceExpandHeight = false;
        MenuUiFactory.CloneButton(_templateButton, _reasonRow.transform, "ReasonHarassment", "chat.reason.harassment",
            new Vector2(240f, 52f), 30f, () => OnReasonClicked("harassment"));
        MenuUiFactory.CloneButton(_templateButton, _reasonRow.transform, "ReasonSpam", "chat.reason.spam",
            new Vector2(200f, 52f), 30f, () => OnReasonClicked("spam"));
        MenuUiFactory.CloneButton(_templateButton, _reasonRow.transform, "ReasonOther", "chat.reason.other",
            new Vector2(200f, 52f), 30f, () => OnReasonClicked("other"));
        MenuUiFactory.CloneButton(_templateButton, _reasonRow.transform, "ReasonCancel", "chat.cancel",
            new Vector2(240f, 52f), 30f, () => _reasonRow.SetActive(false));
        _reasonRow.SetActive(false);

        // Campo de escritura en Roboto, con el mismo límite que el servidor.
        BuildInput(panel.transform);

        var send = MenuUiFactory.CloneButton(_templateButton, panel.transform, "Send", "chat.send",
            new Vector2(220f, 72f), 34f, OnSendClicked);
        Place(send.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-250f, 95f), new Vector2(-30f, 167f));

        // Fila de moderación: reportar, bloquear, normas del chat y cerrar.
        var report = MenuUiFactory.CloneButton(_templateButton, panel.transform, "Report", "chat.report",
            new Vector2(260f, 64f), 30f, OnReportClicked);
        Place(report.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 15f), new Vector2(290f, 79f));

        _blockButton = MenuUiFactory.CloneButton(_templateButton, panel.transform, "Block", "chat.block",
            new Vector2(300f, 64f), 30f, OnBlockClicked);
        Place(_blockButton.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(310f, 15f), new Vector2(610f, 79f));

        var policy = MenuUiFactory.CloneButton(_templateButton, panel.transform, "Policy", "chat.policy",
            new Vector2(300f, 64f), 30f, () => Application.OpenURL(LegalLinks.ChatPolicyUrl));
        Place(policy.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(630f, 15f), new Vector2(930f, 79f));

        var close = MenuUiFactory.CloneButton(_templateButton, panel.transform, "Close", "common.close",
            new Vector2(190f, 64f), 30f, Close);
        Place(close.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-220f, 15f), new Vector2(-30f, 79f));

        _overlay.SetActive(false);
    }

    private void BuildInput(Transform panel)
    {
        var go = CreateRect("Input", panel);
        Place(go.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(30f, 95f), new Vector2(-270f, 167f));
        go.AddComponent<Image>().color = InputColor;

        var textArea = CreateRect("TextArea", go.transform);
        Stretch(textArea.GetComponent<RectTransform>(), 14f, 6f);
        textArea.AddComponent<RectMask2D>();

        var text = CreateRobotoText(textArea.transform, "Text", 34f, Color.white);
        Stretch(text.rectTransform);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.richText = false;

        _placeholderText = CreateRobotoText(textArea.transform, "Placeholder", 34f, new Color(1f, 1f, 1f, 0.4f));
        Stretch(_placeholderText.rectTransform);
        _placeholderText.alignment = TextAlignmentOptions.MidlineLeft;
        _placeholderText.text = LanguageManager.Get("chat.placeholder");

        _input = go.AddComponent<TMP_InputField>();
        _input.textViewport = textArea.GetComponent<RectTransform>();
        _input.textComponent = text;
        _input.placeholder = _placeholderText;
        _input.characterLimit = ChatClientRules.MaxMessageLength;
        _input.lineType = TMP_InputField.LineType.SingleLine;
        _input.richText = false;
        _input.onSubmit.AddListener(_ => OnSendClicked());
    }

    private TMP_Text CreateRobotoText(Transform parent, string name, float fontSize, Color color)
    {
        var go = CreateRect(name, parent);
        var text = go.AddComponent<TextMeshProUGUI>();
        if (_robotoFont != null) text.font = _robotoFont;
        text.fontSize = fontSize;
        text.enableAutoSizing = false;
        text.color = color;
        text.richText = false; // nombre del amigo y estado: texto, nunca etiquetas TMP
        text.raycastTarget = false;
        return text;
    }

    private static GameObject CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void Stretch(RectTransform rect, float padX = 0f, float padY = 0f)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padX, padY);
        rect.offsetMax = new Vector2(-padX, -padY);
    }

    private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }
}
