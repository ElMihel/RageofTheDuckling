using UnityEngine;
using UnityEngine.UI;

// RageBar: Zorn-Leiste, zeigt, wie voll der Zorn der Ente ist.
// Voll: blinkt und zeigt den Tasten-Hinweis. Im Wutanfall: leuchtet rot und läuft leer.
// Aufbau im Canvas: Rahmen-Bild mit diesem Skript, darin ein Bild "Füllung" mit Image Type = Filled (Horizontal).
public class RageBar : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Leer = wird automatisch gefunden.")]
    public DuckController duck;
    [Tooltip("Das Füll-Bild. Image Type muss 'Filled' sein (Fill Method: Horizontal).")]
    public Image fill;
    [Tooltip("Optional: Hinweis, der nur bei voller Leiste erscheint (z. B. Text \"Q\").")]
    public GameObject readyHint;

    [Header("Farben")]
    [Tooltip("Farbe je nach Füllstand: links = fast leer, rechts = fast voll. Tipp: Füll-Bild weiß/hellgrau zeichnen, dann kommen die Farben sauber raus.")]
    public Gradient fillColors = DefaultGradient();
    [Tooltip("Blinkt zwischen dieser und der Füll-Farbe, wenn die Leiste voll ist.")]
    public Color readyColor = new Color(1f, 0.95f, 0.3f);
    [Tooltip("Farbe im Wutanfall")]
    public Color ragingColor = new Color(1f, 0.2f, 0.1f);

    [Header("Animation")]
    [Tooltip("Wie schnell die Anzeige dem echten Wert folgt (größer = schneller).")]
    public float followSpeed = 8f;
    [Tooltip("Wie stark die Leiste bei voll / im Wutanfall pulsiert (Größe).")]
    public float pulseAmount = 0.06f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    float shown;        // angezeigter Füllstand (zieht dem echten weich nach)
    Vector3 baseScale;

    // =====================================================================
    // Unity
    // =====================================================================

    // Ente suchen, Startgröße merken
    void Start()
    {
        if (!duck) duck = FindFirstObjectByType<DuckController>();
        baseScale = transform.localScale;
        if (readyHint) readyHint.SetActive(false);
    }

    // Füllstand weich nachziehen, Farbe und Pulsieren je nach Zustand (Echtzeit, läuft auch im Hit-Stop)
    void Update()
    {
        if (!duck || !fill) return;
        float dt = Time.unscaledDeltaTime;
        shown = Mathf.MoveTowards(shown, duck.RageFraction, Mathf.Max(0.02f, Mathf.Abs(duck.RageFraction - shown)) * followSpeed * dt);
        fill.fillAmount = shown;

        float pulse = 0f;
        if (duck.IsRaging)
        {
            fill.color = ragingColor;
            pulse = Mathf.Sin(Time.unscaledTime * 14f);
        }
        else if (duck.RageReady)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f);
            fill.color = Color.Lerp(fillColors.Evaluate(1f), readyColor, k);
            pulse = Mathf.Sin(Time.unscaledTime * 8f);
        }
        else fill.color = fillColors.Evaluate(shown);

        transform.localScale = baseScale * (1f + pulse * pulseAmount);
        if (readyHint) readyHint.SetActive(duck.RageReady);
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Standard-Farbverlauf: gelb (ruhig) → orange → rot (gleich platzt sie)
    static Gradient DefaultGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.85f, 0.3f), 0f),   // gelb: noch ruhig
                new GradientColorKey(new Color(1f, 0.55f, 0.15f), 0.5f), // orange: wird sauer
                new GradientColorKey(new Color(0.95f, 0.2f, 0.1f), 1f),  // rot: gleich platzt sie
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }
}