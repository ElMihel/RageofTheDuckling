using System.Collections.Generic;
using UnityEngine;

// WaterReflection: spiegelt alle Sprites dieses Objekts (und seiner Kinder) an der Wasserlinie.
// Das Spiegelbild bewegt sich live mit.
// Aufbau: auf Bäume, Hügel, Ente, Kröte ... legen. Braucht ein Material mit dem Shader "RageOfTheDuckling/WaterReflection".
// Läuft auch im Editor ohne Play (Haken "Preview In Editor"): Änderungen sieht man sofort.
[ExecuteAlways]
[DefaultExecutionOrder(200)] // nach Kamera und Parallax
public class WaterReflection : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Spiegelbild auch ohne Play im Editor zeigen, zum Einstellen.")]
    public bool previewInEditor = true;
    [Tooltip("An: Das Wasser unter dem Objekt wird automatisch gefunden (Oberkante der WaterZone). Ideal für Prefabs wie Seerosen.\n" +
             "Bei Figuren (Lock To Water aus, z. B. die Ente) wird LAUFEND das Wasser unter ihr gesucht –\n" +
             "so stimmt die Spiegelung bei jedem Wasser, egal wie hoch es liegt.\n" +
             "Aus: Water Line bzw. Find Water Line By Name benutzen.")]
    public bool useWaterBelow = false;
    [Tooltip("So weit über/unter dem Objekt wird nach Wasser gesucht (Einheiten).")]
    public float waterSearchRange = 4f;
    [Tooltip("Leeres Objekt genau an der Wasser-Oberkante (am besten Kind des Wassers, damit es mitwandert).")]
    public Transform waterLine;
    [Tooltip("Spiegelfläche hoch/runter verschieben (Einheiten, negativ = tiefer). Damit kannst du das Spiegelbild genau unter das Objekt rücken.")]
    public float waterYOffset = 0f;
    [Tooltip("Ist Water Line leer (z. B. im Prefab), wird beim Start ein Objekt mit diesem Namen gesucht, z. B. 'WaterLineFront'.")]
    public string findWaterLineByName = "";
    [Tooltip("Material mit dem Shader 'RageOfTheDuckling/WaterReflection'.")]
    public Material reflectionMaterial;
    [Tooltip("An: Spiegelbild klebt in der Höhe fest am Wasser (für Hintergrund: Bäume, Hügel, Wolken).\nAus: Spiegelbild folgt live der Höhe des Originals (für Figuren, die springen).")]
    public bool lockToWater = true;

    [Header("Aussehen")]
    [Tooltip("Färbung des Spiegelbilds. Alpha = wie deutlich es zu sehen ist.")]
    public Color tint = new Color(0.6f, 0.8f, 0.9f, 0.55f);
    [Tooltip("Wie stark die Wellen das Bild verschieben (in Bild-Pixeln).")]
    public float waveStrength = 3f;
    [Tooltip("Wie dicht die Wellen liegen.")]
    public float waveDensity = 18f;
    [Tooltip("Wie schnell die Wellen laufen.")]
    public float waveSpeed = 2f;
    [Tooltip("Nach so vielen Einheiten unter der Wasserlinie ist das Spiegelbild ganz verschwunden.")]
    public float fadeLength = 3f;
    [Tooltip("Ist das Original höher als das über dem Wasser, wird sein Spiegelbild ausgeblendet (0 = aus).\n" +
             "Für die Ente: Steht sie weit oben am Ufer, taucht kein Spiegelbild tief unten im Wasser auf. Nur bei Lock To Water = aus.")]
    public float hideAboveHeight = 0f;
    [Tooltip("Über so viele Einheiten wird das Spiegelbild weich ausgeblendet.")]
    public float hideFade = 1f;
    [Range(0.3f, 1f), Tooltip("Spiegelbild etwas flacher als das Original (wirkt natürlicher).")]
    public float squash = 0.85f;
    [Range(0f, 1f), Tooltip("Wie stark das Spiegelbild seitlich dem Original folgt.\n" +
             "1 = genau unter dem Original (normal)\n" +
             "0 = bleibt fest an seiner Stelle im Wasser (gut für Wolken mit Parallax, die sonst mit dem Bildschirm mitlaufen)\n" +
             "dazwischen = wandert langsamer mit")]
    public float followX = 1f;
    [Range(0f, 1f), Tooltip("Wie weit unter der Wasserlinie das Spiegelbild liegt. 1 = echt (so tief wie das Original darüber ist), 0.3 = viel näher an der Wasserlinie.")]
    public float distanceScale = 1f;

    [Tooltip("NUR für Objekte aus mehreren Teilen, die auf dem Wasser liegen (z. B. Seerose mit Blüte davor): alle Teile bewegen sich im Spiegelbild gemeinsam.\n" +
             "Bei der Ente und bei Figuren, die schwimmen oder springen, AUS lassen.")]
    public bool groupMirror = false;
    [Tooltip("Spiegelbild hebt und senkt sich mit den Wellen (WaterRipple) an dieser Stelle.")]
    public bool followWaves = true;

    [Header("Reihenfolge")]
    [Tooltip("Order in Layer der Spiegelbilder: über dem Wasser, unter dem Boden.")]
    public int reflectionOrder = -9;
    [Tooltip("Auch Sprites in Kind-Objekten spiegeln (z. B. alle Bäume einer Gruppe).")]
    public bool includeChildren = true;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // Ein Original-Sprite und seine Spiegel-Kopie (mit der Ausgangslage, für Lock To Water / Follow X)
    class Pair { public SpriteRenderer source; public SpriteRenderer copy; public float startOffset; public float startX; }
    readonly List<Pair> pairs = new List<Pair>();
    MaterialPropertyBlock block;
    WaterZone autoZone;       // automatisch gefundenes Wasser (Use Water Below)
    bool dirty = true;        // beim nächsten Bild neu aufbauen
    bool warned;              // Warnung nur einmal ausgeben
    int bgCheckFrame = -1;    // IsBackground nur einmal prüfen (im Spiel)
    bool bgCached;

    static readonly int TintId = Shader.PropertyToID("_Tint");
    static readonly int AmpId = Shader.PropertyToID("_WaveAmp");
    static readonly int FreqId = Shader.PropertyToID("_WaveFreq");
    static readonly int SpeedId = Shader.PropertyToID("_WaveSpeed");
    static readonly int WaterId = Shader.PropertyToID("_WaterY");
    static readonly int FadeId = Shader.PropertyToID("_FadeLength");
    static readonly int CutId = Shader.PropertyToID("_CutY");

    // =====================================================================
    // Unity
    // =====================================================================

    // Beim Aktivieren und bei jeder Änderung im Inspector: neu aufbauen (und ggf. wieder warnen)
    void OnEnable() { dirty = true; warned = false; }
    void OnValidate() { dirty = true; warned = false; }

    // Beim Deaktivieren oder Löschen die Spiegelbilder mit aufräumen
    void OnDisable() => Clear();

    // Nach allen Bewegungen: jede Kopie an das aktuelle Original anpassen und spiegeln
    void LateUpdate()
    {
        bool editing = !Application.isPlaying;
        if (editing && !previewInEditor) { if (pairs.Count > 0) Clear(); return; }

        // im Editor: neu bauen, wenn Sprites dazugekommen oder weggefallen sind (z. B. Random Tiles neu erzeugt)
        if (editing && !dirty && Sources().Length != pairs.Count) dirty = true;
        if (editing && useWaterBelow) autoZone = FindWaterBelow(); // im Editor verschoben? Wasser neu suchen
        // Figur bewegt sich (z. B. Ente): immer das Wasser unter ihr nehmen
        if (!editing && useWaterBelow && !lockToWater) autoZone = FindWaterBelow();
        if (dirty) Build();
        if (!HasWater)
        {
            foreach (var p in pairs) if (p.copy) p.copy.enabled = false; // gerade kein Wasser unter ihr: kein Spiegelbild
            return;
        }

        float w = WaterY();
        for (int i = pairs.Count - 1; i >= 0; i--)
        {
            var p = pairs[i];
            if (p.source == null)
            {
                // Original wurde gelöscht (z. B. Kröte besiegt)
                if (p.copy) DestroySafe(p.copy.gameObject);
                pairs.RemoveAt(i);
                continue;
            }
            if (editing)
            {
                // im Editor: Ausgangslage immer frisch, damit Verschieben sofort passt
                p.startOffset = p.source.transform.position.y - w;
                p.startX = p.source.transform.position.x;
            }
            // als Gruppe: alle Teile mit derselben Welle (sonst wippen Blüte und Blatt unterschiedlich)
            float waveX = groupMirror ? transform.position.x : p.source.transform.position.x;
            // Hintergrund (auf einer Parallax-Ebene): reagiert nicht auf Spritzer im Vordergrund-Wasser
            float wave = !followWaves || IsBackground ? 0f : autoZone ? autoZone.WaveAt(waveX) : WaveAt(waveX, w);
            UpdateCopy(p, w + wave);
        }
    }

    // =====================================================================
    // Aufbauen und Aufräumen
    // =====================================================================

    // Wasserlinie finden und für jedes Sprite eine Spiegel-Kopie anlegen
    void Build()
    {
        dirty = false;
        Clear();
        if (block == null) block = new MaterialPropertyBlock();

        autoZone = useWaterBelow ? FindWaterBelow() : null;
        if (!autoZone && !waterLine && !string.IsNullOrEmpty(findWaterLineByName))
        {
            var found = GameObject.Find(findWaterLineByName);
            if (found) waterLine = found.transform;
        }
        bool waitForWater = useWaterBelow && !lockToWater && Application.isPlaying; // Wasser kommt evtl. erst später unter die Figur
        if ((!HasWater && !waitForWater) || !reflectionMaterial)
        {
            if (!warned)
            {
                warned = true;
                Debug.LogWarning(!HasWater
                    ? $"{name}: Keine Wasserlinie (Water Line leer und '{findWaterLineByName}' nicht gefunden) – Spiegelung aus."
                    : $"{name}: Kein Reflection Material eingetragen – Spiegelung aus.", this);
            }
            return;
        }

        bool editing = !Application.isPlaying;
        foreach (var src in Sources())
        {
            var go = new GameObject(src.name + " (Spiegelbild)");
            if (editing) go.hideFlags = HideFlags.DontSave | HideFlags.HideInHierarchy; // im Editor nicht in der Szene speichern
            go.layer = src.gameObject.layer; // Spiegelbild auf demselben Layer wie das Original
            var copy = go.AddComponent<SpriteRenderer>();
            copy.sharedMaterial = reflectionMaterial;
            copy.sortingLayerID = src.sortingLayerID;
            copy.sortingOrder = reflectionOrder;
            float wy = HasWater ? WaterY() : 0f;
            pairs.Add(new Pair { source = src, copy = copy, startOffset = src.transform.position.y - wy, startX = src.transform.position.x });
        }
    }

    // Alle Spiegel-Kopien löschen
    void Clear()
    {
        foreach (var p in pairs)
            if (p.copy) DestroySafe(p.copy.gameObject);
        pairs.Clear();
    }

    // =====================================================================
    // Spiegeln
    // =====================================================================

    // Bild, Farbe und Größe übernehmen, an der Wasserlinie spiegeln, Shader-Werte setzen
    void UpdateCopy(Pair p, float w)
    {
        var src = p.source;
        var copy = p.copy;
        copy.enabled = src.enabled && src.gameObject.activeInHierarchy && src.sprite != null;
        if (!copy.enabled) return;

        copy.sprite = src.sprite;
        // gekachelte Sprites (z. B. Boden mit Draw Mode Tiled) richtig übernehmen
        if (copy.drawMode != src.drawMode) copy.drawMode = src.drawMode;
        if (src.drawMode != SpriteDrawMode.Simple)
        {
            copy.tileMode = src.tileMode;
            copy.size = src.size;
        }
        copy.flipX = src.flipX;
        copy.flipY = src.flipY;
        copy.color = src.color;

        Transform t = src.transform;
        Vector3 pos = t.position;
        Vector3 s = t.lossyScale;
        float height = lockToWater ? p.startOffset : pos.y - w; // Abstand des Originals über dem Wasser
        // Distance Scale nur, wenn das Original über Wasser ist. Steckt es im Wasser (Schwimmen),
        // wird genau gespiegelt, damit das Spiegelbild direkt an der Wasserlinie beginnt.
        float h = height > 0f ? height * distanceScale : height;
        if (groupMirror && !lockToWater)
        {
            // als Ganzes spiegeln: Distance Scale nur auf das Haupt-Objekt, die Teile behalten ihren Abstand zueinander
            float rootH = transform.position.y - w;
            h = (rootH > 0f ? rootH * distanceScale : rootH) + (pos.y - transform.position.y);
        }
        float copyY = w - h * squash;
        float copyX = Mathf.Lerp(p.startX, pos.x, followX); // 0 = fest im Wasser, 1 = unter dem Original
        copy.transform.position = new Vector3(copyX, copyY, pos.z);
        copy.transform.rotation = Quaternion.Euler(0f, 0f, -t.eulerAngles.z);
        copy.transform.localScale = new Vector3(s.x, -s.y * squash, s.z);

        // Teile, die beim Original unter Wasser liegen (z. B. Beine beim Schwimmen), nicht spiegeln
        float cutY = lockToWater ? 100000f : copyY - (w - pos.y) * squash;

        copy.GetPropertyBlock(block);
        Color c = tint;
        if (hideAboveHeight > 0f && !lockToWater)
            c.a *= 1f - Mathf.Clamp01((height - hideAboveHeight) / Mathf.Max(0.01f, hideFade));
        block.SetColor(TintId, c);
        block.SetFloat(AmpId, waveStrength);
        block.SetFloat(FreqId, waveDensity);
        block.SetFloat(SpeedId, waveSpeed);
        block.SetFloat(WaterId, w);
        block.SetFloat(FadeId, fadeLength);
        block.SetFloat(CutId, cutY);
        copy.SetPropertyBlock(block);
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Gibt es gerade ein Wasser zum Spiegeln?
    bool HasWater => autoZone || waterLine;

    // Höhe der Spiegelfläche (Wasser-Oberkante + Water Y Offset)
    float WaterY() => (autoZone ? autoZone.SurfaceY : waterLine.position.y) + waterYOffset;

    // Nächstes Wasser unter (oder knapp über) dem Objekt suchen
    WaterZone FindWaterBelow()
    {
        Vector3 p = transform.position;
        var zones = Application.isPlaying
            ? WaterZone.All.ToArray()
            : FindObjectsByType<WaterZone>(FindObjectsSortMode.None);
        WaterZone best = null;
        float bestDist = float.MaxValue;
        foreach (var z in zones)
        {
            if (!z || !z.ContainsX(p.x)) continue;
            // Wasser UNTER dem Objekt bevorzugen (oder ganz knapp darüber, z. B. beim Schwimmen):
            // so nimmt die springende Ente nicht ein höher liegendes Wasser daneben
            float above = z.SurfaceY - p.y;
            if (above > 1f) continue;
            float d = Mathf.Abs(above);
            if (d > waterSearchRange || d >= bestDist) continue;
            best = z;
            bestDist = d;
        }
        return best;
    }

    // Wellenhöhe an Stelle x im Wasser, zu dem diese Wasserlinie gehört (0, wenn dort keine Wellen sind)
    static float WaveAt(float x, float waterY)
    {
        foreach (var zone in WaterZone.All)
            if (zone.ContainsX(x) && Mathf.Abs(zone.SurfaceY - waterY) < 1f)
                return zone.WaveAt(x);
        return 0f;
    }

    // Liegt das Objekt (oder seine Wasserlinie) auf einer Parallax-Ebene? Dann ist es Hintergrund
    bool IsBackground
    {
        get
        {
            if (bgCheckFrame >= 0 && Application.isPlaying) return bgCached;
            bgCheckFrame = Time.frameCount;
            bgCached = GetComponentInParent<Parallax>() != null || (waterLine && waterLine.GetComponentInParent<Parallax>() != null);
            return bgCached;
        }
    }

    // Die Sprites, die gespiegelt werden (eigene, oder auch die der Kinder)
    SpriteRenderer[] Sources()
        => includeChildren ? GetComponentsInChildren<SpriteRenderer>(true) : GetComponents<SpriteRenderer>();

    // Im Spiel normal löschen, im Editor sofort
    static void DestroySafe(Object o)
    {
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }
}