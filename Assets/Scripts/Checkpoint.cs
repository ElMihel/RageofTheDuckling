using UnityEngine;

// Checkpoint: Läuft die Ente durch, startet sie nach einem Tod (oder dem Hecht) hier neu.
// Aufbau: Sprite (z. B. Fähnchen) + Box Collider 2D (wird automatisch zum Trigger) + dieses Skript.
[RequireComponent(typeof(Collider2D))]
public class Checkpoint : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Hier taucht die Ente auf, relativ zum Checkpoint (z. B. etwas über dem Boden). Grüner Kreis im Scene View")]
    public Vector2 spawnOffset = new Vector2(0f, 0.5f);
    [Tooltip("Ton beim Aktivieren")]
    public Sfx activateSound;
    [Tooltip("Optional: Effekt beim Aktivieren (z. B. Glitzer)")]
    public GameObject activateEffect;
    [Tooltip("Optional: Bild, wenn er aktiv ist (z. B. Fähnchen oben)")]
    public Sprite activeSprite;
    [Tooltip("Kurze Meldung am Bildschirm. Leer = keine")]
    public string notice = "Checkpoint!";

    // =====================================================================
    // Interne Werte
    // =====================================================================

    bool active; // schon ausgelöst? (zählt nur einmal)

    // =====================================================================
    // Unity
    // =====================================================================

    // Collider immer als Trigger benutzen (man soll durchlaufen, nicht dagegen)
    void Awake() => GetComponent<Collider2D>().isTrigger = true;

    // Ente läuft durch: Startpunkt setzen, Ton, Effekt, Bild wechseln, Meldung zeigen
    void OnTriggerEnter2D(Collider2D other)
    {
        if (active) return;
        var duck = other.GetComponentInParent<DuckController>();
        if (!duck) return;
        active = true;

        duck.SetSpawnPoint((Vector2)transform.position + spawnOffset);
        SoundFX.Play(activateSound);
        if (activateEffect) Instantiate(activateEffect, transform.position, Quaternion.identity);
        var sr = GetComponent<SpriteRenderer>();
        if (sr && activeSprite) sr.sprite = activeSprite;
        if (!string.IsNullOrEmpty(notice)) ScreenNotice.Show(notice);
    }

    // Im Scene View: grüner Kreis, wo die Ente auftaucht
    void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere((Vector2)transform.position + spawnOffset, 0.3f);
    }
}