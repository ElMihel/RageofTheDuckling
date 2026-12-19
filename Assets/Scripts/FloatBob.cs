using UnityEngine;

// FloatBob: lässt ein Objekt langsam schweben – hoch und runter, leicht neigen, "atmen" und zoomen.
// Für das Hauptmenü (Ente, Titel, Hintergrund). Geht mit Sprites und UI-Bildern. Alles live einstellbar.
// Aufbau: einfach auf das Objekt legen.
public class FloatBob : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("So weit hoch und runter (Sprites: Einheiten, UI: Pixel)")]
    public float height = 0.25f;
    [Tooltip("Sekunden für einmal hoch und wieder runter")]
    public float period = 3f;
    [Tooltip("Leichtes Neigen beim Schweben in Grad (0 = aus)")]
    public float tilt = 3f;
    [Tooltip("Leicht 'atmen' (breiter/schmaler), 0 = aus")]
    public float breathe = 0.02f;
    [Tooltip("Langsam näher und weiter weg zoomen (z. B. 0.04 = bis 4 % größer). Wird nie kleiner als normal, damit beim Hintergrund keine Ränder sichtbar werden")]
    public float zoom = 0f;
    [Tooltip("Sekunden für einmal ran und wieder weg")]
    public float zoomPeriod = 8f;
    [Tooltip("Startpunkt im Ablauf (0..1), damit mehrere Objekte nicht im Gleichtakt schweben")]
    [Range(0f, 1f)] public float offset = 0f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    Vector3 startPos, startScale;
    Quaternion startRot;
    RectTransform rect; // gesetzt, wenn es ein UI-Element ist

    // =====================================================================
    // Unity
    // =====================================================================

    // Startposition, -größe und -drehung merken (um die herum geschwebt wird)
    void Awake()
    {
        rect = transform as RectTransform;
        startPos = rect ? (Vector3)rect.anchoredPosition : transform.localPosition;
        startScale = transform.localScale;
        startRot = transform.localRotation;
    }

    // Jedes Bild: Position, Neigung und Größe aus Sinus-Wellen berechnen (echte Zeit, läuft auch in Pausen)
    void Update()
    {
        float a = (Time.unscaledTime / Mathf.Max(0.1f, period) + offset) * Mathf.PI * 2f;

        // hoch und runter
        float y = Mathf.Sin(a) * height;
        if (rect) rect.anchoredPosition = (Vector2)startPos + new Vector2(0f, y);
        else transform.localPosition = startPos + new Vector3(0f, y, 0f);

        // neigt sich etwas später als die Bewegung (wirkt weicher)
        transform.localRotation = startRot * Quaternion.Euler(0f, 0f, Mathf.Sin(a - 0.8f) * tilt);

        // atmen (breiter = flacher) und langsam zoomen (1 .. 1 + zoom)
        float s = 1f + Mathf.Sin(a * 2f) * breathe;
        float z = 1f + zoom * (0.5f - 0.5f * Mathf.Cos((Time.unscaledTime / Mathf.Max(0.1f, zoomPeriod) + offset) * Mathf.PI * 2f));
        transform.localScale = new Vector3(startScale.x * s * z, startScale.y / s * z, startScale.z);
    }
}