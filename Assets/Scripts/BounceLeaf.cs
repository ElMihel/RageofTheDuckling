using UnityEngine;

// BounceLeaf: Sprungblatt. Landet die Ente von oben, wird sie hochgeschleudert und das Blatt federt nach.
// Läuft sie nur drauf (ohne zu fallen), kann sie normal darauf stehen.
// Aufbau: dieses Objekt mit Box Collider 2D + Platform Effector 2D, Layer Ground.
//         Kinder: "Blatt" (Sprite, als Leaf Visual eintragen) und "Stängel" (Sprite, OHNE Collider, als Stem Visual eintragen).
// Varianten: einfach andere Bilder in Blatt/Stängel einsetzen. Mit "Fit Collider To Leaf" passt sich der Collider selbst an.
[RequireComponent(typeof(Collider2D))]
public class BounceLeaf : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Schleudern")]
    [Tooltip("So stark wird die Ente hochgeschleudert (zum Vergleich: Jump Force der Ente).")]
    public float bounceForce = 18f;
    [Tooltip("Mit Sturzflug drauf: so viel stärker.")]
    public float downDashMultiplier = 1.4f;
    [Tooltip("Erst ab dieser Fallgeschwindigkeit wird geschleudert. Langsamer = einfach draufstehen.")]
    public float minFallSpeed = 1.5f;

    [Header("Blatt")]
    [Tooltip("Das Blatt-Sprite (Kind-Objekt). Wird beim Schleudern runtergedrückt und federt nach. Pivot am besten dort, wo das Blatt am Stängel sitzt.")]
    public Transform leafVisual;
    [Tooltip("So weit wird das Blatt beim Aufprall runtergedrückt (Einheiten).")]
    public float dipDepth = 0.25f;
    [Tooltip("Wie straff das Blatt zurückfedert.")]
    public float springStiffness = 160f;
    [Tooltip("Wie schnell das Nachwippen aufhört.")]
    public float springDamping = 9f;
    [Range(0f, 0.5f), Tooltip("Breiter und flacher werden beim Aufprall.")]
    public float squashAmount = 0.15f;
    [Tooltip("Blatt kippt beim Nachwippen leicht (Grad). 0 = aus.")]
    public float wobbleTilt = 6f;

    [Header("Stängel (optional)")]
    [Tooltip("Das Stängel-Sprite (Kind-Objekt, Pivot UNTEN). Wird beim Aufprall etwas gestaucht.")]
    public Transform stemVisual;
    [Range(0f, 1f), Tooltip("Wie stark der Stängel mitfedert (0 = gar nicht, 1 = so viel wie das Blatt runtergeht).")]
    public float stemFollow = 0.6f;

    [Header("Collider")]
    [Tooltip("Collider automatisch an die Blattfläche anpassen (praktisch für Varianten mit anderen Bildern).")]
    public bool fitColliderToLeaf = true;
    [Range(0.3f, 1f), Tooltip("So viel der Blattbreite ist begehbar.")]
    public float colliderWidth = 0.85f;
    [Tooltip("Höhe der begehbaren Fläche (Einheiten).")]
    public float colliderHeight = 0.2f;
    [Tooltip("Oberkante des Colliders: so weit unter der Oberkante des Blatt-Bildes (Einheiten).")]
    public float colliderTopInset = 0.05f;

    [Header("Ton (optional)")]
    public Sfx bounceSound = new Sfx { pitch = new Vector2(0.95f, 1.1f) };

    // =====================================================================
    // Interne Werte
    // =====================================================================

    Collider2D leafCollider;
    Vector3 visualBasePos, visualBaseScale, stemBaseScale;
    Quaternion visualBaseRot;
    float offset, velocity; // Nachfedern
    float stemHeight = 1f;
    float lastBounceTime = -1f;

    // =====================================================================
    // Unity
    // =====================================================================

    // Startwerte der Sprites merken, Collider anpassen
    void Awake()
    {
        leafCollider = GetComponent<Collider2D>();
        if (leafVisual)
        {
            visualBasePos = leafVisual.localPosition;
            visualBaseScale = leafVisual.localScale;
            visualBaseRot = leafVisual.localRotation;
        }
        if (stemVisual)
        {
            stemBaseScale = stemVisual.localScale;
            var sr = stemVisual.GetComponent<SpriteRenderer>();
            if (sr && sr.sprite) stemHeight = Mathf.Max(0.1f, sr.bounds.size.y);
        }
        if (fitColliderToLeaf) FitCollider();
    }

    // Fallback: Physik meldet die Landung zuerst (normalerweise erledigt das schon die Ente beim Landen)
    void OnCollisionEnter2D(Collision2D c)
    {
        var duck = c.collider.GetComponentInParent<DuckController>();
        if (!duck) return;
        // nur von oben
        if (c.collider.bounds.min.y < leafCollider.bounds.max.y - 0.2f) return;
        TryBounce(duck, Mathf.Abs(c.relativeVelocity.y));
    }

    // Jedes Frame: Blatt federt zurück in die Ruhelage, wird dabei breiter/flacher und kippt leicht
    void Update()
    {
        float dt = Time.deltaTime;
        velocity += (-springStiffness * offset - springDamping * velocity) * dt;
        offset += velocity * dt;
        float k = dipDepth > 0f ? Mathf.Clamp(-offset / dipDepth, -1f, 1f) : 0f; // 1 = ganz unten

        if (leafVisual)
        {
            leafVisual.localPosition = visualBasePos + new Vector3(0f, offset, 0f);
            leafVisual.localScale = new Vector3(
                visualBaseScale.x * (1f + squashAmount * k),
                visualBaseScale.y * (1f - squashAmount * k),
                visualBaseScale.z);
            leafVisual.localRotation = visualBaseRot * Quaternion.Euler(0f, 0f, k * wobbleTilt);
        }
        if (stemVisual)
        {
            // Stängel staucht sich so, dass seine Spitze mit dem Blatt mitgeht
            float sy = 1f + offset * stemFollow / stemHeight;
            stemVisual.localScale = new Vector3(stemBaseScale.x, stemBaseScale.y * sy, stemBaseScale.z);
        }
    }

    // =====================================================================
    // Für die Ente
    // =====================================================================

    // Ente hochschleudern, wenn sie schnell genug drauffällt. Gibt true zurück, wenn geschleudert wurde.
    public bool TryBounce(DuckController duck, float fallSpeed)
    {
        if (Time.time - lastBounceTime < 0.1f) return true; // schon erledigt (Ente und Physik melden es beide)
        if (fallSpeed < minFallSpeed && !duck.IsDownDashing) return false;

        lastBounceTime = Time.time;
        duck.Bounce(bounceForce * (duck.IsDownDashing ? downDashMultiplier : 1f));
        offset = -dipDepth;
        velocity = 0f;
        SoundFX.Play(bounceSound);
        CameraFollow.Shake(0.06f, 0.1f);
        return true;
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Box Collider auf die Oberseite des Blatt-Bildes setzen
    [ContextMenu("Collider an Blatt anpassen")]
    void FitCollider()
    {
        var box = GetComponent<BoxCollider2D>();
        var sr = leafVisual ? leafVisual.GetComponent<SpriteRenderer>() : null;
        if (!box || !sr || !sr.sprite) return;

        // Bild-Grenzen in lokale Koordinaten dieses Objekts umrechnen
        Bounds b = sr.bounds;
        Vector3 topCenter = transform.InverseTransformPoint(new Vector3(b.center.x, b.max.y, 0f));
        Vector3 scale = transform.lossyScale;
        float w = b.size.x * colliderWidth / Mathf.Max(Mathf.Abs(scale.x), 0.0001f);
        float h = colliderHeight / Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
        float inset = colliderTopInset / Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
        box.size = new Vector2(w, h);
        box.offset = new Vector2(topCenter.x, topCenter.y - inset - h * 0.5f);
    }
}