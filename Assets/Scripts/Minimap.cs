using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// Minimap: Minikarte in der Bildschirm-Ecke – wird automatisch aus dem Level erzeugt (nichts malen nötig).
//  - Boden zählt nur, wo ein Collider ist UND man auch etwas SIEHT (Tile oder Sprite) –
//    unsichtbare Wände, Sound-Bereiche usw. tauchen also nicht auf.
//  - Wasser kommt aus den WaterZones.
//  - Geheime Höhlen: alles, was der SecretArea-Bereich oder seine Covers verdecken, sieht wie Erde aus,
//    bis die Höhle offen ist. Gegner an solchen Stellen werden nicht gezeigt.
//  - Ente = grüner Punkt, lebende Gegner = rote Punkte.
// Aufbau: leeres Objekt "Minimap" in die Szene, dieses Skript drauf, bei "Ground Layers" die Boden-Layer anhaken.
public class Minimap : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    public enum Corner { ObenLinks, ObenRechts, UntenLinks, UntenRechts }

    [Header("Position und Größe")]
    public Corner corner = Corner.UntenRechts;
    [Tooltip("Größe der Karte auf dem Bildschirm (bei 1920x1080)")]
    public Vector2 size = new Vector2(320f, 180f);
    [Tooltip("Abstand zum Bildschirmrand")]
    public Vector2 margin = new Vector2(24f, 24f);
    [Tooltip("So viele Einheiten der Welt passen waagerecht in die Karte (größer = weiter rausgezoomt)")]
    public float viewWidth = 40f;
    [Tooltip("Rahmen um die Karte (0 = kein Rahmen)")]
    public float frameWidth = 3f;
    [Tooltip("Farbe des Rahmens")]
    public Color frameColor = new Color(0.1f, 0.08f, 0.05f, 0.9f);

    [Header("Farben")]
    [Tooltip("Boden (innen)")]
    public Color groundColor = new Color(0.45f, 0.33f, 0.2f, 1f);
    [Tooltip("Oberkante vom Boden (wo man drauf läuft), z. B. grasgrün")]
    public Color groundTopColor = new Color(0.45f, 0.75f, 0.25f, 1f);
    [Tooltip("Rand vom Boden zur Luft (seitlich/unten), etwas dunkler")]
    public Color groundEdgeColor = new Color(0.3f, 0.22f, 0.13f, 1f);
    [Tooltip("Luft / Himmel")]
    public Color airColor = new Color(0.55f, 0.75f, 0.85f, 0.55f);
    [Tooltip("Wasser")]
    public Color waterColor = new Color(0.2f, 0.45f, 0.85f, 0.85f);
    [Tooltip("Wasseroberfläche")]
    public Color waterTopColor = new Color(0.6f, 0.85f, 1f, 0.95f);
    [Tooltip("Punkt der Ente / Punkte der Gegner")]
    public Color playerColor = new Color(0.3f, 1f, 0.3f, 1f);
    public Color enemyColor = new Color(1f, 0.2f, 0.2f, 1f);
    [Tooltip("Größe der Punkte (Pixel bei 1920x1080)")]
    public float playerDotSize = 9f;
    public float enemyDotSize = 7f;

    [Header("Erzeugen")]
    [Tooltip("Was als Boden zählt (deine Boden-Layer)")]
    public LayerMask groundLayers = ~0;
    [Tooltip("Kartenpixel pro Einheit (größer = feiner)")]
    public int pixelsPerUnit = 6;
    [Tooltip("Nur Collider zählen, an denen man auch ein Tile/Sprite sieht (gegen unsichtbare Wände)")]
    public bool onlyVisibleGround = true;
    [Tooltip("Diese Objekte (samt Kindern) nie auf der Karte zeigen")]
    public GameObject[] ignoreObjects;
    [Tooltip("Diese Objekte (samt Kindern) als Boden einzeichnen, auch OHNE Collider (z. B. Felsen oder Hügel, die nur Bild sind)")]
    public GameObject[] extraGround;
    [Tooltip("Bewegliche Plattformen (Seerosen, die untergehen usw.) live auf der Karte zeigen")]
    public bool showMovingPlatforms = true;
    [Tooltip("Farbe der beweglichen Plattformen")]
    public Color platformColor = new Color(0.45f, 0.75f, 0.25f, 1f);
    [Tooltip("An: Levelgrenzen automatisch aus Boden und Wasser. Aus: 'Manual Bounds' benutzen")]
    public bool autoBounds = true;
    [Tooltip("Levelgrenzen von Hand (nur wenn 'Auto Bounds' aus ist)")]
    public Rect manualBounds = new Rect(-20f, -20f, 300f, 60f);
    [Min(0f), Tooltip("So viel Luft über dem höchsten Punkt des Levels mit auf die Karte (Einheiten, nicht negativ)")]
    public float skyAbove = 6f;
    [Min(0f), Tooltip("Unten zusätzlich so viel abschneiden (Einheiten), falls noch ein Streifen von 'außerhalb' zu sehen ist")]
    public float bottomCut = 0.5f;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // An/Aus aus den Einstellungen (wird gespeichert)
    public static bool Enabled
    {
        get => PlayerPrefs.GetInt("MinimapOn", 1) == 1;
        set { PlayerPrefs.SetInt("MinimapOn", value ? 1 : 0); PlayerPrefs.Save(); }
    }

    // =====================================================================
    // Interne Werte
    // =====================================================================

    const byte Air = 0, Ground = 1, Water = 2;
    byte[] cells;
    bool[] hidden;           // von einer noch geschlossenen Höhle verdeckt
    Color32[] pixels;
    Texture2D tex;
    int w, h;
    Rect world;              // Weltbereich der Karte
    float viewBottom;        // tiefste Stelle, die gezeigt wird
    bool texDirty, ready;

    RectTransform root, view;
    RawImage mapImage;
    Image frame;
    RectTransform playerDot;
    readonly List<RectTransform> enemyDots = new List<RectTransform>();
    readonly List<Transform> enemies = new List<Transform>();
    float enemyRefresh;
    readonly Dictionary<SecretArea, bool> caveState = new Dictionary<SecretArea, bool>();
    readonly Dictionary<Collider2D, Tilemap> tilemapOf = new Dictionary<Collider2D, Tilemap>();
    readonly Dictionary<Collider2D, SpriteRenderer[]> spritesOf = new Dictionary<Collider2D, SpriteRenderer[]>();
    readonly Collider2D[] hits = new Collider2D[16];
    // bewegliche Plattformen: werden nicht ins Bild gebacken, sondern live gezeichnet
    readonly List<Collider2D> movers = new List<Collider2D>();
    readonly HashSet<Collider2D> moverSet = new HashSet<Collider2D>();
    readonly List<RectTransform> moverRects = new List<RectTransform>();
    // aufbrechbare Wände: beim Kaputtgehen diesen Bereich neu einlesen
    readonly List<BreakableWall> walls = new List<BreakableWall>();
    readonly List<Bounds> wallBounds = new List<Bounds>();
    readonly List<bool> wallBroken = new List<bool>();
    ContactFilter2D filter;

    List<SpriteRenderer> extraSprites; // Sprites aus "Extra Ground"
    Transform duck;
    Color[] lastColors;      // um Farbänderungen im Inspector zu bemerken

    // =====================================================================
    // Unity
    // =====================================================================

    // Anzeige bauen, Karte erzeugen und sofort zeigen
    void Start()
    {
        var d = FindAnyObjectByType<DuckController>();
        if (d) duck = d.transform;
        filter = new ContactFilter2D { useLayerMask = true, layerMask = groundLayers, useTriggers = false };
        BuildUI();
        // gleich beim Start komplett erzeugen (das Bild ist da noch schwarz vom Einblenden, ein kurzer Ruck fällt nicht auf)
        BuildMap();
        LateUpdate(); // sofort anzeigen
    }

    // =====================================================================
    // Karte erzeugen
    // =====================================================================

    // Ganze Karte erzeugen: Grenzen finden, jedes Kartenpixel einlesen, Höhlen verdecken, Bild malen
    void BuildMap()
    {
        CollectMoversAndWalls();
        world = autoBounds ? FindLevelBounds() : manualBounds;
        w = Mathf.Clamp(Mathf.CeilToInt(world.width * pixelsPerUnit), 8, 4096);
        h = Mathf.Clamp(Mathf.CeilToInt(world.height * pixelsPerUnit), 8, 4096);
        cells = new byte[w * h];
        hidden = new bool[w * h];
        pixels = new Color32[w * h];

        Rasterize(0, 0, w, h);
        FindBottom();
        foreach (var a in SecretArea.All) if (a) caveState[a] = a.IsOpen;
        UpdateHidden();

        tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Minikarte" };
        mapImage.texture = tex;
        lastColors = Colors();
        ComposeAll();
        ready = true;
    }

    // Bewegliche Plattformen (nicht ins Bild backen) und aufbrechbare Wände (später neu einlesen) sammeln
    void CollectMoversAndWalls()
    {
        foreach (var c in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (c.isTrigger || (groundLayers.value & (1 << c.gameObject.layer)) == 0) continue;
            if (!c.attachedRigidbody || c.attachedRigidbody.bodyType == RigidbodyType2D.Static) continue;
            if (duck && c.transform.IsChildOf(duck)) continue;
            if (c.GetComponentInParent<FrogEnemy>() || c.GetComponentInParent<Crayfish>() || c.GetComponentInParent<DragonflyEnemy>()) continue;
            if (Ignored(c)) continue;
            movers.Add(c);
            moverSet.Add(c);
        }
        foreach (var wall in FindObjectsByType<BreakableWall>(FindObjectsSortMode.None))
        {
            bool any = false;
            Bounds b = new Bounds(wall.transform.position, Vector3.zero);
            foreach (var c in wall.GetComponentsInChildren<Collider2D>(true)) { if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds); }
            foreach (var r in wall.GetComponentsInChildren<Renderer>(true)) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            b.Expand(0.5f);
            walls.Add(wall);
            wallBounds.Add(b);
            wallBroken.Add(wall.IsBroken);
        }
    }

    // Levelgröße aus allen sichtbaren Boden-Collidern, Wasser und Extra Ground (mindestens so groß wie der Ausschnitt)
    Rect FindLevelBounds()
    {
        bool any = false;
        Bounds b = new Bounds();
        foreach (var c in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (!c.enabled || c.isTrigger || (groundLayers.value & (1 << c.gameObject.layer)) == 0) continue;
            if (IsMoving(c) || moverSet.Contains(c) || Ignored(c) || (duck && c.transform.IsChildOf(duck))) continue;
            if (onlyVisibleGround && !HasAnyVisual(c)) continue;
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        foreach (var wz in WaterZone.All)
        {
            var c = wz ? wz.GetComponent<Collider2D>() : null;
            if (!c) continue;
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        foreach (var sr in ExtraSprites())
        {
            if (!any) { b = sr.bounds; any = true; } else b.Encapsulate(sr.bounds);
        }
        if (!any) return manualBounds;
        // Karte immer mindestens so groß wie der Ausschnitt (sonst wird der Rand verzerrt gestreckt)
        float viewH = viewWidth * size.y / Mathf.Max(1f, size.x);
        float width = Mathf.Max(b.size.x, viewWidth + 2f);
        float height = Mathf.Max(b.size.y + Mathf.Max(0f, skyAbove), viewH + Mathf.Max(0f, bottomCut) + 4f);
        return new Rect(b.center.x - width * 0.5f, b.min.y, width, height);
    }

    // Für jedes Kartenpixel in diesem Bereich nachsehen: Boden, Wasser oder Luft?
    void Rasterize(int x0, int y0, int x1, int y1)
    {
        float step = 1f / pixelsPerUnit;
        for (int y = Mathf.Max(0, y0); y < Mathf.Min(h, y1); y++)
            for (int x = Mathf.Max(0, x0); x < Mathf.Min(w, x1); x++)
            {
                Vector2 p = new Vector2(world.xMin + (x + 0.5f) * step, world.yMin + (y + 0.5f) * step);
                byte v = Air;
                if (SolidAt(p)) v = Ground;
                else if (InWater(p)) v = Water;
                cells[y * w + x] = v;
            }
    }

    // Liegt dieser Punkt in einem Wasser (unter der Oberfläche)?
    bool InWater(Vector2 p)
    {
        foreach (var wz in WaterZone.All)
        {
            if (!wz) continue;
            var c = wz.GetComponent<Collider2D>();
            if (!c) continue;
            var b = c.bounds;
            if (p.x >= b.min.x && p.x <= b.max.x && p.y >= b.min.y && p.y <= wz.SurfaceY) return true;
        }
        return false;
    }

    // Ganzes Kartenpixel prüfen (nicht nur die Mitte) – so werden auch dünne Blätter/Plattformen erkannt
    bool SolidAt(Vector2 p)
    {
        float step = 1f / pixelsPerUnit;
        Vector2 box = new Vector2(step * 0.9f, step * 0.9f);
        int n = Physics2D.OverlapBox(p, box, 0f, filter, hits);
        for (int i = 0; i < n; i++)
        {
            var c = hits[i];
            if (!c || IsMoving(c) || moverSet.Contains(c) || Ignored(c) || (duck && c.transform.IsChildOf(duck))) continue;
            if (onlyVisibleGround && !VisibleAt(c, p, step * 0.5f)) continue;
            return true;
        }
        return ExtraGroundAt(p, step * 0.5f);
    }

    // Sprites aus "Extra Ground" (einmal sammeln und merken)
    List<SpriteRenderer> ExtraSprites()
    {
        if (extraSprites != null) return extraSprites;
        extraSprites = new List<SpriteRenderer>();
        if (extraGround != null)
            foreach (var g in extraGround)
                if (g) foreach (var sr in g.GetComponentsInChildren<SpriteRenderer>()) if (sr.sprite) extraSprites.Add(sr);
        return extraSprites;
    }

    // Liegt hier ein Extra-Ground-Sprite? (Bild lesbar: nur wo es Farbe hat)
    bool ExtraGroundAt(Vector2 p, float half)
    {
        foreach (var sr in ExtraSprites())
        {
            if (!sr || !sr.enabled) continue;
            var b = sr.bounds;
            if (p.x < b.min.x - half || p.x > b.max.x + half || p.y < b.min.y - half || p.y > b.max.y + half) continue;
            var t = sr.sprite.texture;
            if (t && t.isReadable) { if (CoverOpaqueAt(sr, t, p)) return true; }
            else return true;
        }
        return false;
    }

    // Sieht man an dieser Stelle etwas von diesem Collider? (Tile da bzw. Sprite drüber)
    bool VisibleAt(Collider2D c, Vector2 p, float half)
    {
        var tm = TilemapOf(c);
        if (tm)
        {
            var tr = tm.GetComponent<TilemapRenderer>();
            if (tr && !tr.enabled) return false;
            if (tm.HasTile(tm.WorldToCell(p))) return true;
            // Pixel liegt an einer Tile-Grenze: Ecken auch prüfen
            return tm.HasTile(tm.WorldToCell(p + new Vector2(half, half))) || tm.HasTile(tm.WorldToCell(p + new Vector2(-half, half)))
                || tm.HasTile(tm.WorldToCell(p + new Vector2(half, -half))) || tm.HasTile(tm.WorldToCell(p + new Vector2(-half, -half)));
        }
        foreach (var sr in SpritesOf(c))
        {
            if (!sr || !sr.enabled || !sr.gameObject.activeInHierarchy || !sr.sprite || sr.color.a < 0.05f) continue;
            var b = sr.bounds;
            float m = 0.15f + half;
            if (p.x >= b.min.x - m && p.x <= b.max.x + m && p.y >= b.min.y - m && p.y <= b.max.y + m) return true;
        }
        return false;
    }

    // Hat dieser Collider überhaupt ein sichtbares Bild? (gegen unsichtbare Wände)
    bool HasAnyVisual(Collider2D c)
    {
        var tm = TilemapOf(c);
        if (tm) return true;
        foreach (var sr in SpritesOf(c)) if (sr && sr.enabled && sr.sprite && sr.color.a >= 0.05f) return true;
        return false;
    }

    // Tilemap dieses Colliders (gemerkt), oder null
    Tilemap TilemapOf(Collider2D c)
    {
        if (!tilemapOf.TryGetValue(c, out var tm)) { tm = c.GetComponent<Tilemap>(); tilemapOf[c] = tm; }
        return tm;
    }

    // Sprites, die zu diesem Collider gehören: eigene, Kinder und das Eltern-Objekt (z. B. Blatt mit Kind-Sprite)
    SpriteRenderer[] SpritesOf(Collider2D c)
    {
        if (spritesOf.TryGetValue(c, out var list)) return list;
        var l = new List<SpriteRenderer>(c.GetComponentsInChildren<SpriteRenderer>(true));
        var parent = c.transform.parent;
        if (parent)
        {
            var own = parent.GetComponent<SpriteRenderer>();
            if (own) l.Add(own);
        }
        list = l.ToArray();
        spritesOf[c] = list;
        return list;
    }

    // Gehört der Collider zu "Ignore Objects"?
    bool Ignored(Collider2D c)
    {
        if (ignoreObjects == null) return false;
        foreach (var g in ignoreObjects) if (g && c.transform.IsChildOf(g.transform)) return true;
        return false;
    }

    // Gegner, Kisten usw. (Dynamic Rigidbody) sind kein Gelände
    static bool IsMoving(Collider2D c) => c.attachedRigidbody && c.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic;

    // Unterster "richtiger" Rand: tiefste Zeile, die größtenteils Boden/Wasser ist
    void FindBottom()
    {
        int row = 0;
        for (int y = 0; y < h; y++)
        {
            int filled = 0;
            for (int x = 0; x < w; x++) if (cells[y * w + x] != Air) filled++;
            if (filled >= w * 0.5f) { row = y; break; }
        }
        viewBottom = world.yMin + (row + 1) / (float)pixelsPerUnit;
    }

    // Was ist von noch geschlossenen Höhlen verdeckt? (Bereich + Covers)
    void UpdateHidden()
    {
        System.Array.Clear(hidden, 0, hidden.Length);
        foreach (var a in SecretArea.All)
        {
            if (!a || a.IsOpen) continue;
            MarkHidden(a.AreaBounds, null);
            if (a.Covers != null)
                foreach (var cover in a.Covers)
                    if (cover && cover.sprite) MarkHidden(cover.bounds, cover);
        }
    }

    // Bereich als verdeckt markieren (bei lesbarem Cover-Bild nur, wo es Farbe hat)
    void MarkHidden(Bounds b, SpriteRenderer cover)
    {
        ToCells(b, out int x0, out int y0, out int x1, out int y1);
        Texture2D t = cover && cover.sprite.texture && cover.sprite.texture.isReadable ? cover.sprite.texture : null;
        float step = 1f / pixelsPerUnit;
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                if (t != null)
                {
                    // Cover-Bild lesbar: nur da verdecken, wo es wirklich Farbe hat
                    Vector2 p = new Vector2(world.xMin + (x + 0.5f) * step, world.yMin + (y + 0.5f) * step);
                    if (!CoverOpaqueAt(cover, t, p)) continue;
                }
                hidden[y * w + x] = true;
            }
    }

    // Hat das Sprite an diesem Weltpunkt Farbe? (braucht Read/Write am Bild)
    static bool CoverOpaqueAt(SpriteRenderer sr, Texture2D t, Vector2 p)
    {
        Vector3 local = sr.transform.InverseTransformPoint(p);
        var s = sr.sprite;
        if (sr.flipX) local.x = -local.x;
        if (sr.flipY) local.y = -local.y;
        Vector2 px = (Vector2)local * s.pixelsPerUnit + s.pivot;
        if (px.x < 0 || px.y < 0 || px.x >= s.rect.width || px.y >= s.rect.height) return false;
        return t.GetPixel((int)(s.rect.x + px.x), (int)(s.rect.y + px.y)).a > 0.3f;
    }

    // Weltbereich in Kartenpixel umrechnen (auf die Karte begrenzt)
    void ToCells(Bounds b, out int x0, out int y0, out int x1, out int y1)
    {
        x0 = Mathf.Clamp(Mathf.FloorToInt((b.min.x - world.xMin) * pixelsPerUnit), 0, w);
        y0 = Mathf.Clamp(Mathf.FloorToInt((b.min.y - world.yMin) * pixelsPerUnit), 0, h);
        x1 = Mathf.Clamp(Mathf.CeilToInt((b.max.x - world.xMin) * pixelsPerUnit), 0, w);
        y1 = Mathf.Clamp(Mathf.CeilToInt((b.max.y - world.yMin) * pixelsPerUnit), 0, h);
    }

    // Wie die Karte an dieser Stelle aussieht (verdeckte Höhlen = Erde)
    byte Shown(int x, int y)
    {
        if (x < 0 || y < 0 || x >= w || y >= h) return Ground;
        int i = y * w + x;
        return hidden[i] ? Ground : cells[i];
    }

    // Farbe eines Kartenpixels: Oberkante, Rand oder Inneres vom Boden, Wasser (mit Oberfläche) oder Luft
    Color32 PixelColor(int x, int y)
    {
        byte v = Shown(x, y);
        if (v == Ground)
        {
            byte up = y + 1 < h ? Shown(x, y + 1) : Air;
            if (up != Ground) return groundTopColor; // Oberkante
            if (Shown(x - 1, y) != Ground || Shown(x + 1, y) != Ground || Shown(x, y - 1) != Ground) return groundEdgeColor;
            return groundColor;
        }
        if (v == Water) return y + 1 < h && Shown(x, y + 1) == Air ? waterTopColor : waterColor;
        return airColor;
    }

    // Ganzes Bild bzw. einen Bereich neu malen (Rand mit, wegen Oberkanten)
    void ComposeAll() => ComposeRect(0, 0, w, h);

    void ComposeRect(int x0, int y0, int x1, int y1)
    {
        x0 = Mathf.Max(0, x0 - 1); y0 = Mathf.Max(0, y0 - 1); x1 = Mathf.Min(w, x1 + 1); y1 = Mathf.Min(h, y1 + 1);
        for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++) pixels[y * w + x] = PixelColor(x, y);
        texDirty = true;
    }

    // =====================================================================
    // Anzeige
    // =====================================================================

    // Eigenen Canvas mit Rahmen, Ausschnitt (schneidet ab), Kartenbild und Enten-Punkt anlegen
    void BuildUI()
    {
        var go = new GameObject("MinimapCanvas");
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50; // unter Menüs (Pause-Canvas: Sort Order höher stellen, z. B. 100)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        root = NewRect("Karte", go.transform);
        frame = root.gameObject.AddComponent<Image>();
        frame.raycastTarget = false;

        view = NewRect("Ausschnitt", root);
        view.anchorMin = Vector2.zero; view.anchorMax = Vector2.one;
        view.gameObject.AddComponent<RectMask2D>();

        mapImage = NewRect("Bild", view).gameObject.AddComponent<RawImage>();
        mapImage.raycastTarget = false;
        mapImage.color = Color.white;
        var mr = mapImage.rectTransform;
        mr.anchorMin = Vector2.zero; mr.anchorMax = Vector2.one;
        mr.offsetMin = mr.offsetMax = Vector2.zero;

        playerDot = Dot("Ente", playerColor, playerDotSize);
        ApplyLayout();
        root.gameObject.SetActive(false); // erst zeigen, wenn die Karte fertig ist
    }

    // Leeres UI-Objekt anlegen
    RectTransform NewRect(string name, Transform parent)
    {
        var g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        return (RectTransform)g.transform;
    }

    // Farbigen Punkt (oder Rechteck) auf der Karte anlegen
    RectTransform Dot(string name, Color color, float sz)
    {
        var r = NewRect(name, view);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(sz, sz);
        var img = r.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return r;
    }

    // Ecke, Größe, Abstand und Rahmen aus dem Inspector übernehmen
    void ApplyLayout()
    {
        Vector2 a = corner switch
        {
            Corner.ObenLinks => new Vector2(0f, 1f),
            Corner.ObenRechts => new Vector2(1f, 1f),
            Corner.UntenLinks => new Vector2(0f, 0f),
            _ => new Vector2(1f, 0f)
        };
        root.anchorMin = root.anchorMax = root.pivot = a;
        root.sizeDelta = size + Vector2.one * frameWidth * 2f;
        root.anchoredPosition = new Vector2(a.x > 0.5f ? -margin.x : margin.x, a.y > 0.5f ? -margin.y : margin.y);
        frame.color = frameWidth > 0f ? frameColor : Color.clear;
        view.offsetMin = Vector2.one * frameWidth;
        view.offsetMax = -Vector2.one * frameWidth;
    }

    // Jedes Bild: an/aus, Layout und Farben übernehmen, geöffnete Höhlen nachziehen, Ausschnitt um die Ente, Punkte
    void LateUpdate()
    {
        if (!ready) return;
        bool on = Enabled; // bleibt auch im Pause-Menü sichtbar (liegt hinter dem Menü)
        if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
        if (!on) return;
        ApplyLayout();

        var cols = Colors();
        if (!SameColors(cols, lastColors)) { lastColors = cols; ComposeAll(); }

        CheckCaves();

        if (texDirty)
        {
            tex.SetPixels32(pixels);
            tex.Apply(false);
            texDirty = false;
        }

        Vector2 duckPos = duck ? (Vector2)duck.position : world.center;
        float viewH = viewWidth * size.y / Mathf.Max(1f, size.x);
        float inset = 1f / pixelsPerUnit;
        Vector2 center = duckPos;
        center.x = world.width - 2f * inset > viewWidth
            ? Mathf.Clamp(center.x, world.xMin + inset + viewWidth * 0.5f, world.xMax - inset - viewWidth * 0.5f) : world.center.x;
        // unten nie unter den Levelboden (hat Vorrang), oben nicht über die Karte hinaus
        float lowY = viewBottom + bottomCut + viewH * 0.5f;
        float highY = world.yMax - inset - viewH * 0.5f;
        center.y = Mathf.Max(Mathf.Min(center.y, highY), lowY);

        // Ausschnitt auf ganze Kartenpixel runden: sauberes Pixelbild ohne Flimmern
        center.x = Mathf.Round(center.x * pixelsPerUnit) / pixelsPerUnit;
        center.y = Mathf.Round(center.y * pixelsPerUnit) / pixelsPerUnit;

        mapImage.uvRect = new Rect((center.x - viewWidth * 0.5f - world.xMin) / world.width,
                                   (center.y - viewH * 0.5f - world.yMin) / world.height,
                                   viewWidth / world.width, viewH / world.height);

        float unitToUI = size.x / viewWidth;
        playerDot.GetComponent<Image>().color = playerColor;
        playerDot.sizeDelta = Vector2.one * playerDotSize;
        playerDot.anchoredPosition = (duckPos - center) * unitToUI;

        UpdateMovers(center, unitToUI);
        UpdateEnemies(center, unitToUI);
        playerDot.SetAsLastSibling();
    }

    // =====================================================================
    // Höhlen, Plattformen und Gegner
    // =====================================================================

    // Höhle gerade geöffnet? Bereich neu einlesen (Wände sind weg) und verdeckte Stellen freigeben
    void CheckCaves()
    {
        // jede Wand einzeln: auch wenn die Höhle schon offen ist, kann noch ein zweiter Eingang aufgehen
        for (int i = 0; i < walls.Count; i++)
        {
            bool broken = !walls[i] || walls[i].IsBroken;
            if (broken == wallBroken[i]) continue;
            wallBroken[i] = broken;
            ToCells(wallBounds[i], out int x0, out int y0, out int x1, out int y1);
            Rasterize(x0, y0, x1, y1);
            ComposeRect(x0, y0, x1, y1);
        }
        foreach (var a in SecretArea.All)
        {
            if (!a) continue;
            bool open = a.IsOpen;
            if (caveState.TryGetValue(a, out bool was) && was == open) continue;
            caveState[a] = open;
            var b = a.AreaBounds;
            if (a.Covers != null) foreach (var c in a.Covers) if (c) b.Encapsulate(c.bounds);
            b.Expand(2f);
            ToCells(b, out int x0, out int y0, out int x1, out int y1);
            Rasterize(x0, y0, x1, y1);
            UpdateHidden();
            ComposeRect(x0, y0, x1, y1);
        }
    }

    // Seerosen & Co. live zeichnen (gehen sie unter, sieht man das auch auf der Karte)
    void UpdateMovers(Vector2 center, float unitToUI)
    {
        int used = 0;
        if (showMovingPlatforms)
            foreach (var c in movers)
            {
                if (!c || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (onlyVisibleGround && !HasAnyVisualNow(c)) continue;
                var b = c.bounds;
                if (HiddenAt(b.center)) continue;
                Vector2 rel = ((Vector2)b.center - center) * unitToUI;
                Vector2 sz = new Vector2(Mathf.Max(2f, b.size.x * unitToUI), Mathf.Max(2f, b.size.y * unitToUI));
                if (Mathf.Abs(rel.x) - sz.x * 0.5f > size.x * 0.5f || Mathf.Abs(rel.y) - sz.y * 0.5f > size.y * 0.5f) continue;
                if (used >= moverRects.Count) moverRects.Add(Dot("Plattform", platformColor, 4f));
                var r = moverRects[used++];
                r.gameObject.SetActive(true);
                r.GetComponent<Image>().color = platformColor;
                r.sizeDelta = sz;
                r.anchoredPosition = rel;
                r.SetSiblingIndex(1); // über dem Kartenbild, unter den Punkten
            }
        for (int i = used; i < moverRects.Count; i++) moverRects[i].gameObject.SetActive(false);
    }

    // sichtbar gerade jetzt? (untergehende Seerosen werden durchsichtig)
    bool HasAnyVisualNow(Collider2D c)
    {
        foreach (var sr in SpritesOf(c))
            if (sr && sr.enabled && sr.gameObject.activeInHierarchy && sr.sprite && sr.color.a >= 0.2f) return true;
        return TilemapOf(c) != null;
    }

    // Gegner-Punkte zeichnen (Liste alle 0,5 s neu; nicht in versteckten Höhlen)
    void UpdateEnemies(Vector2 center, float unitToUI)
    {
        enemyRefresh -= Time.unscaledDeltaTime;
        if (enemyRefresh <= 0f)
        {
            enemyRefresh = 0.5f;
            enemies.Clear();
            foreach (var e in FindObjectsByType<FrogEnemy>(FindObjectsSortMode.None)) enemies.Add(e.transform);
            foreach (var e in FindObjectsByType<Crayfish>(FindObjectsSortMode.None)) enemies.Add(e.transform);
            foreach (var e in FindObjectsByType<DragonflyEnemy>(FindObjectsSortMode.None)) enemies.Add(e.transform);
        }

        int used = 0;
        foreach (var e in enemies)
        {
            if (!e || !Alive(e, out Vector2 p)) continue;
            if (HiddenAt(p)) continue; // in einer noch versteckten Höhle
            Vector2 rel = (p - center) * unitToUI;
            if (Mathf.Abs(rel.x) > size.x * 0.5f + 10f || Mathf.Abs(rel.y) > size.y * 0.5f + 10f) continue;
            if (used >= enemyDots.Count) enemyDots.Add(Dot("Gegner", enemyColor, enemyDotSize));
            var d = enemyDots[used++];
            d.gameObject.SetActive(true);
            d.GetComponent<Image>().color = enemyColor;
            d.sizeDelta = Vector2.one * enemyDotSize;
            d.anchoredPosition = rel;
        }
        for (int i = used; i < enemyDots.Count; i++) enemyDots[i].gameObject.SetActive(false);
    }

    // Lebt der Gegner noch? (Besiegte schalten ihre Collider aus.) Position = Mitte seines Körpers
    static bool Alive(Transform e, out Vector2 center)
    {
        center = e.position;
        bool any = false;
        Bounds b = new Bounds();
        foreach (var c in e.GetComponentsInChildren<Collider2D>())
        {
            if (!c.enabled) continue;
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        if (any) center = b.center;
        return any;
    }

    // Ist diese Stelle (oder direkt daneben) von einer geschlossenen Höhle verdeckt?
    bool HiddenAt(Vector2 p)
    {
        int x = Mathf.FloorToInt((p.x - world.xMin) * pixelsPerUnit);
        int y = Mathf.FloorToInt((p.y - world.yMin) * pixelsPerUnit);
        for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                int xx = x + dx, yy = y + dy;
                if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                if (hidden[yy * w + xx]) return true;
            }
        return false;
    }

    // Alle Farben, die das Kartenbild beeinflussen (zum Erkennen von Änderungen)
    Color[] Colors() => new[] { groundColor, groundTopColor, groundEdgeColor, airColor, waterColor, waterTopColor };

    // Sind beide Farblisten gleich?
    static bool SameColors(Color[] a, Color[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }
}