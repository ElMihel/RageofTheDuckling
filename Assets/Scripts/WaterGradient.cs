using UnityEngine;

// WaterGradient: Wasser mit Farbverlauf von der Oberfläche nach unten (wie SkyGradient, aber fest im Level).
// Aufbau: leeres Objekt, am einfachsten als KIND des bisherigen Wasser-Objekts, dieses Skript drauf.
// "Fit To" auf dessen Sprite Renderer ziehen, dann passt sich der Verlauf automatisch an Größe und Lage an.
[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class WaterGradient : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Der Verlauf: LINKS = an der Wasseroberfläche, RECHTS = ganz unten in der Tiefe.")]
    public Gradient gradient = DefaultGradient();
    [Tooltip("0 = weicher Verlauf. Eine Zahl (z. B. 6) = so viele Farbstufen, wirkt wie Pixel-Art.")]
    public int steps = 6;

    [Header("Größe")]
    [Tooltip("Optional: Renderer (z. B. dein altes Wasser-Sprite), dessen Größe und Lage übernommen wird.\n" +
             "Leer = Breite und Tiefe unten selbst einstellen; das Objekt sitzt dann oben mittig an der Oberfläche.")]
    public Renderer fitTo;
    [Tooltip("Auch alle Sprites UNTER Fit To mit abdecken (z. B. Kopien von Parallax oder mehrere Wasser-Stücke).")]
    public bool includeChildren = true;
    [Tooltip("Weitere Wasser-Sprites, die mit abgedeckt werden sollen (z. B. ein zweites Becken daneben).")]
    public Renderer[] alsoFit;
    [Tooltip("Breite in Einheiten (nur wenn Fit To leer ist).")]
    public float width = 50f;
    [Tooltip("Tiefe in Einheiten (nur wenn Fit To leer ist).")]
    public float depth = 6f;

    [Header("Pixel-Look")]
    [Tooltip("Pixel pro Einheit. Kleiner = gröbere Pixel. Am besten wie beim Himmel.")]
    public float pixelsPerUnit = 16f;
    [Tooltip("Pixelmuster (Dithering) zwischen den Farbstufen. Braucht Steps > 0.")]
    public bool dither = true;

    [Header("Oberfläche")]
    [Tooltip("Heller Streifen ganz oben an der Wasserkante (in Pixeln, 0 = aus).")]
    public int surfaceLinePixels = 1;
    [Tooltip("Farbe des Streifens")]
    public Color surfaceLineColor = new Color(0.75f, 1f, 1f, 1f);

    [Header("Zeichen-Reihenfolge")]
    [Tooltip("Leer = Sorting Layer von Fit To übernehmen.")]
    public string sortingLayerName = "";
    [Tooltip("Mit Fit To: wird zur Order des alten Wassers ADDIERT (1 = knapp darüber, verdeckt es).\nOhne Fit To: die Order in Layer selbst.")]
    public int orderInLayer = 1;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    SpriteRenderer sr;
    Texture2D tex;
    bool dirty = true;
    int builtHeight;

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

    // Größe bestimmen, bei Bedarf neu bauen und auf die Wasserfläche legen
    void LateUpdate()
    {
        if (!sr) sr = GetComponent<SpriteRenderer>();
        GetArea(out Vector2 topCenter, out float w, out float d);

        int height = Mathf.Clamp(Mathf.RoundToInt(d * pixelsPerUnit), 1, 4096);
        if (height != builtHeight) dirty = true;
        if (dirty) Rebuild(height);
        if (!sr.sprite) return;

        // als Kachel nebeneinander: der Verlauf ist nur 4 Pixel breit und wird über die ganze Breite wiederholt
        transform.position = new Vector3(topCenter.x, topCenter.y, transform.position.z);
        transform.rotation = Quaternion.identity;
        Vector3 parentScale = transform.parent ? transform.parent.lossyScale : Vector3.one;
        transform.localScale = new Vector3(1f / Mathf.Max(parentScale.x, 0.0001f), 1f / Mathf.Max(parentScale.y, 0.0001f), 1f);
        sr.drawMode = SpriteDrawMode.Tiled;
        sr.tileMode = SpriteTileMode.Continuous;
        sr.size = new Vector2(w, d);
        ApplySorting();
    }

    // Beim Entfernen die erzeugte Textur aufräumen
    void OnDestroy()
    {
        if (tex) DestroyImmediate(tex);
    }

    // =====================================================================
    // Verlauf
    // =====================================================================

    // Wasserfläche: aus Fit To (oben mittig, Breite, Tiefe) oder aus den eigenen Werten
    void GetArea(out Vector2 topCenter, out float w, out float d)
    {
        if (fitTo && fitTo != sr)
        {
            Bounds b = fitTo.bounds;
            if (includeChildren)
                foreach (var r in fitTo.GetComponentsInChildren<Renderer>())
                    if (r != sr && !r.transform.IsChildOf(transform) && r is SpriteRenderer) b.Encapsulate(r.bounds);
            if (alsoFit != null)
                foreach (var r in alsoFit)
                    if (r && r != sr) b.Encapsulate(r.bounds);
            topCenter = new Vector2(b.center.x, b.max.y);
            w = b.size.x;
            d = b.size.y;
        }
        else
        {
            topCenter = transform.position;
            w = width;
            d = depth;
        }
    }

    // Textur bauen: 4 Pixel breit (für das Dithering-Muster), so hoch wie die Tiefe in Pixeln
    void Rebuild(int height)
    {
        dirty = false;
        builtHeight = height;
        const int width = 4;

        if (tex) DestroyImmediate(tex);
        tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Point,
            hideFlags = HideFlags.DontSave
        };

        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            int fromTop = height - 1 - y;                         // 0 = oberste Pixelreihe
            float t = height > 1 ? fromTop / (float)(height - 1) : 0f; // t = 0 an der Oberfläche
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = fromTop < surfaceLinePixels ? surfaceLineColor : ColorAt(t, x, y);
        }
        tex.SetPixels(pixels);
        tex.Apply();

        // Drehpunkt oben mittig = Wasseroberfläche
        var sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 1f),
                                   pixelsPerUnit, 0, SpriteMeshType.FullRect);
        sprite.hideFlags = HideFlags.DontSave;
        sr.sprite = sprite;
    }

    // Farbe an einer Stelle: glatt, in Stufen oder in Stufen mit Pixelmuster dazwischen
    Color ColorAt(float t, int x, int y)
    {
        if (steps <= 1) return gradient.Evaluate(t);
        float pos = t * (steps - 1);
        int low = Mathf.FloorToInt(pos);
        float frac = pos - low;
        int index = dither ? (frac > Bayer[y & 3, x & 3] ? low + 1 : low) : Mathf.RoundToInt(pos);
        index = Mathf.Clamp(index, 0, steps - 1);
        return gradient.Evaluate(index / (float)(steps - 1));
    }

    // Sorting Layer und Order setzen (mit Fit To relativ zum alten Wasser)
    void ApplySorting()
    {
        if (!string.IsNullOrEmpty(sortingLayerName)) sr.sortingLayerName = sortingLayerName;
        else if (fitTo) sr.sortingLayerID = fitTo.sortingLayerID;
        sr.sortingOrder = fitTo ? fitTo.sortingOrder + orderInLayer : orderInLayer;
    }

    // Standard-Verlauf: oben helles Türkis, unten dunkles Blau
    static Gradient DefaultGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.30f, 0.62f, 0.70f), 0f),
                new GradientColorKey(new Color(0.16f, 0.40f, 0.52f), 0.4f),
                new GradientColorKey(new Color(0.06f, 0.16f, 0.28f), 1f)
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }
}