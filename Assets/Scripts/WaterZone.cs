using System.Collections.Generic;
using UnityEngine;

// Wasser: Die Ente schwimmt darin an der Oberfläche.
// Auf ein Objekt mit Box Collider 2D legen und dort "Is Trigger" anhaken.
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

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Alle Wasser-Zonen im Level (damit die Ente das Wasser unter sich schon VOR dem Eintauchen kennt)
    public static readonly List<WaterZone> All = new List<WaterZone>();

    // Höhe der Wasseroberfläche
    public float SurfaceY => zone.bounds.max.y + surfaceOffset;

    // Liegt diese X-Position über dem Wasser?
    public bool ContainsX(float x) => zone && x >= zone.bounds.min.x && x <= zone.bounds.max.x;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    Collider2D zone;
    readonly HashSet<Rigidbody2D> inside = new HashSet<Rigidbody2D>(); // schon gespritzt
    readonly HashSet<Rigidbody2D> sunkIn = new HashSet<Rigidbody2D>(); // schon hinters Wasser gelegt

    // =====================================================================
    // Unity
    // =====================================================================

    // Collider holen
    void Awake() => zone = GetComponent<Collider2D>();

    // In die Liste aller Wasser-Zonen eintragen
    void OnEnable() => All.Add(this);

    // Aus der Liste austragen
    void OnDisable() => All.Remove(this);

    // Beim Hinzufügen der Komponente automatisch "Is Trigger" anhaken
    void Reset() => GetComponent<Collider2D>().isTrigger = true;

    // Etwas kommt ins Wasser: Ente informieren, andere Objekte spritzen einmal
    void OnTriggerEnter2D(Collider2D other)
    {
        var duck = other.GetComponentInParent<DuckController>();
        if (duck) { duck.EnterWater(this); return; }

        var body = other.attachedRigidbody;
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
        if (duck) { duck.EnterWater(this); return; }

        var body = other.attachedRigidbody;
        if (!IsOtherBody(other, body) || sunkIn.Contains(body)) return;
        if (other.bounds.center.y >= SurfaceY) return; // z. B. Kröte auf einer Seerose

        sunkIn.Add(body);
        foreach (var sr in body.GetComponentsInChildren<SpriteRenderer>())
            sr.sortingOrder = othersOrderInWater;
    }

    // Etwas verlässt das Wasser
    void OnTriggerExit2D(Collider2D other)
    {
        var duck = other.GetComponentInParent<DuckController>();
        if (duck) { duck.ExitWater(this); return; }
        if (other.attachedRigidbody) inside.Remove(other.attachedRigidbody);
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Nur echte fallende Objekte zählen (keine Trigger, keine kinematischen Seerosen)
    static bool IsOtherBody(Collider2D other, Rigidbody2D body)
        => body != null && body.bodyType == RigidbodyType2D.Dynamic && !other.isTrigger;

    // Im Scene-Fenster die Wasseroberfläche als Linie zeigen
    void OnDrawGizmosSelected()
    {
        var c = GetComponent<Collider2D>();
        if (!c) return;
        Gizmos.color = Color.cyan;
        float y = c.bounds.max.y + surfaceOffset;
        Gizmos.DrawLine(new Vector3(c.bounds.min.x, y, 0f), new Vector3(c.bounds.max.x, y, 0f));
    }
}