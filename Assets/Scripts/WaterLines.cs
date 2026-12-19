using UnityEngine;

// WaterLines: animierte Glanz-Linien auf dem Wasser. Kurze helle Striche tauchen auf, ziehen langsam zur Seite,
// werden länger und verschwinden wieder. Oben an der Oberfläche mehr, nach unten weniger.
// Aufbau: leeres Objekt (z. B. Kind des Wasser-Verlaufs), dieses Skript drauf, "Fit To" auf das Wasser ziehen.
// Läuft auch im Editor ohne Play (Haken "Preview In Editor"), Änderungen im Inspector wirken sofort.
[ExecuteAlways]
[DefaultExecutionOrder(300)] // nach Kamera, Parallax und Spiegelungen
public class WaterLines : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Linien auch ohne Play im Editor laufen lassen, zum Ausprobieren.")]
    public bool previewInEditor = true;

    [Header("Fläche")]
    [Tooltip("Renderer des Wassers (z. B. Wasser-Verlauf). Leer = Breite/Tiefe unten, Objekt sitzt oben mittig an der Oberfläche.")]
    public Renderer fitTo;
    [Tooltip("Nur ohne Fit To: Breite und Tiefe der Fläche (Einheiten)")]
    public float width = 50f;
    public float depth = 6f;
    [Tooltip("Abstand zur Oberkante, damit keine Linie auf der Wasserkante sitzt (Einheiten).")]
    public float topMargin = 0.15f;
    [Tooltip("Nur bis zu dieser Tiefe Linien zeichnen (Einheiten). 0 = ganze Tiefe.")]
    public float maxDepth = 0f;

    [Header("Linien")]
    [Tooltip("Wie viele Linien gleichzeitig pro 10 Einheiten Breite.")]
    public float linesPer10Units = 6f;
    [Tooltip("Länge in Pixeln (min/max).")]
    public Vector2Int lengthPixels = new Vector2Int(4, 14);
    [Tooltip("Dicke in Pixeln.")]
    public int thicknessPixels = 1;
    [Tooltip("Wie lange eine Linie lebt (Sekunden, min/max).")]
    public Vector2 lifeTime = new Vector2(1.2f, 2.6f);
    [Tooltip("Seitliches Treiben (Einheiten pro Sekunde, min/max). Negativ = nach links.")]
    public Vector2 driftSpeed = new Vector2(0.05f, 0.25f);
    [Range(0f, 3f), Tooltip("Wie stark sich die Linien zur Oberfläche hin sammeln (0 = gleichmäßig, 2 = viel mehr oben).")]
    public float surfaceBias = 1.5f;
    [Tooltip("Farbe. Alpha = wie hell die Linien höchstens werden.")]
    public Color color = new Color(0.8f, 1f, 1f, 0.7f);
    [Tooltip("Unten heller oder dunkler? Farbe der tiefsten Linien.")]
    public Color deepColor = new Color(0.6f, 0.9f, 1f, 0.3f);

    [Header("Zweite Farbe")]
    [Tooltip("Heller Glanzpunkt in der Mitte jeder Linie. Alpha 0 = aus.")]
    public Color highlightColor = new Color(1f, 1f, 1f, 0.9f);
    [Range(0.1f, 1f), Tooltip("Wie lang der Glanzpunkt ist, im Verhältnis zur Linie (0.4 = 40 % in der Mitte).")]
    public float highlightLength = 0.4f;
    [Tooltip("Dunkle Linie direkt darunter (wie ein Wellental). Alpha 0 = aus.")]
    public Color shadowColor = new Color(0.1f, 0.3f, 0.45f, 0.5f);
    [Range(0.1f, 1f), Tooltip("Länge der dunklen Linie im Verhältnis zur hellen.")]
    public float shadowLength = 0.8f;
    [Tooltip("Dunkle Linie ein Stück seitlich versetzt (Pixel).")]
    public int shadowOffsetPixels = 2;

    [Header("Pixel-Look")]
    [Tooltip("Pixel pro Einheit, wie beim Wasser-Verlauf.")]
    public float pixelsPerUnit = 16f;
    [Tooltip("Linien auf das Pixelraster setzen (wirkt sauberer).")]
    public bool snapToPixels = true;

    [Header("Zeichen-Reihenfolge")]
    [Tooltip("Sorting Layer der Linien. Leer = wie das Wasser (Fit To)")]
    public string sortingLayerName = "";
    [Tooltip("Über dem Wasser und den Spiegelbildern (-9), z. B. -7.")]
    public int orderInLayer = -7;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // Eine Linie: heller Strich + Glanzpunkt + dunkle Linie darunter
    class Line
    {
        public SpriteRenderer sr, highlight, shadow;
        public float x, y, age, life, speed, length, depth01; // x/y relativ zur linken oberen Ecke des Wassers
        public bool active;
    }

    Line[] lines;
    Sprite pixel;
    Texture2D tex;
    float left, right, top, bottom;
    float viewLeft, viewRight;   // sichtbarer Teil des Wassers (nur dort gibt es Linien)
    Camera cam;
    bool dirty = true;
    double lastEditorTime;    // für die eigene Zeitmessung im Editor

    // =====================================================================
    // Unity
    // =====================================================================

    // Beim Aktivieren und bei jeder Änderung im Inspector: beim nächsten Bild neu aufbauen
    void OnEnable() => dirty = true;
    void OnValidate() => dirty = true;

    // Beim Deaktivieren alle Linien wegräumen
    void OnDisable() => Clear();

    // Linien altern lassen, treiben, ein- und ausblenden
    void LateUpdate()
    {
        bool editing = !Application.isPlaying;
        if (editing && !previewInEditor) { if (lines != null) Clear(); return; }
        if (dirty || lines == null) Build();

        float dt = Time.deltaTime;
#if UNITY_EDITOR
        if (editing)
        {
            // im Editor eigene Zeit messen und ständig neu zeichnen lassen, damit es flüssig animiert
            double now = UnityEditor.EditorApplication.timeSinceStartup;
            dt = Mathf.Clamp((float)(now - lastEditorTime), 0f, 0.1f);
            lastEditorTime = now;
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif
        UpdateArea();
        foreach (var l in lines)
        {
            l.age += dt;
            float absX = left + l.x;
            if (l.age >= l.life || absX < viewLeft - 1f || absX > viewRight + 1f) Respawn(l);
            if (!l.active) { HideLine(l); continue; }
            l.x += l.speed * dt;

            // 0..1 über das Leben: weich ein, weich aus
            float t = l.age / l.life;
            float fade = Mathf.Sin(t * Mathf.PI);
            // Linie wächst am Anfang und schrumpft am Ende
            float len = Mathf.Max(1f, Mathf.Round(l.length * Mathf.Lerp(0.4f, 1f, fade)));

            float px = 1f / pixelsPerUnit;
            // Position relativ zum Wasser: bewegt sich das Wasser, wandern die Linien mit
            float x = left + l.x, y = top + l.y;
            if (snapToPixels)
            {
                x = Mathf.Round(x / px) * px;
                y = Mathf.Round(y / px) * px;
            }
            float z = transform.position.z;
            float thick = thicknessPixels * px;
            l.sr.enabled = true;
            l.sr.transform.position = new Vector3(x, y, z);
            l.sr.size = new Vector2(len * px, thick);

            Color c = Color.Lerp(color, deepColor, l.depth01);
            c.a *= fade;
            l.sr.color = c;

            // heller Glanzpunkt in der Mitte
            float hLen = Mathf.Max(1f, Mathf.Round(len * highlightLength));
            l.highlight.enabled = highlightColor.a > 0f;
            l.highlight.transform.position = new Vector3(x, y, z);
            l.highlight.size = new Vector2(hLen * px, thick);
            Color h = highlightColor;
            h.a *= fade * Mathf.Lerp(1f, 0.4f, l.depth01);
            l.highlight.color = h;

            // dunkle Linie darunter, leicht versetzt
            float sLen = Mathf.Max(1f, Mathf.Round(len * shadowLength));
            l.shadow.enabled = shadowColor.a > 0f;
            l.shadow.transform.position = new Vector3(x + shadowOffsetPixels * px * Mathf.Sign(l.speed == 0f ? 1f : l.speed), y - thick, z);
            l.shadow.size = new Vector2(sLen * px, thick);
            Color sc = shadowColor;
            sc.a *= fade;
            l.shadow.color = sc;
        }
    }

    // =====================================================================
    // Aufbauen und Aufräumen
    // =====================================================================

    // Pixel-Sprite anlegen und alle Linien verteilt starten
    void Build()
    {
        dirty = false;
        Clear();

        tex = new Texture2D(1, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f, 0, SpriteMeshType.FullRect);
        pixel.hideFlags = HideFlags.DontSave;

        UpdateArea();
        // nur so viele Linien, wie für die Bildschirmbreite gebraucht werden (nicht für den ganzen Teich)
        int count = Mathf.Clamp(Mathf.RoundToInt((viewRight - viewLeft + 2f) / 10f * linesPer10Units), 1, 400);
        lines = new Line[count];
        for (int i = 0; i < count; i++)
        {
            lines[i] = new Line
            {
                shadow = MakeRenderer(orderInLayer),
                sr = MakeRenderer(orderInLayer + 1),
                highlight = MakeRenderer(orderInLayer + 2)
            };
            Respawn(lines[i]);
            lines[i].age = Random.Range(0f, lines[i].life); // nicht alle gleichzeitig starten
        }
    }

    // Ein Pixel-Sprite als unsichtbares Kind anlegen (wird nicht in der Szene gespeichert)
    SpriteRenderer MakeRenderer(int order)
    {
        var go = new GameObject("Wasserlinie");
        go.hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy;
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.drawMode = SpriteDrawMode.Sliced;
        if (!string.IsNullOrEmpty(sortingLayerName)) sr.sortingLayerName = sortingLayerName;
        else if (fitTo) sr.sortingLayerID = fitTo.sortingLayerID;
        sr.sortingOrder = order;
        return sr;
    }

    // Linie unsichtbar machen (z. B. wenn das Wasser gerade nicht im Bild ist)
    void HideLine(Line l)
    {
        l.sr.enabled = l.highlight.enabled = l.shadow.enabled = false;
    }

    // Alle erzeugten Linien und die Textur löschen
    void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            var c = transform.GetChild(i).gameObject;
            if (c.name != "Wasserlinie") continue;
            if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
        }
        if (tex) { if (Application.isPlaying) Destroy(tex); else DestroyImmediate(tex); }
        lines = null;
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Wasserfläche bestimmen (aus Fit To oder eigenen Werten)
    void UpdateArea()
    {
        if (fitTo)
        {
            Bounds b = fitTo.bounds;
            left = b.min.x; right = b.max.x; top = b.max.y; bottom = b.min.y;
        }
        else
        {
            Vector3 p = transform.position;
            left = p.x - width * 0.5f; right = p.x + width * 0.5f; top = p.y; bottom = p.y - depth;
        }
        top -= topMargin;
        if (maxDepth > 0f) bottom = Mathf.Max(bottom, top - maxDepth);

        // sichtbarer Bereich der Kamera (etwas breiter, damit am Rand nichts fehlt)
        if (!cam) cam = Camera.main;
        if (cam && cam.orthographic)
        {
            float halfW = cam.orthographicSize * cam.aspect * 1.15f;
            viewLeft = cam.transform.position.x - halfW;
            viewRight = cam.transform.position.x + halfW;
        }
        else
        {
            viewLeft = left;
            viewRight = right;
        }
    }

    // Linie an neuer, zufälliger Stelle neu starten
    void Respawn(Line l)
    {
        l.age = 0f;
        l.life = Random.Range(lifeTime.x, lifeTime.y);
        l.length = Random.Range(lengthPixels.x, lengthPixels.y + 1);
        float dir = Random.value < 0.5f ? -1f : 1f;
        l.speed = Random.Range(driftSpeed.x, driftSpeed.y) * (driftSpeed.x < 0f ? 1f : dir);
        float from = Mathf.Max(left, viewLeft), to = Mathf.Min(right, viewRight);
        l.active = to > from;
        if (!l.active) { l.life = Random.Range(0.2f, 0.5f); return; } // Wasser nicht im Bild: später nochmal versuchen
        l.x = Random.Range(from, to) - left;
        // Potenz: mehr Linien nahe der Oberfläche
        l.depth01 = Mathf.Pow(Random.value, 1f + surfaceBias);
        l.y = (bottom - top) * l.depth01;
    }

    // =====================================================================
    // Editor-Hilfen
    // =====================================================================

    // Fläche als gelben Rahmen in der Scene zeigen, wenn das Objekt ausgewählt ist
    void OnDrawGizmosSelected()
    {
        UpdateArea();
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(new Vector3((left + right) * 0.5f, (top + bottom) * 0.5f, 0f), new Vector3(right - left, top - bottom, 0f));
    }
}