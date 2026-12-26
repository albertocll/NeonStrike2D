using System.Collections;
using UnityEngine;

// Golpes con peso: temblor corto de la cámara y, al caer un jefe, un instante a cámara lenta.
// Se añade solo a la cámara principal la primera vez que hace falta. La cámara de las arenas es fija.
public class ImpactFx : MonoBehaviour
{
    private const float HitAmplitude = 0.08f;
    private const float HitDuration = 0.15f;
    private const float BossAmplitude = 0.25f;
    private const float BossDuration = 0.5f;
    private const float SlowScale = 0.2f;
    private const float SlowSeconds = 0.25f;

    private Vector3 basePosition;
    private float amplitude;
    private float duration;
    private float timeLeft;
    private bool slowing;

    public static void PlayerHit() => Get()?.Shake(HitAmplitude, HitDuration);

    public static void BossDown()
    {
        ImpactFx fx = Get();
        if (fx == null) return;
        fx.Shake(BossAmplitude, BossDuration);
        // En cooperativo el tiempo no se toca: cada cliente se quedaría en un momento distinto.
        if (string.IsNullOrEmpty(GameData.RoomId) && !fx.slowing && Mathf.Approximately(Time.timeScale, 1f))
            fx.StartCoroutine(fx.SlowMotion());
    }

    private static ImpactFx Get()
    {
        Camera cam = Camera.main;
        if (cam == null) return null;
        return cam.TryGetComponent(out ImpactFx fx) ? fx : cam.gameObject.AddComponent<ImpactFx>();
    }

    private void Shake(float newAmplitude, float newDuration)
    {
        if (timeLeft <= 0f) basePosition = transform.localPosition;
        // Un golpe flojo no corta el temblor de un jefe.
        else if (newAmplitude < amplitude) return;

        amplitude = newAmplitude;
        duration = timeLeft = newDuration;
    }

    private void LateUpdate()
    {
        if (timeLeft <= 0f) return;

        // En pausa la cámara se queda quieta en su sitio.
        if (Time.timeScale == 0f)
        {
            StopShake();
            return;
        }

        timeLeft -= Time.unscaledDeltaTime;
        if (timeLeft <= 0f)
        {
            StopShake();
            return;
        }
        Vector2 offset = Random.insideUnitCircle * (amplitude * timeLeft / duration);
        transform.localPosition = basePosition + (Vector3)offset;
    }

    private void StopShake()
    {
        timeLeft = 0f;
        transform.localPosition = basePosition;
    }

    private IEnumerator SlowMotion()
    {
        slowing = true;
        Time.timeScale = SlowScale;
        yield return new WaitForSecondsRealtime(SlowSeconds);
        EndSlowMotion();
    }

    // Solo devuelve el tiempo a su sitio si nadie lo ha cambiado mientras (pausa o fin de la partida).
    private void EndSlowMotion()
    {
        if (!slowing) return;
        slowing = false;
        if (Mathf.Approximately(Time.timeScale, SlowScale)) Time.timeScale = 1f;
    }

    private void OnDisable()
    {
        if (timeLeft > 0f) StopShake();
        EndSlowMotion();
    }
}
