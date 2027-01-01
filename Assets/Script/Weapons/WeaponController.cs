using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class WeaponController : MonoBehaviour
{
    [Header("Refs")]
    [SerializeField] private Transform firePoint;
    [SerializeField] private Transform firePointLeft;
    [SerializeField] private Transform firePointRight;
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField] private PlayerAutoOrientation2D autoOrientation;

    [Header("Stats")]
    [SerializeField] private float fireRate = 5f; // balas por segundo

    [Header("Teclado (PC)")]
    [Tooltip("En PC la nave local solo dispara mientras se mantiene esta tecla. En movil el disparo sigue siendo automatico.")]
    [SerializeField] private KeyCode fireKey = KeyCode.Space;
    [SerializeField] private bool requireFireKeyOnDesktop = true;
    private PlayerController localController;
    private PlayerSync playerSync;
    private PlayerHealth playerHealth;

    private float nextShotTime;
    private Collider2D ownerCollider;
    private Sprite bulletSprite;
    private float bulletScale = 1f;

    private bool heavyWeaponActive;
    private float heavyWeaponFireRateMultiplier = 1f;
    private int heavyWeaponDamageBonus;

    private bool tripleShotActive;
    private float tripleShotSpreadAngle;

    [Header("Disparo manual (movil)")]
    [Tooltip("Color de la linea de tiro mientras se apunta con el joystick de disparo.")]
    [SerializeField] private Color aimLineColor = new Color(1f, 0.55f, 0.15f, 0.85f);
    [SerializeField] private float aimLineWidth = 0.07f;

    // Modo manual (#252): solo la nave local de verdad en movil (en el editor tambien,
    // para probarlo con el raton). En PC se sigue disparando con la tecla, como hasta
    // ahora, y la nave del otro jugador en cooperativo no cambia: sigue en automatico.
    private bool manualMode;
    private ManualFireJoystick fireJoystick;
    private LineRenderer aimLine;
    private Vector2 manualAimDirection;
    private bool aiming;
    private Vector2 queuedShotDirection;
    private bool hasQueuedShot;

    public bool ManualModeActive => manualMode;

    private void Awake()
    {
        ownerCollider = GetComponent<Collider2D>();

        if (autoOrientation == null)
            autoOrientation = GetComponent<PlayerAutoOrientation2D>();

        localController = GetComponent<PlayerController>();
        playerSync = GetComponent<PlayerSync>();
        playerHealth = GetComponent<PlayerHealth>();

        // El modo manual no se decide aqui: en cooperativo PlayerSync aun no ha
        // marcado si esta nave es la local o la copia remota (su Init va despues de
        // instanciar el prefab y es quien apaga el mando remoto). Lo decide
        // RefreshManualMode() al llegar ese Init y, si no hay PlayerSync, en Start.
    }

    private void Start()
    {
        RefreshManualMode();
        if (manualMode) TryCreateFireJoystick();
    }

    // Decide el modo manual con la identidad ya conocida (#252). La llama
    // PlayerSync.Init en cooperativo y Start en solitario. La copia remota queda en
    // automatico y nunca crea joystick; si estaba en manual, se cancela todo.
    public void RefreshManualMode()
    {
        if (playerSync == null) playerSync = GetComponent<PlayerSync>();
        if (localController == null) localController = GetComponent<PlayerController>();

        bool manual = ManualFireLogic.IsManualMode(
            ManualFireSettings.Manual,
            Application.isMobilePlatform || Application.isEditor,
            playerSync != null,
            playerSync != null && playerSync.IsLocalPlayer,
            localController != null && localController.enabled);

        if (manual == manualMode) return;
        manualMode = manual;
        if (!manualMode) CancelManualFire();
    }

    private bool PlayerDead => playerHealth != null && playerHealth.IsDead;

    private bool CanUseManualFire => ManualFireLogic.CanUseManualFire(
        manualMode, isActiveAndEnabled, PlayerDead, Time.timeScale <= 0f);

    // Cancela el gesto en curso y el disparo en cola y oculta joystick y linea: al
    // morir, al caer en cooperativo o al pasar a automatico no queda nada tapando la
    // pantalla ni disparando fuera de combate. Al desactivar el joystick su OnDisable
    // suelta el gesto, asi que tampoco llega un disparo al levantar el dedo.
    public void CancelManualFire()
    {
        aiming = false;
        hasQueuedShot = false;
        if (aimLine != null) aimLine.enabled = false;
        if (autoOrientation != null) autoOrientation.ClearManualFacing();
        if (fireJoystick != null && fireJoystick.gameObject.activeSelf)
            fireJoystick.gameObject.SetActive(false);
    }

    // El joystick de disparo se crea por codigo en el HUD del nivel clonando el de
    // movimiento: no hay que tocar las escenas. Si aun no esta el HUD, se reintenta.
    private void TryCreateFireJoystick()
    {
        if (fireJoystick != null || !manualMode || PlayerDead) return;
        var movement = FindFirstObjectByType<Joystick>();
        if (movement != null)
            fireJoystick = ManualFireJoystick.Create(movement, this);
    }

    private void OnEnable()
    {
        // Al volver al combate tras caer en cooperativo; muerta no reaparece.
        if (fireJoystick != null && manualMode && !PlayerDead)
            fireJoystick.gameObject.SetActive(true);
    }

    // Caido en cooperativo (PlayerHealth apaga el arma): sin joystick ni linea de
    // tiro, para que no tape el panel de fin de partida ni dispare fuera de combate.
    // En solitario el arma no se apaga al morir: avisa PlayerHealth al morir y el
    // Update deja de disparar en cuanto la nave esta muerta.
    private void OnDisable()
    {
        CancelManualFire();
    }

    private void OnDestroy()
    {
        if (fireJoystick != null) Destroy(fireJoystick.gameObject);
        if (aimLine != null) Destroy(aimLine.gameObject);
    }

    // La nave del otro jugador en cooperativo tiene el PlayerController apagado (PlayerSync):
    // su disparo no depende del teclado de este cliente.
    private bool WaitsForFireKey =>
        requireFireKeyOnDesktop && !Application.isMobilePlatform &&
        localController != null && localController.enabled;

    private void Update()
    {
        // Muerta no dispara nada, ni el disparo en cola ni el automatico, y el
        // joystick queda oculto para no tapar el fin de partida.
        if (PlayerDead)
        {
            CancelManualFire();
            return;
        }

        if (firePoint == null || bulletPrefab == null || autoOrientation == null) return;

        if (manualMode)
        {
            TryCreateFireJoystick();
            UpdateAimLine();

            // Al soltar el joystick se dispara respetando la cadencia: si aun no tocaba,
            // el disparo espera en cola y sale en cuanto la cadencia lo permite.
            if (hasQueuedShot && Time.time >= nextShotTime)
            {
                hasQueuedShot = false;
                Shoot(queuedShotDirection);
            }
            return;
        }

        // Sin enemigo valido (vivo, en la arena y a la vista) no se dispara al vacio.
        Transform target = autoOrientation.CurrentTarget;
        if (target == null || PlayerAutoOrientation2D.IsDead(target)) return;
        if (WaitsForFireKey && !Input.GetKey(fireKey)) return;
        if (Time.time < nextShotTime) return;

        // La nave mira hacia donde se mueve; las balas van hacia el enemigo desde el punto de disparo.
        Shoot(AimFrom(firePoint.position, target.position));
    }

    // Un disparo con la cadencia y los power-ups actuales (triple y arma pesada incluidos,
    // igual en automatico y en manual).
    private void Shoot(Vector2 aim)
    {
        nextShotTime = Time.time + ManualFireLogic.ShotInterval(
            fireRate, heavyWeaponActive, heavyWeaponFireRateMultiplier);

        if (tripleShotActive)
            FireTripleShot(aim);
        else
            FireSingleShot(aim, firePoint.position);
    }

    // Mientras se arrastra el joystick de disparo: la nave mira en esa direccion y se
    // dibuja la linea de tiro. En la zona muerta no hay direccion: se deja de apuntar.
    public void OnManualAim(Vector2 rawDirection)
    {
        if (!CanUseManualFire) return;

        if (rawDirection.magnitude <= ManualFireLogic.DeadZone)
        {
            aiming = false;
            autoOrientation.ClearManualFacing();
            return;
        }

        aiming = true;
        manualAimDirection = rawDirection.normalized;
        autoOrientation.SetManualFacing(manualAimDirection);
    }

    // Al soltar el joystick de disparo: fuera del centro dispara en la direccion marcada,
    // un toque corto dispara al objetivo automatico y volver al centro cancela.
    public void OnManualRelease(ManualFireRelease release, Vector2 rawDirection)
    {
        aiming = false;
        if (aimLine != null) aimLine.enabled = false;
        if (autoOrientation != null) autoOrientation.ClearManualFacing();

        if (!CanUseManualFire) return;
        if (firePoint == null || bulletPrefab == null || autoOrientation == null) return;

        Vector2 aim;
        switch (release)
        {
            case ManualFireRelease.FireManual:
                if (rawDirection.sqrMagnitude <= 0.0001f) return;
                aim = rawDirection.normalized;
                break;
            case ManualFireRelease.FireAutomatic:
                Transform target = autoOrientation.CurrentTarget;
                if (target == null || PlayerAutoOrientation2D.IsDead(target)) return;
                aim = AimFrom(firePoint.position, target.position);
                break;
            default:
                return;
        }

        if (ManualFireLogic.ShouldQueueShot(Time.time, nextShotTime))
        {
            queuedShotDirection = aim;
            hasQueuedShot = true;
        }
        else
        {
            Shoot(aim);
        }
    }

    // Linea de tiro desde el FirePoint con el alcance de la bala, solo mientras se apunta.
    private void UpdateAimLine()
    {
        if (!aiming || firePoint == null || bulletPrefab == null)
        {
            if (aimLine != null) aimLine.enabled = false;
            return;
        }

        if (aimLine == null)
        {
            var lineObject = new GameObject("ManualAimLine");
            aimLine = lineObject.AddComponent<LineRenderer>();
            aimLine.useWorldSpace = true;
            aimLine.positionCount = 2;
            aimLine.startWidth = aimLineWidth;
            aimLine.endWidth = aimLineWidth * 0.35f;
            aimLine.startColor = aimLineColor;
            aimLine.endColor = new Color(aimLineColor.r, aimLineColor.g, aimLineColor.b, 0f);
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) aimLine.material = new Material(shader);
            aimLine.sortingOrder = 50;
        }

        float range = ManualFireLogic.BulletRange(bulletPrefab.speed, bulletPrefab.lifeTime);
        Vector2 end = ManualFireLogic.AimLineEnd(firePoint.position, manualAimDirection, range);
        aimLine.enabled = true;
        aimLine.SetPosition(0, firePoint.position);
        aimLine.SetPosition(1, new Vector3(end.x, end.y, firePoint.position.z));
    }

    private void FireSingleShot(Vector2 direction, Vector3 spawnPos)
    {
        Bullet bullet = Instantiate(bulletPrefab, spawnPos, Quaternion.identity);
        bullet.IgnoreCollider(ownerCollider);
        // Nave del otro jugador en cooperativo: sus disparos solo se ven; el dano de verdad lo hacen
        // las balas de su dueño (el invitado lo manda al anfitrion, #206).
        if (localController != null && !localController.enabled) bullet.MakeVisualOnly();
        bullet.Init(direction);

        if (bulletSprite != null)
        {
            var spriteRenderer = bullet.GetComponent<SpriteRenderer>();
            if (spriteRenderer != null) spriteRenderer.sprite = bulletSprite;
        }

        bullet.transform.localScale = bulletPrefab.transform.localScale * bulletScale;

        SFXManager.Instance?.PlayPlayerShoot();

        if (heavyWeaponActive)
            bullet.damage += heavyWeaponDamageBonus;
    }

    private Vector2 AimFrom(Vector2 spawn, Vector2 target)
    {
        Vector2 direction = target - spawn;
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : autoOrientation.CurrentAimDirection;
    }

    private void FireTripleShot(Vector2 baseDir)
    {

        FireSingleShot(RotateDirection(baseDir, -tripleShotSpreadAngle), firePointLeft.position);
        FireSingleShot(baseDir, firePoint.position);
        FireSingleShot(RotateDirection(baseDir, tripleShotSpreadAngle), firePointRight.position);
    }

    private Vector2 RotateDirection(Vector2 direction, float angleDegrees)
    {
        float rad = angleDegrees * Mathf.Deg2Rad;
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(
            direction.x * cos - direction.y * sin,
            direction.x * sin + direction.y * cos
        );
    }

    public void SetBulletSprite(Sprite sprite, float scale)
    {
        if (sprite != null) bulletSprite = sprite;
        bulletScale = scale;
    }

    public void SetHeavyWeapon(bool active, float fireRateMultiplier, int damageBonus)
    {
        heavyWeaponActive = active;
        heavyWeaponFireRateMultiplier = fireRateMultiplier;
        heavyWeaponDamageBonus = damageBonus;
    }

    public void SetTripleShot(bool active, float spreadAngle)
    {
        tripleShotActive = active;
        tripleShotSpreadAngle = spreadAngle;
    }
}