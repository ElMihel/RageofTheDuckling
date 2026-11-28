using UnityEngine;

// Sprungblatt: Landet die Ente von oben, wird sie hochgeschleudert und das Blatt federt nach.
// Läuft sie nur drauf (ohne zu fallen), kann sie normal darauf stehen.
// Aufbau: dieses Objekt mit Box Collider 2D (nur Blattfläche) + Platform Effector 2D, Layer Ground.
//         Kinder: "Blatt" (Sprite, wird hier als Leaf Visual eingetragen) und "Stängel" (Sprite, OHNE Collider).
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

    [Header("Blatt-Animation")]
    [Tooltip("Das Blatt-Sprite (Kind-Objekt). Wird beim Schleudern runtergedrückt und federt nach.")]
    public Transform leafVisual;
    [Tooltip("So weit wird das Blatt beim Aufprall runtergedrückt (Einheiten).")]
    public float dipDepth = 0.25f;
    [Tooltip("Wie straff das Blatt zurückfedert.")]
    public float springStiffness = 160f;
    [Tooltip("Wie schnell das Nachwippen aufhört.")]
    public float springDamping = 9f;
    [Range(0f, 0.5f), Tooltip("Breiter und flacher werden beim Aufprall.")]
    public float squashAmount = 0.15f;

    [Header("Ton (optional)")]
    public Sfx bounceSound = new Sfx { pitch = new Vector2(0.95f, 1.1f) };

    // =====================================================================
    // Interne Werte
    // =====================================================================

    Collider2D leafCollider;
    Vector3 visualBasePos, visualBaseScale;
    float offset, velocity; // Nachfedern

    // =====================================================================
    // Unity
    // =====================================================================

    // Startwerte des Blatt-Sprites merken
    void Awake()
    {
        leafCollider = GetComponent<Collider2D>();
        if (leafVisual)
        {
            visualBasePos = leafVisual.localPosition;
            visualBaseScale = leafVisual.localScale;
        }
    }

    // Ente landet von oben drauf: hochschleudern, Blatt runterdrücken, Sound und Wackeln
    void OnCollisionEnter2D(Collision2D c)
    {
        var duck = c.collider.GetComponentInParent<DuckController>();
        if (!duck) return;

        // nur von oben und nur, wenn sie wirklich drauffällt (nicht nur draufläuft)
        if (c.collider.bounds.min.y < leafCollider.bounds.max.y - 0.2f) return;
        if (Mathf.Abs(c.relativeVelocity.y) < minFallSpeed && !duck.IsDownDashing) return;

        duck.Bounce(bounceForce * (duck.IsDownDashing ? downDashMultiplier : 1f));

        offset = -dipDepth;
        velocity = 0f;
        SoundFX.Play(bounceSound);
        CameraFollow.Shake(0.06f, 0.1f);
    }

    // Jedes Frame: Blatt federt zurück in die Ruhelage, wird dabei breiter/flacher
    void Update()
    {
        if (!leafVisual) return;
        float dt = Time.deltaTime;
        velocity += (-springStiffness * offset - springDamping * velocity) * dt;
        offset += velocity * dt;

        leafVisual.localPosition = visualBasePos + new Vector3(0f, offset, 0f);
        float k = dipDepth > 0f ? Mathf.Clamp(-offset / dipDepth, -1f, 1f) : 0f; // 1 = ganz unten
        leafVisual.localScale = new Vector3(
            visualBaseScale.x * (1f + squashAmount * k),
            visualBaseScale.y * (1f - squashAmount * k),
            visualBaseScale.z);
    }
}