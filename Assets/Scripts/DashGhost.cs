using UnityEngine;

// DashGhost: Nachbild beim Dash – verblasst und löscht sich danach selbst.
// Aufbau: nichts zu tun. Wird vom DuckController erzeugt.
public class DashGhost : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("So lange ist das Nachbild zu sehen (Sekunden)")]
    public float lifetime = 0.2f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    SpriteRenderer sr;
    Color startColor;
    float t;

    // =====================================================================
    // Unity
    // =====================================================================

    // Startfarbe merken
    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr) startColor = sr.color;
    }

    // Langsam durchsichtig werden, danach löschen
    void Update()
    {
        t += Time.deltaTime;
        if (sr)
        {
            Color c = startColor;
            c.a = Mathf.Lerp(startColor.a, 0f, t / lifetime);
            sr.color = c;
        }
        if (t >= lifetime) Destroy(gameObject);
    }
}