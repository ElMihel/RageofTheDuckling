using System.Collections.Generic;
using UnityEngine;

// AmbientDragonflies: Deko-Libellen (keine Gegner!). Ab und zu fliegt eine Libelle über das Wasser, bleibt kurz
// flatternd in der Luft stehen, schießt ruckartig ein Stück weiter … und verschwindet irgendwann aus dem Bild.
// Sie erscheinen nur, wenn gerade Wasser im Bild ist.
// Aufbau: leeres Objekt "Deko-Libellen" in die Szene, dieses Skript drauf, die Flügelbilder bei "Frames" reinziehen.
// Läuft NACH Kamera und Parallax (sonst hängen sie beim Laufen/Springen hinterher).
[DefaultExecutionOrder(9000)]
public class AmbientDragonflies : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Bilder")]
    [Tooltip("Flügelschlag-Bilder (Libelle schaut nach LINKS)")]
    public Sprite[] frames;
    [Tooltip("Bilder pro Sekunde – Libellen flattern sehr schnell")]
    public float flapFps = 24f;

    [Header("Farben")]
    [Tooltip("Zufällige Farben. Damit die Farben schön werden: beim Bild 'Read/Write' anhaken (Import-Einstellungen) –\n" +
             "dann wird der Farbton umgefärbt und die Schattierung bleibt. Sonst wird nur eingefärbt (wirkt dunkler).")]
    public Color[] colors =
    {
        new Color(1f, 0.45f, 0.15f),   // orange
        new Color(0.2f, 0.6f, 1f),     // blau
        new Color(0.3f, 0.85f, 0.35f), // grün
        new Color(0.85f, 0.25f, 0.3f), // rot
        new Color(0.7f, 0.4f, 1f),     // lila
    };

    [Header("Aussehen")]
    [Tooltip("Länge einer Libelle: X = weit weg (klein), Y = ganz nah (groß)")]
    public Vector2 size = new Vector2(0.2f, 0.55f);
    [Range(0f, 1f), Tooltip("Weit entfernte Libellen werden etwas blasser/bläulicher eingefärbt (wirken wie im Dunst). 0 = aus")]
    public float farFade = 0.35f;
    [Tooltip("Farbe des 'Dunstes' für weit entfernte Libellen (meist Himmelfarbe)")]
    public Color hazeColor = new Color(0.75f, 0.9f, 1f);
    public string sortingLayer = "Default";
    [Tooltip("Reihenfolge: höher als das hintere Deko-Wasser, aber NIEDRIGER als das Spiel-Wasser vorne und Ente/Gegner.\n" +
             "Nahe Libellen bekommen bis zu +5 dazu. Wirkt live.")]
    public int orderInLayer = 15;

    [Header("Wo")]
    [Tooltip("Einfach das Wasser-Objekt (oder mehrere) hier reinziehen – egal ob Sprite, Tilemap oder Collider.\n" +
             "Die Libellen fliegen dann über dessen Oberkante (Höhe: 'Height Above Water').\n" +
             "Leer = automatisch über jedem Wasser mit WaterZone.")]
    public Transform[] waterObjects;
    [Tooltip("Bei 'Water Objects': über der GANZEN Wasserfläche fliegen (auch vorne/unten im Bild), nicht nur an der hinteren Uferlinie.\n" +
             "Nahe Libellen fliegen dann weiter unten (vorne), ferne weiter oben (hinten am Ufer).")]
    public bool wholeWaterSurface = true;
    [Tooltip("So viel Abstand zum unteren Rand der Wasserfläche halten (Einheiten)")]
    public float bottomMargin = 0.4f;

    [Header("Wann")]
    [Tooltip("Durchschnittliche Zeit, bis eine Libelle wiederkommt (Sekunden, von / bis). Wird durch 'Max At Once' geteilt.")]
    public Vector2 interval = new Vector2(5f, 12f);
    [Tooltip("Höchstens so viele gleichzeitig")]
    public int maxAtOnce = 2;

    [Header("Flug")]
    [Tooltip("Höhe über der Wasseroberfläche (von / bis)")]
    public Vector2 heightAboveWater = new Vector2(0.3f, 1.6f);
    [Tooltip("So oft bleibt sie stehen, bevor sie wegfliegt (von / bis)")]
    public Vector2Int stops = new Vector2Int(2, 5);
    [Tooltip("Wie lange sie jeweils flatternd stehen bleibt (Sekunden, von / bis)")]
    public Vector2 hoverTime = new Vector2(0.4f, 1.6f);
    [Tooltip("Wie weit ein Ruck geht (Einheiten, von / bis)")]
    public Vector2 dartDistance = new Vector2(1f, 3f);
    [Tooltip("Wie lange ein Ruck dauert (Sekunden) – kurz = zackig")]
    public float dartTime = 0.18f;
    [Tooltip("Leichtes Zittern beim Stehen in der Luft (Einheiten)")]
    public float hoverJitter = 0.04f;

    [Header("Organisch")]
    [Tooltip("Wie stark ein Ruck im Bogen statt gerade fliegt (0 = gerade)")]
    [Range(0f, 1f)] public float curve = 0.35f;
    [Tooltip("Schießt beim Ruck ein kleines Stück übers Ziel hinaus und pendelt zurück (0 = nie)")]
    [Range(0f, 0.5f)] public float overshoot = 0.15f;
    [Tooltip("Kippt den Körper beim Fliegen leicht in Flugrichtung (Grad)")]
    public float tilt = 15f;
    [Tooltip("Langsames Treiben beim Stehen in der Luft (Einheiten)")]
    public float hoverDrift = 0.12f;
    [Range(0f, 1f), Tooltip("Chance auf einen winzigen Mini-Hüpfer beim Stehen (wie echte Libellen, die sich kurz neu ausrichten)")]
    public float microHopChance = 0.5f;

    [Header("Spiegelbild im Wasser")]
    [Tooltip("Jede Deko-Libelle bekommt ein Spiegelbild im Wasser unter ihr")]
    public bool reflectInWater = false;
    [Tooltip("Material mit dem Shader 'RageOfTheDuckling/WaterReflection' (dasselbe wie bei der Ente)")]
    public Material reflectionMaterial;
    [Tooltip("Färbung des Spiegelbilds. Alpha = wie deutlich")]
    public Color reflectionTint = new Color(0.6f, 0.8f, 0.9f, 0.45f);
    [Tooltip("Fliegt sie höher als das über dem Wasser, wird ihr Spiegelbild ausgeblendet")]
    public float reflectionMaxHeight = 3f;
    [Range(0.2f, 1f), Tooltip("1 = echt gespiegelt, kleiner = Spiegelbild näher an der Wasserlinie")]
    public float reflectionDistance = 1f;
    [Tooltip("Order in Layer der Spiegelbilder (über dem Wasser, unter dem Boden)")]
    public int reflectionOrder = -9;
    [Tooltip("So weit unter der Libelle wird nach Wasser gesucht")]
    public float reflectionSearchRange = 6f;

    [Header("Test-Anzeige (nur lesen)")]
    [Tooltip("Zeigt im Play Mode, was gerade passiert – z. B. warum keine Libelle kommt")]
    public string status = "-";

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // Eine Libelle und ihr Flugzustand
    class Fly
    {
        public Transform t;
        public SpriteRenderer sr;
        public Sprite[] frames;
        public float minX, maxX, minY, maxY; // Flugbereich
        public Vector2 from, to, control, lastPos;
        public float angle;
        public float depth;          // 0 = weit weg, 1 = ganz nah
        public float Near => Mathf.Lerp(0.45f, 1f, depth); // weiter weg = kleinere Bewegungen
        public Transform anchor;     // Wasser-Objekt
        public Vector2 anchorStart;  // wo es beim Start war
        public Vector2 AnchorShift => anchor ? (Vector2)anchor.position - anchorStart : Vector2.zero;
        public bool microHop;
        public float timer, duration, frameTime, seed;
        public bool darting, leaving;
        public int stopsLeft;
    }

    readonly List<Fly> flies = new List<Fly>();
    readonly Dictionary<int, Sprite[]> recolored = new Dictionary<int, Sprite[]>();
    Camera cam;
    float spawnTimer;

    // =====================================================================
    // Unity
    // =====================================================================

    // Kamera holen, erste Libelle nach kurzer Wartezeit
    void Start()
    {
        cam = FindCam();
        spawnTimer = Random.Range(1f, interval.x);
    }

    // Jedes Bild: ab und zu eine neue Libelle losschicken, alle bewegen, weggeflogene löschen
    void LateUpdate()
    {
        if (!cam) { cam = FindCam(); if (!cam) { status = "Keine Kamera gefunden"; return; } }
        if (frames == null || frames.Length == 0) { status = "Keine Frames eingetragen"; return; }

        spawnTimer -= Time.deltaTime;
        if (spawnTimer <= 0f)
        {
            if (flies.Count < maxAtOnce) TrySpawn();
            // mehr gleichzeitig erlaubt = entsprechend öfter eine neue
            spawnTimer = Random.Range(interval.x, interval.y) / Mathf.Max(1, maxAtOnce);
        }

        for (int i = flies.Count - 1; i >= 0; i--)
        {
            var f = flies[i];
            if (!f.t) { flies.RemoveAt(i); continue; }
            UpdateFly(f);
            if (f.leaving && !f.darting && f.timer <= 0f)
            {
                Destroy(f.t.gameObject);
                flies.RemoveAt(i);
            }
        }
    }

    // =====================================================================
    // Fliegen
    // =====================================================================

    // Eine Libelle bewegen: Ruck im Bogen oder flatternd stehen (mit Zittern und Treiben), Körper leicht kippen
    void UpdateFly(Fly f)
    {
        // Sortierung live (Order In Layer im Inspector wirkt sofort, auch auf schon fliegende)
        f.sr.sortingLayerName = sortingLayer;
        f.sr.sortingOrder = orderInLayer + Mathf.RoundToInt(f.depth * 5f);

        f.frameTime += Time.deltaTime * flapFps;
        f.sr.sprite = f.frames[(int)f.frameTime % f.frames.Length];
        f.timer -= Time.deltaTime;

        // Treiben + Zittern gelten immer (auch während des Rucks ein bisschen) – so wirkt nichts mechanisch
        float tt = Time.time * 9f + f.seed;
        Vector2 jitter = new Vector2(Mathf.PerlinNoise(tt, f.seed) - 0.5f, Mathf.PerlinNoise(f.seed, tt) - 0.5f) * 2f * hoverJitter * f.Near;
        float ds = Time.time * 0.7f + f.seed;
        Vector2 drift = (new Vector2(Mathf.PerlinNoise(ds, 3.1f) - 0.5f, Mathf.PerlinNoise(7.7f, ds) - 0.5f) * 2f * hoverDrift
                      + Vector2.up * Mathf.Sin(Time.time * 2.3f + f.seed) * hoverDrift * 0.5f) * f.Near;

        Vector2 pos;
        if (f.darting)
        {
            // Ruck im Bogen: sehr schnell los, weich abbremsen, minimal übers Ziel hinaus
            float k = 1f - Mathf.Clamp01(f.timer / f.duration);
            float e = EaseOutBack(k, overshoot * 10f);
            float u = Mathf.Clamp01(k * 1.15f); // Bogen ist etwas früher fertig als das Ausrollen
            Vector2 onCurve = (1 - u) * (1 - u) * f.from + 2 * (1 - u) * u * f.control + u * u * f.to; // Bezier
            pos = Vector2.LerpUnclamped(f.from, f.to, e) + (onCurve - Vector2.Lerp(f.from, f.to, u));
            pos += drift * k + jitter * 0.5f;
            if (f.timer <= 0f) { f.darting = false; NextAction(f); }
        }
        else
        {
            pos = f.to + drift + jitter;
            if (f.timer <= 0f && !f.leaving) StartDart(f);
        }

        // Körper leicht in Flugrichtung kippen (Bild schaut nach links)
        Vector2 vel = Time.deltaTime > 0f ? (pos - f.lastPos) / Time.deltaTime : Vector2.zero;
        float facing = f.sr.flipX ? 1f : -1f;
        float target = Mathf.Clamp(vel.y * 6f, -tilt, tilt) * facing;
        f.angle = Mathf.Lerp(f.angle, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
        f.t.rotation = Quaternion.Euler(0f, 0f, f.angle);
        f.lastPos = pos;
        Vector2 world = pos + f.AnchorShift; // mit dem Wasser mitwandern (z. B. Parallax beim Springen)
        f.t.position = new Vector3(world.x, world.y, transform.position.z);
    }

    // Nahe Libellen fliegen tiefer (näher am Bildrand unten), ferne etwas höher – wie bei echter Perspektive
    static float DepthHeight(float minY, float maxY, float depth)
    {
        float center = Mathf.Lerp(maxY, minY, depth);
        float spread = (maxY - minY) * 0.15f;
        return Mathf.Clamp(center + Random.Range(-spread, spread), minY, maxY);
    }

    // schnell los, weich aus, leicht übers Ziel hinaus (s = wie weit)
    static float EaseOutBack(float k, float s)
    {
        k -= 1f;
        return k * k * ((s + 1f) * k + s) + 1f;
    }

    // Nach einem Ruck: eine Weile stehen bleiben (nach einem Mini-Hüpfer kürzer)
    void NextAction(Fly f)
    {
        if (f.leaving) { f.timer = 0f; return; }
        // nach einem Mini-Hüpfer kürzer stehen bleiben
        f.timer = f.microHop ? Random.Range(0.15f, 0.5f) : Random.Range(hoverTime.x, hoverTime.y);
        f.microHop = false;
    }

    // Nächsten Ruck starten: Mini-Hüpfer, normaler Ruck im Bild oder (am Ende) raus aus dem Bild
    void StartDart(Fly f)
    {
        f.from = f.lastPos; // im "Wasser-Raum" rechnen

        // ab und zu nur ein winziger Hüpfer zur Seite/hoch/runter (zählt nicht als Stopp)
        if (f.stopsLeft > 1 && Random.value < microHopChance * 0.5f)
        {
            f.microHop = true;
            Vector2 hop = Random.insideUnitCircle * Random.Range(0.15f, 0.45f);
            f.to = new Vector2(Mathf.Clamp(f.from.x + hop.x, f.minX, f.maxX), Mathf.Clamp(f.from.y + hop.y, f.minY, f.maxY));
            f.control = (f.from + f.to) * 0.5f;
            f.duration = dartTime * 0.6f;
            f.timer = f.duration;
            f.darting = true;
            return;
        }
        f.stopsLeft--;
        float halfW = cam.orthographicSize * cam.aspect;
        float camX = cam.transform.position.x - f.AnchorShift.x; // Kamera in "Wasser-Raum"

        Vector2 target;
        if (f.stopsLeft <= 0)
        {
            // raus aus dem Bild
            float side = Random.value < 0.5f ? -1f : 1f;
            target = new Vector2(camX + side * (halfW + 2f), Mathf.Clamp(f.from.y + Random.Range(-0.3f, 0.3f), f.minY, f.maxY));
            f.leaving = true;
            f.duration = dartTime * 3f;
        }
        else
        {
            float dist = Random.Range(dartDistance.x, dartDistance.y) * f.Near;
            float dir = Random.value < 0.5f ? -1f : 1f;
            float x = f.from.x + dir * dist;
            // im Bild und über dem Wasser bleiben
            x = Mathf.Clamp(x, camX - halfW + 0.5f, camX + halfW - 0.5f);
            x = Mathf.Clamp(x, f.minX, f.maxX);
            float camBottom = cam.transform.position.y - f.AnchorShift.y - cam.orthographicSize + 0.6f;
            float y = DepthHeight(Mathf.Max(f.minY, camBottom), f.maxY, f.depth); // nicht unten aus dem Bild
            target = new Vector2(x, y);
            f.duration = dartTime * Random.Range(0.8f, 1.3f);
        }
        f.to = target;
        // Kontrollpunkt seitlich versetzt = Bogen
        Vector2 d = target - f.from;
        Vector2 perp = new Vector2(-d.y, d.x).normalized;
        f.control = (f.from + target) * 0.5f + perp * d.magnitude * curve * Random.Range(-1f, 1f);
        f.timer = f.duration;
        f.darting = true;
        if (Mathf.Abs(target.x - f.from.x) > 0.05f) f.sr.flipX = target.x > f.from.x; // Bild schaut nach links
    }

    // =====================================================================
    // Libellen losschicken
    // =====================================================================

    // Flugbereich über einem Wasser im Bild suchen und von links oder rechts eine neue Libelle reinfliegen lassen
    void TrySpawn()
    {
        float halfW = cam.orthographicSize * cam.aspect;
        float halfH = cam.orthographicSize;
        Vector2 c = cam.transform.position;

        // Flugbereich im Bild suchen: eigene Bereiche oder Wasser (WaterZone)
        var regions = new List<Vector4>(); // minX, maxX, minY, maxY
        var anchors = new List<Transform>(); // Objekt, an dem die Libelle "klebt" (bewegt sich das Wasser per Parallax mit, fliegt sie mit)
        string why = "";
        if (waterObjects != null && waterObjects.Length > 0)
        {
            foreach (var t in waterObjects)
            {
                if (!t || !GetBounds(t, out var b)) { if (t) why += $" {t.name}: hat weder Collider noch Bild;"; continue; }
                if (b.max.x < c.x - halfW || b.min.x > c.x + halfW)
                {
                    why += $" {t.name}: x={b.min.x:0.0}..{b.max.x:0.0}, Bild x={c.x - halfW:0.0}..{c.x + halfW:0.0};";
                    continue;
                }
                float top = b.max.y;
                float low = wholeWaterSurface ? b.min.y + bottomMargin : top + heightAboveWater.x;
                // nicht ins Spiel-Wasser vorne (WaterZone) fliegen: immer über dessen Oberfläche bleiben
                foreach (var wz in WaterZone.All)
                {
                    if (!wz || !wz.GetComponentInChildren<Collider2D>()) continue;
                    var zb = wz.GetComponentInChildren<Collider2D>().bounds;
                    if (zb.max.x < b.min.x || zb.min.x > b.max.x) continue;
                    if (wz.SurfaceY < top) low = Mathf.Max(low, wz.SurfaceY + bottomMargin);
                }
                regions.Add(new Vector4(b.min.x, b.max.x, Mathf.Min(low, top + heightAboveWater.x), top + heightAboveWater.y));
                anchors.Add(t);
            }
        }
        else
        {
            foreach (var w in WaterZone.All)
            {
                if (!w) continue;
                var a = w.GetComponentInChildren<Collider2D>();
                if (!a) { why += $" {w.name}: kein Collider;"; continue; }
                var b = a.bounds;
                if (b.max.x < c.x - halfW || b.min.x > c.x + halfW)
                {
                    why += $" {w.name}: x={b.min.x:0.0}..{b.max.x:0.0}, Bild x={c.x - halfW:0.0}..{c.x + halfW:0.0};";
                    continue;
                }
                float sy = w.SurfaceY;
                if (sy < c.y - halfH - 2f || sy > c.y + halfH + 2f) { why += $" {w.name}: Oberfläche nicht im Bild;"; continue; }
                regions.Add(new Vector4(b.min.x, b.max.x, sy + heightAboveWater.x, sy + heightAboveWater.y));
                anchors.Add(w.transform);
            }
        }
        if (regions.Count == 0)
        {
            status = "Kein Flugbereich im Bild –" + (why == "" ? " keine WaterZone / Flight Areas gefunden" : why);
            return;
        }
        int ri = Random.Range(0, regions.Count);
        var r = regions[ri];
        var anchor = anchors[ri];
        float minX = Mathf.Max(r.x + 0.3f, c.x - halfW + 0.5f);
        float maxX = Mathf.Min(r.y - 0.3f, c.x + halfW - 0.5f);
        if (maxX <= minX) { status = "Flugbereich zu schmal im Bild"; return; }

        // von links oder rechts reinfliegen, Ziel im sichtbaren Teil des Bereichs
        float side = Random.value < 0.5f ? -1f : 1f;
        float depth = Random.value;
        r.z = Mathf.Min(Mathf.Max(r.z, c.y - halfH + 0.6f), r.w); // nicht unten aus dem Bild
        float y = DepthHeight(r.z, r.w, depth);
        Vector2 start = new Vector2(c.x + side * (halfW + 1f), y + Random.Range(-0.3f, 0.5f));
        Vector2 first = new Vector2(Random.Range(minX, maxX), y);

        var go = new GameObject("Deko-Libelle");
        go.transform.SetParent(transform, true);
        var sr = go.AddComponent<SpriteRenderer>();
        int colorIndex = colors.Length > 0 ? Random.Range(0, colors.Length) : -1;
        var fr = GetFrames(colorIndex, out bool recoloredOk);
        sr.sprite = fr[0];
        sr.color = colorIndex >= 0 && !recoloredOk ? colors[colorIndex] : Color.white;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = orderInLayer + Mathf.RoundToInt(depth * 5f); // nahe vor fernen
        float spriteW = sr.sprite.bounds.size.x;
        go.transform.localScale = Vector3.one * (spriteW > 0f ? Mathf.Lerp(size.x, size.y, depth) / spriteW : 1f);
        // weit weg = etwas im Dunst
        sr.color = Color.Lerp(sr.color, new Color(hazeColor.r, hazeColor.g, hazeColor.b, sr.color.a), farFade * (1f - depth));
        go.transform.position = start;
        if (reflectInWater && reflectionMaterial) AddReflection(go);

        var f = new Fly
        {
            t = go.transform,
            sr = sr,
            frames = fr,
            minX = r.x + 0.3f,
            maxX = r.y - 0.3f,
            minY = r.z,
            maxY = r.w,
            depth = depth,
            anchor = anchor,
            anchorStart = anchor ? (Vector2)anchor.position : Vector2.zero,
            from = start,
            to = first,
            darting = true,
            control = (start + first) * 0.5f + Vector2.up * Random.Range(-0.6f, 0.6f),
            lastPos = start,
            duration = dartTime * 4f,
            timer = dartTime * 4f, // erster Anflug etwas länger
            seed = Random.Range(0f, 100f),
            stopsLeft = Random.Range(stops.x, stops.y + 1),
            frameTime = Random.Range(0f, 10f),
        };
        sr.flipX = first.x > start.x;
        flies.Add(f);
        status = $"Libelle gestartet bei {first} ({(recoloredOk ? "umgefärbt" : "nur eingefärbt – Read/Write fehlt?")})";
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Die Kamera, die der Ente folgt (zuverlässiger als Camera.main, falls es mehrere Kameras gibt)
    static Camera FindCam()
    {
        var follow = FindFirstObjectByType<CameraFollow>();
        if (follow && follow.GetComponent<Camera>()) return follow.GetComponent<Camera>();
        return Camera.main;
    }

    // Grenzen eines reingezogenen Objekts (Collider, Sprite, Tilemap … – nimmt alles mit)
    static bool GetBounds(Transform t, out Bounds b)
    {
        b = default;
        bool any = false;
        foreach (var c in t.GetComponentsInChildren<Collider2D>())
        {
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        if (!any)
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
        return any;
    }

    // Umgefärbte Bilder (Farbton ersetzen, Helligkeit/Schattierung behalten). Klappt nur mit "Read/Write" am Bild.
    Sprite[] GetFrames(int colorIndex, out bool ok)
    {
        ok = false;
        if (colorIndex < 0) return frames;
        if (recolored.TryGetValue(colorIndex, out var cached)) { ok = cached != frames; return cached; }

        var result = new Sprite[frames.Length];
        Color.RGBToHSV(colors[colorIndex], out float th, out float ts, out _);
        for (int i = 0; i < frames.Length; i++)
        {
            var s = frames[i];
            if (!s.texture.isReadable) { recolored[colorIndex] = frames; return frames; }
            // Bildausschnitt auf ganze Pixel runden (bei verkleinerten Texturen ist er sonst "krumm")
            var r = s.textureRect;
            int x0 = Mathf.Clamp(Mathf.RoundToInt(r.x), 0, s.texture.width - 1);
            int y0 = Mathf.Clamp(Mathf.RoundToInt(r.y), 0, s.texture.height - 1);
            int w = Mathf.Clamp(Mathf.FloorToInt(r.width), 1, s.texture.width - x0);
            int h = Mathf.Clamp(Mathf.FloorToInt(r.height), 1, s.texture.height - y0);
            var px = s.texture.GetPixels(x0, y0, w, h);
            for (int p = 0; p < px.Length; p++)
            {
                if (px[p].a <= 0f) continue;
                Color.RGBToHSV(px[p], out _, out float ps, out float pv);
                var nc = Color.HSVToRGB(th, Mathf.Lerp(ps, ts, 0.5f), pv);
                nc.a = px[p].a;
                px[p] = nc;
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = s.texture.filterMode };
            tex.SetPixels(px);
            tex.Apply();
            // gleiche Größe in der Welt wie das Original
            float ppu = s.pixelsPerUnit * (w / s.rect.width);
            var pivot = new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height);
            result[i] = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, ppu);
        }
        recolored[colorIndex] = result;
        ok = true;
        return result;
    }

    // Rechtsklick auf die Komponente im Play Mode: sofort eine Libelle losschicken (Status steht in der Console)
    [ContextMenu("Jetzt Libelle losschicken (Test)")]
    void TestSpawn()
    {
        if (!Application.isPlaying) { Debug.Log("Libellen-Test geht nur im Play Mode"); return; }
        if (!cam) cam = FindCam();
        TrySpawn();
        Debug.Log("Libellen-Test: " + status);
    }

    // Spiegelbild für eine Deko-Libelle anlegen (sucht laufend das Wasser unter ihr)
    void AddReflection(GameObject go)
    {
        var wr = go.AddComponent<WaterReflection>();
        wr.previewInEditor = false;
        wr.useWaterBelow = true;
        wr.lockToWater = false;
        wr.reflectionMaterial = reflectionMaterial;
        wr.tint = reflectionTint;
        wr.hideAboveHeight = reflectionMaxHeight;
        wr.hideFade = 1f;
        wr.distanceScale = reflectionDistance;
        wr.reflectionOrder = reflectionOrder;
        wr.waterSearchRange = reflectionSearchRange;
        wr.includeChildren = false;
        wr.groupMirror = false;
        wr.waveStrength = 2f;
    }
}