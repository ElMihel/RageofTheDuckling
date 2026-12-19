using System.Collections.Generic;
using UnityEngine;

// WaterZone: Wasser, die Ente schwimmt darin an der Oberfläche. Andere Objekte spritzen und sinken hinters Wasser.
// Aufbau: auf ein Objekt mit Box Collider 2D legen und dort "Is Trigger" anhaken.
// Der Trigger sollte das ganze Wasser abdecken; die Oberkante = Wasseroberfläche (siehe Surface Offset).
[RequireComponent(typeof(Collider2D))]
public class WaterZone : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Verschiebt die Wasseroberfläche gegenüber der Oberkante des Triggers (positiv = höher).")]
    public float surfaceOffset = 0f;
    [Tooltip("Optional: Platsch-Effekt beim Reinfallen.")]
    public GameObject splashEffect;
    [Tooltip("Platsch-Sound, wenn etwas anderes (z. B. eine Kröte) reinfällt. Den Sound der Ente stellst du an der Ente ein.")]
    public Sfx splashSound;
    [Tooltip("Auch andere Objekte mit Rigidbody (z. B. Kröten) spritzen beim Reinfallen.")]
    public bool splashForOthers = true;
    [Tooltip("Erst ab dieser Fallgeschwindigkeit spritzt es bei anderen Objekten.")]
    public float minSplashSpeed = 2f;
    [Tooltip("Fällt etwas anderes (z. B. eine Kröte) rein, bekommt es diese Order in Layer, damit es HINTER dem Wasser liegt.")]
    public int othersOrderInWater = 13;
    [Tooltip("Erst ab dieser Geschwindigkeit (rein/raus) gibt es Wellen. Verhindert, dass Ente oder Kröten auf einer schaukelnden Seerose ständig neue Wellen machen.")]
    [SerializeField] float rippleMinSpeed = 2.5f;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Alle Wasser-Zonen im Level (damit die Ente das Wasser unter sich schon VOR dem Eintauchen kennt)
    public static readonly List<WaterZone> All = new List<WaterZone>();

    // Höhe der Wasseroberfläche
    public float SurfaceY => Area ? Area.bounds.max.y + surfaceOffset : transform.position.y;

    // Wasser an Stelle x anstoßen (z. B. Seerose beim Draufspringen). force: größer = stärkere Welle
    public void Disturb(float x, float force)
    {
        if (ripple) ripple.Splash(x, force);
    }

    // Höhe der Welle an dieser Stelle (0, wenn es keine Wellen gibt) – damit die Ente mitwippt
    public float WaveAt(float x) => ripple ? ripple.HeightAt(x) : 0f;

    // Unterkante des Wassers (für die Kamera beim Runterschauen im Wasser)
    public float BottomY => Area ? Area.bounds.min.y : SurfaceY;

    // Liegt diese X-Position über dem Wasser?
    public bool ContainsX(float x) => Area && x >= Area.bounds.min.x && x <= Area.bounds.max.x;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    Collider2D zone;
    WaterRipple ripple;
    static readonly List<Collider2D> tmpColliders = new List<Collider2D>(); // Zwischenspeicher für FirstSolid
    readonly HashSet<Rigidbody2D> rippled = new HashSet<Rigidbody2D>(); // schon Welle gemacht (mehrere Collider)
    readonly HashSet<Rigidbody2D> inside = new HashSet<Rigidbody2D>(); // schon gespritzt
    // schon hinters Wasser gelegt (mit der ursprünglichen Reihenfolge, um sie wiederherzustellen)
    readonly Dictionary<Rigidbody2D, (SpriteRenderer sr, int order)[]> sunkIn = new Dictionary<Rigidbody2D, (SpriteRenderer, int)[]>();
    const float SinkMargin = 0.3f; // erst so tief unter der Oberfläche gilt etwas als eingetaucht

    // =====================================================================
    // Unity
    // =====================================================================

    // Collider und Wellen holen
    void Awake()
    {
        zone = GetComponent<Collider2D>();
        ripple = GetComponent<WaterRipple>();
    }

    // In die Liste aller Wasser-Zonen eintragen
    void OnEnable() => All.Add(this);

    // Aus der Liste austragen
    void OnDisable() => All.Remove(this);

    // Beim Hinzufügen der Komponente automatisch "Is Trigger" anhaken
    void Reset() => GetComponent<Collider2D>().isTrigger = true;

    // Etwas kommt ins Wasser: Ente informieren, andere Objekte spritzen einmal
    void OnTriggerEnter2D(Collider2D other)
    {
        // Welle an der Eintauchstelle (einmal pro Objekt, egal wie viele Collider es hat)
        var rb = other.attachedRigidbody;
        if (ripple && rb && !other.isTrigger && rippled.Add(rb) && Mathf.Abs(rb.linearVelocity.y) >= rippleMinSpeed)
            ripple.SplashFromVelocity(rb.position.x, rb.linearVelocity.y);

        var duck = other.GetComponentInParent<DuckController>();
        if (duck) { duck.EnterWater(this); return; }

        var body = rb;
        if (!IsOtherBody(other, body)) return;
        if (!inside.Add(body)) return; // schon drin (mehrere Collider am selben Objekt)

        if (!splashForOthers || body.linearVelocity.y > -minSplashSpeed) return;
        SoundFX.Play(splashSound);
        if (splashEffect) Instantiate(splashEffect, new Vector3(other.bounds.center.x, SurfaceY, 0f), Quaternion.identity);
    }

    // Etwas ist im Wasser: Ente informieren; andere Objekte erst hinters Wasser legen, wenn sie wirklich eingetaucht sind
    void OnTriggerStay2D(Collider2D other)
    {
        var duck = other.GetComponentInParent<DuckController>();
        if (duck)
        {
            duck.EnterWater(this);
            // kleine Bugwelle beim Schwimmen
            var drb = other.attachedRigidbody;
            if (ripple && drb && duck.IsSwimming && other == FirstSolid(drb) && Mathf.Abs(drb.linearVelocity.x) > 0.5f)
                ripple.Wake(drb.position.x + Mathf.Sign(drb.linearVelocity.x) * 0.4f, drb.linearVelocity.x);
            return;
        }

        var body = other.attachedRigidbody;
        if (!IsOtherBody(other, body)) return;
        float cy = other.bounds.center.y;

        if (sunkIn.ContainsKey(body))
        {
            // wieder aufgetaucht (z. B. Kröte nur kurz mit der Seerose eingesunken): wieder nach vorne
            if (cy >= SurfaceY) RestoreOrder(body);
            return;
        }
        // z. B. Kröte auf einer Seerose, die beim Landen kurz eintaucht: noch nicht hinters Wasser
        if (cy >= SurfaceY - SinkMargin) return;

        var rends = body.GetComponentsInChildren<SpriteRenderer>();
        var saved = new (SpriteRenderer, int)[rends.Length];
        for (int i = 0; i < rends.Length; i++)
        {
            saved[i] = (rends[i], rends[i].sortingOrder);
            rends[i].sortingOrder = othersOrderInWater;
        }
        sunkIn[body] = saved;
    }

    // Etwas verlässt das Wasser
    void OnTriggerExit2D(Collider2D other)
    {
        // Welle beim Rausspringen
        var rb = other.attachedRigidbody;
        if (ripple && rb && !other.isTrigger && rippled.Remove(rb) && Mathf.Abs(rb.linearVelocity.y) >= rippleMinSpeed)
            ripple.SplashFromVelocity(rb.position.x, rb.linearVelocity.y);

        var duck = other.GetComponentInParent<DuckController>();
        if (duck) { duck.ExitWater(this); return; }
        if (other.attachedRigidbody)
        {
            inside.Remove(other.attachedRigidbody);
            // aus dem Wasser raus: wieder normal sortieren (nicht beim Untergehen, da sind die Collider nur aus)
            if (other.attachedRigidbody.position.y >= SurfaceY - SinkMargin) RestoreOrder(other.attachedRigidbody);
        }
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Collider des Wassers (funktioniert auch im Editor ohne Play)
    Collider2D Area => zone ? zone : (zone = GetComponent<Collider2D>());

    // Ein eingetauchtes Objekt wieder mit seiner ursprünglichen Reihenfolge zeichnen
    void RestoreOrder(Rigidbody2D body)
    {
        if (!sunkIn.TryGetValue(body, out var saved)) return;
        foreach (var (sr, order) in saved) if (sr) sr.sortingOrder = order;
        sunkIn.Remove(body);
    }

    // Erster fester (kein Trigger) Collider eines Körpers, damit die Bugwelle nur einmal pro Bild kommt
    static Collider2D FirstSolid(Rigidbody2D body)
    {
        body.GetAttachedColliders(tmpColliders);
        foreach (var c in tmpColliders) if (!c.isTrigger) return c;
        return null;
    }

    // Nur echte fallende Objekte zählen (keine Trigger, keine kinematischen Seerosen)
    static bool IsOtherBody(Collider2D other, Rigidbody2D body)
        => body != null && body.bodyType == RigidbodyType2D.Dynamic && !other.isTrigger;

    // =====================================================================
    // Editor-Hilfen
    // =====================================================================

    // Im Scene-Fenster die Wasseroberfläche als Linie zeigen
    void OnDrawGizmosSelected()
    {
        if (!Area) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(Area.bounds.min.x, SurfaceY, 0f), new Vector3(Area.bounds.max.x, SurfaceY, 0f));
    }
}