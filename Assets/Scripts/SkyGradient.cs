using UnityEngine;

// SkyGradient: Himmel mit Farbverlauf, der immer das ganze Kamerabild füllt (optional im Pixel-Look mit Dithering).
// Aufbau: leeres Objekt als KIND der Main Camera anlegen (dann wandert es mit), dieses Skript drauf.
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class SkyGradient : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Der Verlauf: LINKS = oben am Himmel, RECHTS = unten am Horizont.")]
    public Gradient gradient = DefaultGradient();
    [Tooltip("0 = weicher Verlauf. Eine Zahl (z. B. 8) = so viele Farbstufen, wirkt wie Pixel-Art.")]
    public int steps = 8;

    [Header("Pixel-Look")]
    [Tooltip("Himmel in groben Pixeln zeichnen.")]
    public bool pixelated = true;
    [Tooltip("Pixel pro Einheit. Kleiner = gröbere Pixel. Am besten so wie deine Sprites (z. B. 16 oder 18), oder etwas weniger.")]
    public float pixelsPerUnit = 16f;
    [Tooltip("Pixelmuster (Dithering) zwischen den Farbstufen, wie in alten Konsolenspielen. Braucht Steps > 0.")]
    public bool dither = true;
    [Tooltip("Order in Layer: ganz nach hinten, hinter alle anderen Ebenen.")]
    public int orderInLayer = -100;
    [Tooltip("Etwas größer als das Kamerabild, damit beim Wackeln nie ein Rand zu sehen ist.")]
    public float overscan = 1.2f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    SpriteRenderer sr;
    Camera cam;
    Texture2D tex;
    bool dirty = true;
    float builtAspect, builtSize;

    // 4x4-Muster für das Dithering (Werte 0..1)
    static readonly float[,] Bayer =
    {
        { 0f / 16, 8f / 16, 2f / 16, 10f / 16 },
        { 12f / 16, 4f / 16, 14f / 16, 6f / 16 },
        { 3f / 16, 11f / 16, 1f / 16, 9f / 16 },
        { 15f / 16, 7f / 16, 13f / 16, 5f / 16 },
    };

    // =====================================================================
    // Unity
    // =====================================================================

    // Beim Aktivieren und bei jeder Änderung im Inspector: Verlauf neu erzeugen
    void OnEnable() => dirty = true;
    void OnValidate() => dirty = true;

    // Verlauf bei Bedarf neu bauen und immer passend vor die Kamera legen
    void LateUpdate()
    {
        if (!sr) sr = GetComponent<SpriteRenderer>();
        if (!cam) cam = GetComponentInParent<Camera>();
        // neu bauen, wenn etwas geändert wurde oder sich die Kamera-Größe geändert hat
        if (cam && pixelated && (!Mathf.Approximately(cam.aspect, builtAspect) || !Mathf.Approximately(cam.orthographicSize, builtSize)))
            dirty = true;
        if (dirty) Rebuild();
        FitToCamera();
    }

    // Beim Entfernen die erzeugte Textur aufräumen
    void OnDestroy()
    {
        if (tex) DestroyImmediate(tex);
    }

    // =====================================================================
    // Verlauf
    // =====================================================================

    // Textur aus dem Verlauf erzeugen (glatt: 1 Pixel breit, Pixel-Look: so groß wie das Bild in groben Pixeln)
    void Rebuild()
    {
        dirty = false;
        int width = 1, height = steps > 0 ? steps : 256;
        if (pixelated && cam && cam.orthographic)
        {
            float viewH = cam.orthographicSize * 2f * overscan;
            width = Mathf.Clamp(Mathf.CeilToInt(viewH * cam.aspect * pixelsPerUnit), 1, 2048);
            height = Mathf.Clamp(Mathf.CeilToInt(viewH * pixelsPerUnit), 1, 2048);
            builtAspect = cam.aspect;
            builtSize = cam.orthographicSize;
        }

        if (tex) DestroyImmediate(tex);
        tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = (steps > 0 || pixelated) ? FilterMode.Point : FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };

        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            float t = height > 1 ? 1f - y / (float)(height - 1) : 0f; // y = 0 ist unten, t = 0 ist oben
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = ColorAt(t, x, y);
        }
        tex.SetPixels(pixels);
        tex.Apply();

        var sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), height);
        sprite.hideFlags = HideFlags.DontSave;
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Simple;
        sr.sortingOrder = orderInLayer;
    }

    // Farbe an einer Stelle: glatt, in Stufen oder in Stufen mit Pixelmuster dazwischen
    Color ColorAt(float t, int x, int y)
    {
        if (steps <= 1) return gradient.Evaluate(t);
        float pos = t * (steps - 1);
        int low = Mathf.FloorToInt(pos);
        float frac = pos - low;
        int index = dither && pixelated ? (frac > Bayer[y & 3, x & 3] ? low + 1 : low) : Mathf.RoundToInt(pos);
        index = Mathf.Clamp(index, 0, steps - 1);
        return gradient.Evaluate(index / (float)(steps - 1));
    }

    // Genau so groß machen wie das Kamerabild (plus etwas Rand) und mittig davor legen
    void FitToCamera()
    {
        if (!cam || !cam.orthographic || !sr.sprite) return;
        float h = cam.orthographicSize * 2f * overscan;
        float w = h * cam.aspect;
        Vector2 size = sr.sprite.bounds.size;
        transform.localPosition = new Vector3(0f, 0f, 10f);
        transform.localRotation = Quaternion.identity;
        transform.localScale = new Vector3(w / size.x, h / size.y, 1f);
    }

    // Standard-Verlauf: oben kräftiges Blau, unten helles Türkis
    static Gradient DefaultGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(new Color(0.35f, 0.65f, 1f), 0f), new GradientColorKey(new Color(0.55f, 1f, 1f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }
}