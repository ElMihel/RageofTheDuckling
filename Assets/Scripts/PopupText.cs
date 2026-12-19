using TMPro;
using UnityEngine;

// PopupText: kurze Text-Anzeige in der Welt (z. B. "x3!" bei der Kette oder "WUT!"):
// ploppt auf (mit weißem Blitz), wackelt, steigt nach oben und blendet aus.
// Je länger die Kette, desto größer, wackliger, blinkender und "wütender" in der Farbe, jeweils mit Obergrenze.
// Aufbau: leeres Objekt mit diesem Skript, darunter ein "Text - TextMeshPro" (3D-Text, nicht UI).
public class PopupText : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Der Text (TextMeshPro). Leer = wird im Kind-Objekt gesucht.")]
    public TMP_Text label;
    [Tooltip("So lange bleibt die Anzeige sichtbar (Sekunden).")]
    public float lifetime = 0.7f;
    [Tooltip("So weit steigt sie dabei nach oben (Einheiten).")]
    public float rise = 0.8f;
    [Tooltip("So groß ploppt sie am Anfang auf (1 = normale Größe).")]
    public float popScale = 1.6f;

    [Header("Größe")]
    [Tooltip("Pro Kettenglied wird der Text so viel größer.")]
    public float growPerLevel = 0.12f;
    [Tooltip("Größer als das wird es nie (1.6 = höchstens 60 % größer als normal).")]
    public float maxGrow = 1.6f;

    [Header("Farbe")]
    [Tooltip("Farbverlauf: links = x2, rechts = ab 'Level For Full Color'. WUT! nimmt die rechte Farbe.")]
    public Gradient colors = DefaultGradient();
    [Tooltip("Ab dieser Kettenlänge ist die Farbe ganz rechts im Verlauf erreicht.")]
    public int levelForFullColor = 6;

    [Header("Blitz")]
    [Tooltip("Am Anfang so lange weiß, dann Farbe (Sekunden).")]
    public float flashTime = 0.07f;
    [Tooltip("Farbe des Blitzes")]
    public Color flashColor = Color.white;
    [Tooltip("Bei längeren Ketten blinkt es danach noch so oft pro Kettenglied zwischen Weiß und Farbe ...")]
    public float blinksPerLevel = 0.5f;
    [Tooltip("... aber höchstens so oft.")]
    public int maxBlinks = 3;
    [Tooltip("Dauer eines Blinkens (Sekunden)")]
    public float blinkTime = 0.05f;

    [Header("Wackeln")]
    [Tooltip("Pro Kettenglied wackelt es so viel mehr (Grad).")]
    public float wobblePerLevel = 3f;
    [Tooltip("Mehr als das wackelt es nie (Grad).")]
    public float maxWobble = 15f;
    [Tooltip("Wie schnell es wackelt")]
    public float wobbleSpeed = 30f;
    [Tooltip("Zusätzliches Zittern der Position pro Kettenglied (Einheiten), mit Obergrenze 'Max Shake'.")]
    public float shakePerLevel = 0.01f;
    public float maxShake = 0.06f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    Vector3 startPos, baseScale;
    Color color;                      // Farbe nach dem Blitz
    float t, wobble, shake, phase;
    int blinks;

    // =====================================================================
    // Unity
    // =====================================================================

    // Text holen und Startwerte merken
    void Awake()
    {
        if (!label) label = GetComponentInChildren<TMP_Text>();
        startPos = transform.position;
        baseScale = transform.localScale;
        phase = Random.value * 10f;
    }

    // Aufploppen, Blitz, Wackeln, nach oben steigen, ausblenden (Echtzeit, läuft auch im Hit-Stop)
    void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / lifetime);

        float pop = Mathf.Lerp(popScale, 1f, Mathf.Clamp01(t / 0.12f));
        transform.localScale = baseScale * pop;

        // Wackeln: stark am Anfang, wird ruhiger
        float calm = 1f - k;
        float angle = Mathf.Sin((t + phase) * wobbleSpeed) * wobble * calm;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        Vector3 jitter = shake > 0f ? (Vector3)(Random.insideUnitCircle * shake * calm) : Vector3.zero;
        transform.position = startPos + Vector3.up * rise * (1f - (1f - k) * (1f - k)) + jitter;

        if (label)
        {
            // erst Weiß, dann ggf. ein paar Mal blinken, dann Farbe
            Color c = color;
            if (t < flashTime) c = flashColor;
            else if (blinks > 0)
            {
                int step = Mathf.FloorToInt((t - flashTime) / Mathf.Max(0.01f, blinkTime));
                if (step < blinks * 2 && step % 2 == 1) c = flashColor;
            }
            c.a = k < 0.6f ? 1f : Mathf.Lerp(1f, 0f, (k - 0.6f) / 0.4f);
            label.color = c;
        }
        if (k >= 1f) Destroy(gameObject);
    }

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Text setzen; level = Kettenlänge (macht Größe, Farbe, Blitz und Wackeln kräftiger)
    public void Show(string text, int level)
    {
        if (label) label.text = text;
        int extra = Mathf.Max(0, level - 2);

        float k = levelForFullColor > 2 ? Mathf.Clamp01(extra / (float)(levelForFullColor - 2)) : 1f;
        color = colors.Evaluate(k);

        baseScale *= Mathf.Min(1f + extra * growPerLevel, Mathf.Max(1f, maxGrow));
        wobble = Mathf.Min(extra * wobblePerLevel, maxWobble);
        shake = Mathf.Min(extra * shakePerLevel, maxShake);
        blinks = Mathf.Min(Mathf.FloorToInt(extra * blinksPerLevel), maxBlinks);

        transform.localScale = baseScale * popScale;
        if (label) label.color = flashColor;
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Standard-Farbverlauf: gelb → orange → rot
    static Gradient DefaultGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0f),   // gelb
                new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0.5f), // orange
                new GradientColorKey(new Color(1f, 0.2f, 0.12f), 1f),    // rot
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }
}