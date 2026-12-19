using UnityEngine;

// GoldenFeather: goldene Feder zum Einsammeln. Schwebt leicht auf und ab und dreht sich hin und her.
// Beim Einsammeln: Sound, Effekt, sofort weg, und am Bildschirm "Goldene Feder gefunden! 1/5".
// Aufbau: Sprite + Collider 2D (wird automatisch zum Trigger) + dieses Skript.
[RequireComponent(typeof(Collider2D))]
public class GoldenFeather : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Schweben")]
    [Tooltip("So weit hoch und runter (Einheiten)")]
    public float bobHeight = 0.12f;
    [Tooltip("Wie schnell sie schwebt")]
    public float bobSpeed = 1.2f;
    [Tooltip("Hin- und Herdrehen in Grad")]
    public float swayAngle = 8f;
    [Tooltip("Wie schnell sie sich dreht")]
    public float swaySpeed = 0.9f;

    [Header("Einsammeln")]
    [Tooltip("Ton beim Einsammeln")]
    public Sfx collectSound;
    [Tooltip("Optional: Effekt, der beim Einsammeln erzeugt wird (z. B. Glitzer)")]
    public GameObject collectEffect;
    [Tooltip("Bild in der Meldung links am Bildschirm. Leer = das Bild der Feder")]
    public Sprite noticeIcon;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    Vector3 basePos;
    float phase;      // damit nicht alle Federn im Gleichtakt schweben
    bool collected;

    // =====================================================================
    // Unity
    // =====================================================================

    // Startposition merken, Collider zum Trigger machen
    void Awake()
    {
        basePos = transform.position;
        phase = Random.value * 10f;
        GetComponent<Collider2D>().isTrigger = true;
    }

    // Schweben und hin und her drehen
    void Update()
    {
        float t = Time.time + phase;
        transform.position = basePos + Vector3.up * Mathf.Sin(t * bobSpeed * Mathf.PI) * bobHeight;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * swaySpeed * Mathf.PI) * swayAngle);
    }

    // Ente berührt die Feder: einsammeln (Ton, Effekt, zählen, Meldung, weg)
    void OnTriggerEnter2D(Collider2D other)
    {
        if (collected) return;
        if (!other.GetComponentInParent<DuckController>()) return;
        collected = true;

        SoundFX.Play(collectSound);
        if (collectEffect) Instantiate(collectEffect, transform.position, Quaternion.identity);
        LevelProgress.FeatherCollected();

        // Meldung links: "Goldene Feder gefunden! 1/5"
        var p = LevelProgress.Instance;
        string count = p ? $" {p.FeathersFound}/{p.FeathersTotal}" : "";
        var sr = GetComponent<SpriteRenderer>();
        ScreenNotice.Show("Goldene Feder gefunden!" + count, noticeIcon ? noticeIcon : (sr ? sr.sprite : null));

        Destroy(gameObject); // einfach weg
    }
}