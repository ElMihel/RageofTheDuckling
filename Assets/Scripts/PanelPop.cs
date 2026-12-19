using UnityEngine;

// PanelPop: "Aufploppen" beim Öffnen – das Panel startet klein, wird kurz etwas zu groß und federt auf normal.
// Dazu blendet es weich ein. Läuft auch im Pause-Menü (echte Zeit).
// Aufbau: auf jedes Panel legen, das so aufgehen soll (Pause, Einstellungen, Hauptmenü …).
public class PanelPop : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("So klein fängt es an (1 = normal)")]
    [Range(0f, 1f)] public float startScale = 0.6f;
    [Tooltip("Dauer der Animation in Sekunden")]
    public float duration = 0.25f;
    [Tooltip("Wie stark es über das Ziel hinaus federt (0 = gar nicht)")]
    public float overshoot = 1.7f;
    [Tooltip("Dabei auch einblenden")]
    public bool fadeIn = true;
    [Tooltip("Ton beim Öffnen (optional)")]
    public Sfx popSound;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    CanvasGroup group;               // zum Einblenden
    Vector3 baseScale = Vector3.one;
    float t = -1f;                   // Zeit seit dem Öffnen, -1 = keine Animation

    // =====================================================================
    // Unity
    // =====================================================================

    // Normale Größe merken, CanvasGroup zum Einblenden holen/anlegen
    void Awake()
    {
        baseScale = transform.localScale;
        group = GetComponent<CanvasGroup>();
        if (!group && fadeIn) group = gameObject.AddComponent<CanvasGroup>();
    }

    // Panel geht auf: Animation von vorne starten
    void OnEnable()
    {
        t = 0f;
        Apply(0f);
        SoundFX.Play(popSound);
    }

    // Panel geht zu: sofort zurück auf normal
    void OnDisable()
    {
        transform.localScale = baseScale;
        if (group) group.alpha = 1f;
    }

    // Animation weiterlaufen lassen (echte Zeit)
    void Update()
    {
        if (t < 0f) return;
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / Mathf.Max(0.01f, duration));
        Apply(k);
        if (k >= 1f) t = -1f;
    }

    // =====================================================================
    // Animation
    // =====================================================================

    // Größe und Durchsichtigkeit zum Zeitpunkt k (0 = Start, 1 = fertig). "Back"-Kurve: schießt über 1 hinaus und kommt zurück
    void Apply(float k)
    {
        float c1 = overshoot, c3 = c1 + 1f;
        float e = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
        transform.localScale = baseScale * Mathf.LerpUnclamped(startScale, 1f, e);
        if (group && fadeIn) group.alpha = Mathf.Clamp01(k * 2.5f);
    }
}