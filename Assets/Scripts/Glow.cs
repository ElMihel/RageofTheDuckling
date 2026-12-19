using UnityEngine;
using UnityEngine.Rendering.Universal;

// Glow: Leuchten hinter einem Objekt (z. B. der goldenen Feder) – weicher Schein, der langsam pulsiert.
// Erzeugt sein Bild selbst. Optional zusätzlich ein echtes 2D-Licht, das die Umgebung golden anstrahlt.
// Aufbau: als Kind-Objekt anlegen (oder aufs Objekt selbst), dieses Skript drauf.
public class Glow : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Schein")]
    [Tooltip("Farbe des Scheins. Alpha = wie hell")]
    public Color color = new Color(1f, 0.85f, 0.3f, 0.55f);
    [Tooltip("Durchmesser des Scheins in Einheiten")]
    public float size = 1.4f;
    [Tooltip("Reihenfolge relativ zum Bild des Eltern-Objekts (z. B. der Feder). 0 = gleiche Ebene, liegt aber trotzdem dahinter.\n" +
             "So verdeckt alles, was vor der Feder liegt (z. B. eine Höhlenwand), auch den Schein – und der Hintergrund verdeckt ihn nicht.")]
    public int glowOrderOffset = 0;
    [Tooltip("0 = weicher Verlauf, 3-5 = Pixel-Look mit Ringen")]
    public int pixelSteps = 4;

    [Header("Pulsieren")]
    [Tooltip("Wie stark Größe und Helligkeit schwanken (0 = gar nicht)")]
    public float pulse = 0.15f;
    [Tooltip("Wie schnell es pulsiert")]
    public float pulseSpeed = 1.5f;

    [Header("Echtes Licht (optional)")]
    [Tooltip("Ein Light 2D (Point) als Kind. Leer lassen = nur der gemalte Schein")]
    public Light2D light2D;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    SpriteRenderer sr;
    float baseIntensity, phase;
    float fade = 1f, fadeSpeed; // Ausblenden (z. B. Feder eingesammelt)

    // =====================================================================
    // Unity
    // =====================================================================

    // Schein-Objekt anlegen und hinter das Bild des Besitzers sortieren
    void Awake()
    {
        var go = new GameObject("Schein");
        go.transform.SetParent(transform, false);
        sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = MakeSprite(pixelSteps);
        var owner = GetComponent<SpriteRenderer>();
        if (!owner && transform.parent) owner = transform.parent.GetComponentInParent<SpriteRenderer>();
        if (owner)
        {
            sr.sortingLayerID = owner.sortingLayerID;
            sr.sortingOrder = owner.sortingOrder + glowOrderOffset;
            go.transform.localPosition = new Vector3(0f, 0f, 0.01f); // bei gleicher Order: knapp hinter der Feder
        }
        else sr.sortingOrder = 49;
        sr.color = color;
        if (light2D) baseIntensity = light2D.intensity;
        phase = Random.value * 10f;
        UpdateGlow();
    }

    // Jedes Bild: ggf. ausblenden, pulsieren
    void Update()
    {
        if (fadeSpeed > 0f) fade = Mathf.Max(0f, fade - fadeSpeed * Time.deltaTime);
        UpdateGlow();
    }

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Langsam ausblenden (z. B. wenn die Feder eingesammelt wird)
    public void FadeOut(float time) { fadeSpeed = 1f / Mathf.Max(0.01f, time); }

    // =====================================================================
    // Schein
    // =====================================================================

    // Größe und Helligkeit pulsieren lassen (unabhängig von der Größe des Eltern-Objekts), Licht mitziehen
    void UpdateGlow()
    {
        float p = 1f + Mathf.Sin((Time.time + phase) * pulseSpeed * Mathf.PI) * pulse;
        float parentScale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
        sr.transform.localScale = Vector3.one * size * p / parentScale;
        Color c = color;
        c.a *= Mathf.Lerp(1f, p, 0.7f) * fade;
        sr.color = c;
        if (light2D) light2D.intensity = baseIntensity * p * fade;
    }

    // Runder Schein: innen hell, nach außen durchsichtig. 1 Einheit groß.
    public static Sprite MakeSprite(int steps)
    {
        const int n = 48;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.filterMode = steps > 0 ? FilterMode.Point : FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < n; x++)
            for (int y = 0; y < n; y++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - d);
                a *= a;
                if (steps > 0) a = Mathf.Ceil(a * steps) / steps * (a > 0.02f ? 1f : 0f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}