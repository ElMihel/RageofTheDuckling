using System.Collections.Generic;
using UnityEngine;

// WaterRipple: Wellen auf der Wasseroberfläche. Springt die Ente (oder eine Kröte) rein oder raus,
// schwappt das Wasser an der Stelle und die Welle läuft nach links und rechts weg.
// Das Skript zeichnet das Wasser dafür SELBST (mit dem Bild deines Wasser-Verlaufs) und biegt die Oberkante.
// Dadurch geht das ganze Wasser mit der Welle mit, auch in Wellentälern.
// Aufbau: auf dasselbe Objekt wie die WaterZone legen und den Wasser-Verlauf in "Water Renderer" ziehen.
[RequireComponent(typeof(WaterZone))]
[DefaultExecutionOrder(300)]
public class WaterRipple : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Wasser")]
    [Tooltip("Dein Wasser-Verlauf (oder ein Wasser-Sprite). Sein Bild, seine Größe und seine Reihenfolge werden übernommen; " +
             "er selbst wird im Spiel ausgeblendet, weil dieses Skript das Wasser mit Wellen neu zeichnet.")]
    public SpriteRenderer waterRenderer;
    [Tooltip("Oberfläche zusätzlich verschieben (Einheiten, negativ = tiefer).")]
    public float surfaceOffset = 0f;

    [Header("Kante")]
    [Tooltip("Helle Kante oben auf dem Wasser. Alpha 0 = aus.")]
    public Color lineColor = new Color(0.75f, 1f, 1f, 1f);
    [Tooltip("Dicke der Kante in Pixeln (bei 62 Pixeln pro Einheit).")]
    public float linePixels = 2f;
    [Tooltip("Pixel pro Einheit deiner Sprites (für die Dicke der Kante).")]
    public float pixelsPerUnit = 62f;

    [Header("Glätte")]
    [Tooltip("Abstand der Wellen-Punkte in Einheiten. Kleiner = rundere Wellen.")]
    public float resolution = 0.05f;

    [Header("Wellen")]
    [Tooltip("Wie stark es beim Reinspringen schwappt (wird mit der Fallgeschwindigkeit multipliziert).")]
    public float splashStrength = 0.25f;
    [Tooltip("Höchste Wellenhöhe in Einheiten.")]
    public float maxHeight = 0.5f;
    [Tooltip("Wie breit die Stelle ist, die beim Platsch angestoßen wird (Einheiten).")]
    public float splashWidth = 0.8f;
    [Tooltip("Federkraft: höher = schnellere, kürzere Wellen.")]
    public float stiffness = 40f;
    [Tooltip("Dämpfung: höher = Wellen hören schneller auf.")]
    public float damping = 2.5f;
    [Range(0f, 0.5f), Tooltip("Wie stark die Welle zu den Nachbarn weiterläuft.")]
    public float spread = 0.3f;

    [Header("Beim Schwimmen")]
    [Tooltip("Kleine Bugwelle, während die Ente schwimmt (0 = aus).")]
    public float swimWakeStrength = 0.4f;

    [Header("Leichtes Dauerwellen")]
    [Tooltip("Ruhiges Auf und Ab ohne Platsch, in Einheiten (0 = aus, z. B. 0.03).")]
    public float idleAmplitude = 0f;
    [Tooltip("Tempo und Wellenlänge (Einheiten) des Dauerwellens")]
    public float idleSpeed = 1.5f;
    public float idleLength = 3f;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Aktuelle Wellenhöhe an Stelle x (für die Ente, die mitwippen soll)
    public float HeightAt(float x)
    {
        if (height == null) return 0f;
        float f = (x - left) / step;
        int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, count - 1);
        int j = Mathf.Min(i + 1, count - 1);
        float h = Mathf.Lerp(height[i], height[j], f - i);
        return h + Idle(x); // Wellenberge von außen (SetSurge) zählen hier nicht: Ente und Seerosen reiten nicht darauf
    }

    // Wasser an Stelle x anstoßen (positiv = nach unten drücken, wie beim Reinspringen)
    public void Splash(float x, float force)
    {
        if (height == null) return;
        int center = Mathf.RoundToInt((x - left) / step);
        int radius = Mathf.Max(1, Mathf.RoundToInt(splashWidth * 0.5f / step));
        for (int i = center - radius; i <= center + radius; i++)
        {
            if (i < 0 || i >= count) continue;
            float t = Mathf.Abs(i - center) / (radius + 1f);
            float falloff = 0.5f + 0.5f * Mathf.Cos(t * Mathf.PI); // weiche Glocke statt Kante
            velocity[i] -= force * falloff;
        }
    }

    // Platsch beim Reinfallen/Rausspringen: Stärke aus der Geschwindigkeit
    public void SplashFromVelocity(float x, float verticalSpeed)
    {
        Splash(x, Mathf.Clamp(-verticalSpeed, -20f, 20f) * splashStrength);
    }

    // Laufender Wellenberg von außen (z. B. Mr. Pikes Wellen-Platscher): jedes Bild neu setzen.
    // Nur zum Ansehen – HeightAt (Ente, Seerosen) bekommt davon nichts mit.
    // key = wer die Welle macht, x = Spitze, h = Höhe, width = Breite, dir = Laufrichtung (vorne steil, hinten flach)
    public void SetSurge(object key, float x, float h, float width, float dir)
    {
        surges[key] = new Surge { x = x, h = h, w = Mathf.Max(width, 0.05f), dir = dir >= 0f ? 1f : -1f };
    }

    // Wellenberg wieder entfernen
    public void ClearSurge(object key) => surges.Remove(key);

    // Kleine Bugwelle beim Schwimmen
    public void Wake(float x, float horizontalSpeed)
    {
        if (swimWakeStrength <= 0f) return;
        Splash(x, Mathf.Abs(horizontalSpeed) * swimWakeStrength * Time.deltaTime);
    }

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // NonSerialized: sonst überlebt nur ein Teil davon ein Neu-Kompilieren im Play-Modus
    [System.NonSerialized] WaterZone zone;
    [System.NonSerialized] float[] height, velocity, delta;
    struct Surge { public float x, h, w, dir; }
    readonly Dictionary<object, Surge> surges = new Dictionary<object, Surge>();
    float left, step, bottom, baseTop;   // linker Rand, Punkt-Abstand, Unterkante, Ruhe-Oberkante
    Color lastLineColor;                 // um Farbänderungen im Inspector zu bemerken
    Color[] lineColors;
    int count;                           // Anzahl Wellen-Punkte

    Mesh waterMesh, lineMesh;
    MeshRenderer waterMr, lineMr;
    Vector3[] waterVerts, lineVerts;
    Vector2[] waterUv;
    MaterialPropertyBlock block;
    Texture2D white;
    static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    // =====================================================================
    // Unity
    // =====================================================================

    // Wasser-Zone holen (aufgebaut wird erst, wenn der Wasser-Verlauf sein Bild hat, siehe Init)
    void Start()
    {
        zone = GetComponent<WaterZone>();
        if (!waterRenderer)
        {
            Debug.LogWarning(name + ": WaterRipple braucht einen Water Renderer (dein Wasser-Verlauf).", this);
            enabled = false;
        }
    }

    // Wellen rechnen und Wasser neu formen
    void LateUpdate()
    {
        if (height == null || block == null || !waterMr || !lineMr)
        {
            if (waterMr) Destroy(waterMr.gameObject);
            if (lineMr) Destroy(lineMr.gameObject);
            if (!zone) zone = GetComponent<WaterZone>();
            height = null;
            if (waterRenderer) waterRenderer.enabled = true; // zum Ausmessen wieder einblenden
            // Der Wasser-Verlauf baut sein Bild beim Start erst neu: warten, bis es da ist und eine Größe hat
            if (!waterRenderer || !waterRenderer.sprite || waterRenderer.bounds.size.x < 0.01f) return;
            Init();
        }
        Simulate(Mathf.Min(Time.deltaTime, 1f / 30f));
        UpdateMeshes();
    }

    // Eigene Wasser-Objekte löschen, alten Verlauf wieder einblenden
    void OnDestroy()
    {
        if (waterMr) Destroy(waterMr.gameObject);
        if (lineMr) Destroy(lineMr.gameObject);
        if (waterRenderer) waterRenderer.enabled = true;
    }

    // =====================================================================
    // Wellen
    // =====================================================================

    // Federn: jeder Punkt will zurück auf 0 und gibt seine Höhe an die Nachbarn weiter
    void Simulate(float dt)
    {
        for (int i = 0; i < count; i++)
        {
            float accel = -stiffness * height[i] - damping * velocity[i];
            velocity[i] += accel * dt;
            height[i] += velocity[i] * dt;
        }

        // Ausbreitung zu den Nachbarn (mehrmals, damit die Welle schön läuft)
        for (int pass = 0; pass < 4; pass++)
        {
            for (int i = 0; i < count; i++)
            {
                delta[i] = 0f;
                if (i > 0) delta[i] += spread * (height[i - 1] - height[i]);
                if (i < count - 1) delta[i] += spread * (height[i + 1] - height[i]);
            }
            for (int i = 0; i < count; i++)
                velocity[i] += delta[i] * dt * 15f;
        }

        for (int i = 0; i < count; i++)
            height[i] = Mathf.Clamp(height[i], -maxHeight, maxHeight);
    }

    // Ruhiges Dauerwellen an Stelle x (0, wenn aus)
    float Idle(float x)
    {
        if (idleAmplitude <= 0f) return 0f;
        return Mathf.Sin(x / Mathf.Max(idleLength, 0.01f) * Mathf.PI * 2f + Time.time * idleSpeed) * idleAmplitude;
    }

    // =====================================================================
    // Zeichnen
    // =====================================================================

    // Punkte über die Breite des Wassers anlegen, eigenes Wasser-Mesh bauen, alten Verlauf ausblenden
    void Init()
    {
        // Größe merken, solange der Verlauf noch sichtbar ist (ausgeblendete Renderer haben keine Größe mehr)
        Bounds b = waterRenderer.bounds;
        left = b.min.x;
        baseTop = b.max.y;
        bottom = b.min.y;
        step = Mathf.Max(0.01f, resolution);
        count = Mathf.Clamp(Mathf.CeilToInt(b.size.x / step) + 1, 2, 4000);
        height = new float[count];
        velocity = new float[count];
        delta = new float[count];

        block = new MaterialPropertyBlock();
        white = new Texture2D(1, 1) { filterMode = FilterMode.Point };
        white.SetPixel(0, 0, Color.white);
        white.Apply();

        waterMesh = MakeMesh("Wasser (Wellen)", waterRenderer.sortingOrder, out waterMr);
        lineMesh = MakeMesh("Wasserkante (Wellen)", waterRenderer.sortingOrder + 1, out lineMr);
        BuildTopology();

        waterRenderer.enabled = false; // ab jetzt zeichnet dieses Skript das Wasser
    }

    // Mesh-Objekt mit gleichem Material, Sorting Layer und Reihenfolge wie das Wasser anlegen
    Mesh MakeMesh(string objectName, int order, out MeshRenderer mr)
    {
        var go = new GameObject(objectName);
        go.layer = waterRenderer.gameObject.layer;
        var mf = go.AddComponent<MeshFilter>();
        mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = waterRenderer.sharedMaterial;
        mr.sortingLayerID = waterRenderer.sortingLayerID;
        mr.sortingOrder = order;
        var mesh = new Mesh { name = objectName };
        mesh.MarkDynamic();
        mf.sharedMesh = mesh;
        return mesh;
    }

    // Dreiecke einmal anlegen: pro Punkt ein Eckpunkt oben und einer unten
    void BuildTopology()
    {
        waterVerts = new Vector3[count * 2];
        lineVerts = new Vector3[count * 2];
        waterUv = new Vector2[count * 2];
        var lineUv = new Vector2[count * 2];
        var colors = new Color[count * 2];
        lineColors = new Color[count * 2];
        var tris = new int[(count - 1) * 6];
        for (int i = 0; i < count - 1; i++)
        {
            int t = i * 6, a = i * 2;
            tris[t] = a; tris[t + 1] = a + 2; tris[t + 2] = a + 1;
            tris[t + 3] = a + 1; tris[t + 4] = a + 2; tris[t + 5] = a + 3;
        }
        for (int i = 0; i < count * 2; i++) { colors[i] = Color.white; lineColors[i] = lineColor; }

        UpdateMeshes();
        waterMesh.SetTriangles(tris, 0);
        waterMesh.colors = colors;
        lineMesh.vertices = lineVerts;
        lineMesh.uv = lineUv;
        lineMesh.SetTriangles(tris, 0);
        lineMesh.colors = lineColors;
        lastLineColor = lineColor;
    }

    // Höhe aller laufenden Wellenberge an Stelle x: vorne steile Kante, hinten langer, flacher Rücken
    float SurgeAt(float x)
    {
        if (surges.Count == 0) return 0f;
        float s = 0f;
        foreach (var g in surges.Values)
        {
            float d = (x - g.x) * g.dir / g.w;        // > 0 = vor der Spitze
            s += g.h * (d > 0f ? Mathf.Exp(-d * d * 10f) : Mathf.Exp(-d * d * 0.8f));
        }
        return s;
    }

    // Eckpunkte auf die aktuelle Wellenhöhe setzen; das Bild bleibt fest in der Welt (kein Verziehen)
    void UpdateMeshes()
    {
        float top = baseTop + surfaceOffset;
        float depth = Mathf.Max(top - bottom, 0.01f);
        float thick = linePixels / Mathf.Max(pixelsPerUnit, 1f);

        // Bild des Verlaufs: waagerecht wiederholt, senkrecht über die ganze Tiefe
        Sprite sprite = waterRenderer.sprite;
        Texture tex = sprite ? sprite.texture : white;
        float texWidthUnits = sprite ? sprite.rect.width / sprite.pixelsPerUnit : 1f;

        for (int i = 0; i < count; i++)
        {
            float x = left + i * step;
            float h = height[i] + Idle(x) + SurgeAt(x);
            float y = top + h;

            waterVerts[i * 2] = new Vector3(x, y, 0f);
            waterVerts[i * 2 + 1] = new Vector3(x, bottom, 0f);
            float u = (x - left) / texWidthUnits;
            float v = Mathf.Clamp((y - bottom) / depth, 0f, 0.999f); // über der Ruhelinie: oberste Farbe
            waterUv[i * 2] = new Vector2(u, v);
            waterUv[i * 2 + 1] = new Vector2(u, 0f);

            lineVerts[i * 2] = new Vector3(x, y, 0f);
            lineVerts[i * 2 + 1] = new Vector3(x, y - thick, 0f);
        }

        waterMesh.vertices = waterVerts;
        waterMesh.uv = waterUv;
        waterMesh.RecalculateBounds();
        lineMesh.vertices = lineVerts;
        lineMesh.RecalculateBounds();

        waterMr.GetPropertyBlock(block);
        block.SetTexture(MainTexId, tex);
        waterMr.SetPropertyBlock(block);

        lineMr.enabled = lineColor.a > 0f && linePixels > 0f;
        if (lineColors != null && lineColor != lastLineColor)
        {
            // Farbe im Inspector geändert
            for (int i = 0; i < lineColors.Length; i++) lineColors[i] = lineColor;
            lineMesh.colors = lineColors;
            lastLineColor = lineColor;
        }
        lineMr.GetPropertyBlock(block);
        block.SetTexture(MainTexId, white);
        lineMr.SetPropertyBlock(block);
    }
}