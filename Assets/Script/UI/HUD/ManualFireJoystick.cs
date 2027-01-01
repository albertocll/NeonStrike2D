using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Segundo joystick, solo para disparar (issue #252). No vive en las escenas: lo crea
// WeaponController por codigo clonando el joystick de movimiento (mismo aspecto, teñido
// de naranja) en el lado contrario. Aparece bajo el dedo al tocar, como el de movimiento;
// al arrastrar apunta y al soltar avisa al arma, que decide si dispara o cancela.
//
// Queda justo despues del joystick de movimiento en la jerarquia del HUD, por debajo de
// los botones de dash y pausa: tocarlos no activa esta zona.
public class ManualFireJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    private static readonly Color Tint = new Color(1f, 0.55f, 0.15f, 1f);

    private RectTransform area;
    private RectTransform container;
    private RectTransform handle;
    private WeaponController weapon;
    private float range = 100f;

    private float pressTime;
    private float maxMagnitude;
    private Vector2 rawDirection;

    // Crea el joystick de disparo clonando el de movimiento. Devuelve null si no hay
    // joystick de movimiento en la escena (por ejemplo, en el menu).
    public static ManualFireJoystick Create(Joystick movement, WeaponController weapon)
    {
        if (movement == null || weapon == null) return null;

        // Se clona apagado para que el Joystick clonado no llegue a despertar: su Awake
        // reflejaria otra vez los botones del HUD en modo zurdo. Se quita antes de encender.
        bool movementWasActive = movement.gameObject.activeSelf;
        movement.gameObject.SetActive(false);
        var clone = Instantiate(movement.gameObject, movement.transform.parent);
        movement.gameObject.SetActive(movementWasActive);

        clone.name = "FireJoystickArea";
        DestroyImmediate(clone.GetComponent<Joystick>());

        var fire = clone.AddComponent<ManualFireJoystick>();
        fire.weapon = weapon;
        fire.range = movement.Range > 0f ? movement.Range : 100f;
        fire.area = (RectTransform)clone.transform;
        fire.container = FindChild(fire.area, "JoystickContainer");
        fire.handle = FindChild(fire.area, "JoystickHandle");
        if (fire.container == null || fire.handle == null)
        {
            Destroy(clone);
            return null;
        }

        // Lado contrario al de movimiento; con modo zurdo (#232) los dos cambian de lado.
        bool onLeft = ManualFireLogic.FireJoystickOnLeft(Joystick.LeftHanded);
        fire.area.anchorMin = new Vector2(onLeft ? 0f : 0.5f, 0f);
        fire.area.anchorMax = new Vector2(onLeft ? 0.5f : 1f, 1f);
        fire.area.offsetMin = fire.area.offsetMax = Vector2.zero;

        // Justo tras el de movimiento: dash y pausa quedan por encima y no lo activan.
        clone.transform.SetSiblingIndex(movement.transform.GetSiblingIndex() + 1);

        foreach (var image in fire.container.GetComponentsInChildren<Image>(true))
            image.color *= Tint;

        fire.container.gameObject.SetActive(false);
        clone.SetActive(true);
        return fire;
    }

    private static RectTransform FindChild(Transform parent, string childName)
    {
        foreach (var child in parent.GetComponentsInChildren<RectTransform>(true))
            if (child.name == childName) return child;
        return null;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        pressTime = Time.unscaledTime;
        maxMagnitude = 0f;
        rawDirection = Vector2.zero;

        container.gameObject.SetActive(true);
        Vector2 pos;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            area, eventData.position, eventData.pressEventCamera, out pos);
        container.anchoredPosition = pos;
        handle.anchoredPosition = Vector2.zero;
    }

    public void OnDrag(PointerEventData eventData)
    {
        Vector2 pos;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            container, eventData.position, eventData.pressEventCamera, out pos);

        pos = Vector2.ClampMagnitude(pos, range);
        handle.anchoredPosition = pos;
        rawDirection = range > 0f ? pos / range : Vector2.zero;
        maxMagnitude = Mathf.Max(maxMagnitude, rawDirection.magnitude);

        if (weapon != null)
            weapon.OnManualAim(rawDirection);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        container.gameObject.SetActive(false);
        handle.anchoredPosition = Vector2.zero;

        if (weapon == null) return;

        float duration = Time.unscaledTime - pressTime;
        var release = ManualFireLogic.ClassifyRelease(duration, maxMagnitude, rawDirection.magnitude);
        weapon.OnManualRelease(release, rawDirection);
        rawDirection = Vector2.zero;
        maxMagnitude = 0f;
    }

    private void OnDisable()
    {
        if (container != null) container.gameObject.SetActive(false);
        rawDirection = Vector2.zero;
        maxMagnitude = 0f;
    }
}
