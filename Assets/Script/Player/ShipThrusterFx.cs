using UnityEngine;

// Issue #334: las animaciones de vuelo tienen un solo fotograma y la propulsion se veia tosca.
// Este componente anade una estela de particulas detras de la nave, en el color de cada
// personaje, que crece con la velocidad. No toca los sprites ni el Animator.
[DisallowMultipleComponent]
public class ShipThrusterFx : MonoBehaviour
{
    [SerializeField] private float maxEmissionRate = 70f;
    [SerializeField] private float referenceSpeed = 8f;
    [SerializeField] private float rearOffset = 0.55f;
    [SerializeField] private float particleSpeed = 2.2f;
    [SerializeField] private float particleLifetime = 0.28f;
    [SerializeField] private Vector2 particleSize = new Vector2(0.12f, 0.26f);

    private ParticleSystem ps;
    private ParticleSystem.EmissionModule emission;
    private Vector3 lastPosition;
    private Vector2 smoothedVelocity;

    private void Awake()
    {
        var go = new GameObject("ThrusterFx");
        go.transform.SetParent(transform, false);
        ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(particleLifetime * 0.7f, particleLifetime);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(particleSize.x, particleSize.y);
        main.maxParticles = 200;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        emission = ps.emission;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.06f;

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = CreateMaterial();

        // Mismo orden que la nave y un poco más lejos de la cámara: queda detrás de la nave
        // pero por encima del suelo (Default/0).
        SpriteRenderer ship = GetComponentInChildren<SpriteRenderer>();
        if (ship != null)
        {
            renderer.sortingLayerID = ship.sortingLayerID;
            renderer.sortingOrder = ship.sortingOrder;
        }

        lastPosition = transform.position;
        Configure(DefaultColor); // el avatar remoto no llama a Init: neón cian por defecto
        ps.Play();
    }

    private static readonly Color DefaultColor = new Color(0.1f, 0.9f, 1f, 0.8f);
    private static Material sharedMaterial;
    private static Texture2D softDot;

    // Material transparente con un punto de bordes suaves, compartido por todas las naves.
    private static Material CreateMaterial()
    {
        if (sharedMaterial != null) return sharedMaterial;

        Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;

        if (softDot == null)
        {
            const int n = 32;
            softDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            softDot.SetPixels32(px);
            softDot.Apply(false, true);
        }

        sharedMaterial = new Material(shader) { mainTexture = softDot };
        return sharedMaterial;
    }

    // Color del personaje: el núcleo sale blanco y se tiñe al alejarse.
    public void Configure(Color color)
    {
        if (ps == null) return;

        var main = ps.main;
        main.startColor = Color.white;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.35f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = gradient;
    }

    private void LateUpdate()
    {
        if (ps == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return; // en pausa no se emite

        Vector2 velocity = (transform.position - lastPosition) / dt;
        lastPosition = transform.position;
        smoothedVelocity = Vector2.Lerp(smoothedVelocity, velocity, 1f - Mathf.Exp(-12f * dt));

        float speed = smoothedVelocity.magnitude;
        float t = Mathf.Clamp01(speed / Mathf.Max(0.01f, referenceSpeed));
        emission.rateOverTime = maxEmissionRate * t;

        if (speed > 0.05f)
        {
            Vector2 back = -smoothedVelocity / speed;
            ps.transform.position = transform.position + (Vector3)(back * rearOffset) + new Vector3(0f, 0f, 0.05f);

            var velocityModule = ps.velocityOverLifetime;
            velocityModule.enabled = true;
            velocityModule.space = ParticleSystemSimulationSpace.World;
            velocityModule.x = new ParticleSystem.MinMaxCurve(back.x * particleSpeed * 0.7f, back.x * particleSpeed);
            velocityModule.y = new ParticleSystem.MinMaxCurve(back.y * particleSpeed * 0.7f, back.y * particleSpeed);
            velocityModule.z = new ParticleSystem.MinMaxCurve(0f, 0f); // los tres ejes en el mismo modo
        }
    }
}
