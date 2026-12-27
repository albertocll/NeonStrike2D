using TMPro;
using UnityEngine;

// Botón de elegir de un personaje de la versión completa. Mientras no se tiene, enseña el precio y
// compra; al desbloquearla vuelve a ser el botón de siempre.
public class CharacterLock : MonoBehaviour
{
    private const float LockedWidth = 560f;
    private const float LockedRise = 20f; // sube un poco el botón para que la nota no toque el borde
    private const float NoteGap = 54f;

    private TMP_Text label;
    private TMP_Text note;
    private LocalizedText localized;
    private RectTransform rect;
    private float normalWidth;
    private Vector2 normalPosition;

    // El botón ya está en la escena, dentro del panel de cada personaje.
    public static void Attach(GameObject panel, string character)
    {
        if (panel == null || FullVersion.CanPlay(character, false)) return;
        Transform button = panel.transform.Find("ConfirmButton" + character);
        if (button != null) button.gameObject.AddComponent<CharacterLock>().Setup();
    }

    // Se prepara con el panel aún apagado: Unity no deja añadir hijos mientras se está encendiendo.
    private void Setup()
    {
        rect = (RectTransform)transform;
        normalWidth = rect.sizeDelta.x;
        normalPosition = rect.anchoredPosition;
        label = GetComponentInChildren<TMP_Text>(true);
        localized = label.GetComponent<LocalizedText>();

        // Explicación debajo del botón.
        note = Instantiate(label, transform.parent);
        note.name = "FullVersionNote";
        if (note.TryGetComponent(out LocalizedText copy)) Destroy(copy);
        RectTransform noteRect = note.rectTransform;
        noteRect.anchorMin = rect.anchorMin;
        noteRect.anchorMax = rect.anchorMax;
        noteRect.pivot = rect.pivot;
        noteRect.anchoredPosition = normalPosition + new Vector2(0f, LockedRise - NoteGap);
        noteRect.sizeDelta = new Vector2(840f, 34f);
        note.fontSize = 32f;
        note.enableAutoSizing = false;
        note.color = Color.white;
        note.raycastTarget = false;
        Refresh();
    }

    private void OnEnable()
    {
        FullVersion.Changed += Refresh;
        FullVersionStore.Changed += Refresh;
        LanguageManager.Changed += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        FullVersion.Changed -= Refresh;
        FullVersionStore.Changed -= Refresh;
        LanguageManager.Changed -= Refresh;
    }

    private void Refresh()
    {
        if (note == null) return;

        bool owned = FullVersion.Owned;
        note.gameObject.SetActive(!owned);
        rect.sizeDelta = new Vector2(owned ? normalWidth : LockedWidth, rect.sizeDelta.y);
        rect.anchoredPosition = owned ? normalPosition : normalPosition + new Vector2(0f, LockedRise);

        // Su texto traducido se apaga mientras está cerrado, o volvería a poner "elegir" encima.
        if (localized != null) localized.enabled = owned;
        if (owned)
        {
            if (localized != null) localized.Apply();
            return;
        }
        label.text = LockedText();
        note.text = HudNumberFont.WrapAll(LanguageManager.Get("full.note")); // frase larga: en Roboto, que se lee
    }

    private static string LockedText()
    {
        if (!FullVersionStore.Supported) return LanguageManager.Get("full.androidOnly");
        switch (FullVersionStore.Current)
        {
            case FullVersionStore.State.Connecting: return LanguageManager.Get("full.connecting");
            case FullVersionStore.State.Ready: return LanguageManager.Format("full.buy", HudNumberFont.WrapAll(FullVersionStore.Price));
            case FullVersionStore.State.Buying: return LanguageManager.Get("full.buying");
            case FullVersionStore.State.PaymentPending: return LanguageManager.Get("full.pending");
            default: return LanguageManager.Get("full.retry");
        }
    }
}
