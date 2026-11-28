using UnityEngine;

// Kamera folgt der Ente weich, schaut ein Stück in Laufrichtung voraus,
// fährt beim Hoch-/Runterschauen mit und kann wackeln (Screen Shake).
public class CameraFollow : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Folgen")]
    public Transform target;
    public Vector2 offset = new Vector2(0f, 1.5f);
    [Tooltip("Je kleiner, desto schneller folgt die Kamera.")]
    public float smoothTimeX = 0.18f;
    public float smoothTimeY = 0.3f;
    [Tooltip("So weit schaut die Kamera in Laufrichtung voraus.")]
    public float lookAhead = 1.5f;
    public float lookAheadSmooth = 0.4f;

    [Header("Senkrecht folgen")]
    [Tooltip("An: Beim Springen bleibt die Kamera unten und fährt erst nach dem Landen hoch.")]
    public bool followOnlyWhenGrounded = true;
    [Tooltip("So weit darf die Ente über die Kamera-Höhe springen, bevor sie trotzdem mitgeht.")]
    public float jumpHeadroom = 2.5f;
    [Tooltip("So weit darf die Ente nach unten fallen, bevor die Kamera mitgeht.")]
    public float fallMargin = 0f;
    [Tooltip("Wie weich die Kamera beim Fallen nach unten folgt. Größer = weicher, aber die Ente kann unten aus dem Bild rutschen.")]
    public float fallSmoothTime = 0.2f;
    [Tooltip("Am Boden reagiert die Kamera erst ab diesem Höhenunterschied. Verhindert Zittern beim Landen.")]
    public float groundDeadZone = 0.3f;

    [Header("Vorausschau beim Springen und Fallen")]
    [Tooltip("Je schneller die Ente nach oben fliegt, desto weiter schaut die Kamera nach oben (Einheiten pro Geschwindigkeit). 0 = aus.")]
    public float riseLookAhead = 0.12f;
    [Tooltip("Höchstens so weit nach oben vorausschauen.")]
    public float maxRiseLookAhead = 2.5f;
    [Tooltip("Ab dieser Steiggeschwindigkeit schaut die Kamera voraus (normale Sprünge bleiben ruhig).")]
    public float riseLookAheadMinSpeed = 15f;
    [Tooltip("Beim schnellen Fallen nach unten vorausschauen.")]
    public float fallLookAhead = 0.08f;
    [Tooltip("Höchstens so weit nach unten vorausschauen.")]
    public float maxFallLookAhead = 2f;
    [Tooltip("Ab dieser Fallgeschwindigkeit schaut die Kamera nach unten voraus.")]
    public float fallLookAheadMinSpeed = 12f;
    [Tooltip("Wie weich die Vorausschau mitgeht.")]
    public float verticalLookAheadSmooth = 0.25f;

    [Header("Hoch/Runter schauen")]
    [Tooltip("So weit fährt die Kamera hoch, wenn die Ente nach oben schaut.")]
    public float lookUpDistance = 2.5f;
    [Tooltip("So weit fährt die Kamera mindestens runter, wenn die Ente nach unten schaut.")]
    public float lookDownDistance = 3f;
    [Tooltip("Auf hohen Stellen: so weit höchstens.")]
    public float maxLookDownDistance = 7f;
    [Tooltip("Bezugshöhe für 'hoch oben', z. B. die WaterLineFront. Je höher die Ente darüber ist, desto weiter schaut sie runter. Leer = immer Look Down Distance.")]
    public Transform lookDownBase;
    [Tooltip("Wie weich die Kamera dabei fährt (größer = langsamer).")]
    public float lookVerticalSmooth = 0.35f;

    [Header("Grenzen des Levels (optional)")]
    public bool useBounds;
    public Vector2 minPosition = new Vector2(-10f, -5f);
    public Vector2 maxPosition = new Vector2(50f, 10f);

    [Header("Wackeln")]
    [Tooltip("Verstärkt bzw. schwächt jedes Bildschirmwackeln im ganzen Spiel (1 = normal, 0 = aus).")]
    public float shakeMultiplier = 1f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static CameraFollow instance;
    DuckController duck;
    Rigidbody2D targetBody;
    Vector3 basePos;                 // Kamera-Position ohne Wackeln
    float velX, velY, look, lookVel; // Folgen und Vorausschau in Laufrichtung
    float focusY;                    // Höhe, auf die die Kamera gerade schaut
    float lookY, lookYVel;           // Hoch/Runter schauen
    float vLook, vLookVel;           // Vorausschau beim Steigen/Fallen
    float shakeTime, shakeDuration, shakeStrength;

    // =====================================================================
    // Unity
    // =====================================================================

    // Sich als aktive Kamera merken (für Shake)
    void Awake()
    {
        instance = this;
        basePos = transform.position;
    }

    // Ente holen und Kamera direkt auf sie setzen
    void Start()
    {
        if (!target) return;
        duck = target.GetComponent<DuckController>();
        targetBody = target.GetComponent<Rigidbody2D>();
        basePos = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
        focusY = target.position.y;
    }

    // Nach allen Bewegungen: Zielposition berechnen, weich hinfahren, Wackeln draufrechnen
    void LateUpdate()
    {
        if (!target) return;

        // waagerecht: Ente plus Vorausschau in Laufrichtung
        float facing = duck ? duck.Facing : 1f;
        look = Mathf.SmoothDamp(look, facing * lookAhead, ref lookVel, lookAheadSmooth);
        float x = Mathf.SmoothDamp(basePos.x, target.position.x + offset.x + look, ref velX, smoothTimeX);

        // senkrecht: Höhe, Schauen und Vorausschau
        UpdateFocusY();
        int lookDir = duck ? duck.LookDirection : 0;
        float wantLook = lookDir > 0 ? lookUpDistance : lookDir < 0 ? -LookDownAmount() : 0f;
        lookY = Mathf.SmoothDamp(lookY, wantLook, ref lookYVel, lookVerticalSmooth);
        vLook = Mathf.SmoothDamp(vLook, VerticalLookAhead(), ref vLookVel, verticalLookAheadSmooth);

        float targetY = focusY + offset.y + lookY + vLook;
        float ySmooth = targetY < basePos.y ? fallSmoothTime : smoothTimeY;
        float y = Mathf.SmoothDamp(basePos.y, targetY, ref velY, ySmooth);

        if (useBounds)
        {
            x = Mathf.Clamp(x, minPosition.x, maxPosition.x);
            y = Mathf.Clamp(y, minPosition.y, maxPosition.y);
        }
        basePos = new Vector3(x, y, transform.position.z);
        transform.position = basePos + ShakeOffset();
    }

    // =====================================================================
    // Senkrecht folgen
    // =====================================================================

    // Höhe, der die Kamera folgt: beim Springen nicht sofort mitgehen, am Boden kleine Federn ignorieren
    void UpdateFocusY()
    {
        float duckY = target.position.y;
        if (!followOnlyWhenGrounded || duck == null)
            focusY = duckY;
        else if (duck.IsGrounded)
        {
            if (Mathf.Abs(duckY - focusY) > groundDeadZone) focusY = duckY;
        }
        else
        {
            if (duckY > focusY + jumpHeadroom) focusY = duckY - jumpHeadroom;
            if (duckY < focusY - Mathf.Max(fallMargin, groundDeadZone)) focusY = duckY + fallMargin;
        }
    }

    // Vorausschau: bei schnellem Steigen nach oben, bei schnellem Fallen nach unten
    float VerticalLookAhead()
    {
        if (!targetBody || !duck || duck.IsGrounded) return 0f;
        float vy = targetBody.linearVelocity.y;
        if (vy > riseLookAheadMinSpeed)
            return Mathf.Min((vy - riseLookAheadMinSpeed * 0.5f) * riseLookAhead, maxRiseLookAhead);
        if (vy < -fallLookAheadMinSpeed)
            return -Mathf.Min((-vy - fallLookAheadMinSpeed * 0.5f) * fallLookAhead, maxFallLookAhead);
        return 0f;
    }

    // Wie weit runterschauen: je höher die Ente über der Bezugshöhe ist, desto weiter
    float LookDownAmount()
    {
        if (!lookDownBase) return lookDownDistance;
        float height = target.position.y - lookDownBase.position.y;
        return Mathf.Clamp(height, lookDownDistance, maxLookDownDistance);
    }

    // =====================================================================
    // Wackeln
    // =====================================================================

    // Von überall aufrufbar: Bildschirm wackeln lassen (stärkeres Wackeln ersetzt schwächeres)
    public static void Shake(float strength, float duration)
    {
        if (instance == null) return;
        strength *= instance.shakeMultiplier;
        float current = instance.shakeDuration > 0f
            ? instance.shakeStrength * (instance.shakeTime / instance.shakeDuration)
            : 0f;
        if (strength < current) return;
        instance.shakeStrength = strength;
        instance.shakeDuration = duration;
        instance.shakeTime = duration;
    }

    // Aktuelle Verschiebung durchs Wackeln (läuft auch im Hit-Stop weiter)
    Vector3 ShakeOffset()
    {
        if (shakeTime <= 0f) return Vector3.zero;
        shakeTime -= Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(shakeTime / shakeDuration);
        return (Vector3)(Random.insideUnitCircle * shakeStrength * k);
    }
}