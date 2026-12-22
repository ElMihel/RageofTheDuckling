using UnityEngine;

// RageSmoke: Pixel-Dampf, der im Wutanfall aus dem Kopf der Ente qualmt.
// Baut sich sein Partikelsystem komplett selbst – du brauchst nichts einzustellen.
// Aufbau:
//   1. Rechtsklick auf die Ente → Create Empty, Name "RageSmoke", auf den Kopf der Ente schieben.
//   2. Dieses Skript draufziehen.
//   3. An der Ente (DuckController) bei "Rage Steam" das Objekt "RageSmoke" reinziehen.
// Die Ente startet/stoppt den Dampf dann automatisch beim Wutanfall.
[RequireComponent(typeof(ParticleSystem))]
public class RageSmoke : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Test")]
    [Tooltip("Im Play Mode dauerhaft qualmen lassen – zum Einstellen, ohne erst in Wut kommen zu müssen")]
    public bool testMode = false;

    [Header("Aussehen")]
    [Tooltip("Farbe am Anfang (hell) und am Ende (dunkler, bevor er verschwindet)")]
    public Color startColor = new Color(1f, 1f, 1f, 0.95f);
    public Color endColor = new Color(0.55f, 0.55f, 0.6f, 0f);
    [Tooltip("Größe einer Wolke (von / bis, Einheiten)")]
    public Vector2 size = new Vector2(0.12f, 0.26f);
    [Tooltip("Wie stark die Wolken beim Aufsteigen wachsen (1 = gar nicht)")]
    public float growth = 2f;
    [Tooltip("Pixel pro Wolke (klein = grober/pixeliger)")]
    [Range(4, 16)] public int pixels = 8;
    [Tooltip("Reihenfolge: über der Ente")]
    public int orderInLayer = 50;

    [Header("Bewegung")]
    [Tooltip("Wolken pro Sekunde")]
    public float rate = 22f;
    [Tooltip("Wie viele Wolken beim Losbrechen der Wut auf einmal rauspuffen")]
    public int startBurst = 14;
    [Tooltip("Wie schnell sie hochsteigen (von / bis)")]
    public Vector2 speed = new Vector2(1f, 2.2f);
    [Tooltip("Wie lange eine Wolke lebt (von / bis, Sekunden)")]
    public Vector2 lifetime = new Vector2(0.45f, 0.85f);
    [Tooltip("Wie weit sie zur Seite spritzen (Kegel-Winkel in Grad)")]
    public float spread = 35f;
    [Tooltip("Leichtes Wabern beim Aufsteigen")]
    public float wobble = 0.4f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    ParticleSystem ps;
    bool wasTest; // war der Test-Modus im letzten Bild an?

    // =====================================================================
    // Unity
    // =====================================================================

    // Partikelsystem einrichten, aber noch nicht starten (startet erst mit der Wut)
    void Awake()
    {
        ps = GetComponent<ParticleSystem>();
        Build();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // startet erst mit der Wut
    }

    // Test-Modus: dauerhaft qualmen bzw. wieder aufhören
    void Update()
    {
        if (testMode && !ps.isEmitting) ps.Play();
        if (!testMode && wasTest) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        wasTest = testMode;
    }

    // Rechtsklick auf die Komponente im Play Mode: den Start-Puff einmal abspielen
    [ContextMenu("Test: Start-Puff abspielen")]
    void TestBurst()
    {
        if (!Application.isPlaying) { Debug.Log("Geht nur im Play Mode"); return; }
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.Play();
    }

    // Im Inspector geändert: sofort übernehmen (live einstellbar)
    void OnValidate()
    {
        if (Application.isPlaying && ps) Build();
    }

    // =====================================================================
    // Partikelsystem
    // =====================================================================

    // Alle Module des Partikelsystems aus den Einstellungen setzen (Form, Tempo, Wachsen, Farbe, Material)
    void Build()
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // erst ganz stoppen, sonst darf die Dauer nicht geändert werden
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 30f; // lang, damit der Start-Puff nicht mitten in der Wut nochmal kommt
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startRotation = 0f;
        main.gravityModifier = -0.15f;          // steigt leicht weiter hoch
        main.simulationSpace = ParticleSystemSimulationSpace.World; // bleibt hinter der laufenden Ente zurück
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 200;

        var em = ps.emission;
        em.rateOverTime = rate;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)startBurst) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = spread;
        shape.radius = 0.08f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // nach oben

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.dampen = 0.12f;                   // schießt raus, wird dann langsamer
        limit.limit = 0.6f;

        var noise = ps.noise;
        noise.enabled = wobble > 0f;
        noise.strength = wobble;
        noise.frequency = 1.5f;
        noise.scrollSpeed = 0.5f;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.5f), new Keyframe(0.25f, 1f), new Keyframe(1f, growth)));

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(startColor, 0f), new GradientColorKey(endColor, 1f) },
            new[] { new GradientAlphaKey(startColor.a, 0f), new GradientAlphaKey(startColor.a, 0.5f), new GradientAlphaKey(endColor.a, 1f) });
        col.color = g;

        var r = GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sortingOrder = orderInLayer;
        var vis = transform.parent ? transform.parent.GetComponentInChildren<SpriteRenderer>() : null;
        if (vis) r.sortingLayerID = vis.sortingLayerID;
        if (!r.sharedMaterial || r.sharedMaterial.name != "RageSmoke (auto)")
        {
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (!shader) shader = Shader.Find("Sprites/Default");
            r.sharedMaterial = new Material(shader) { name = "RageSmoke (auto)" };
        }
        r.sharedMaterial.mainTexture = MakePuff(pixels);
    }

    // Kleine Pixel-Wolke: runder Klecks mit hellem Kern und etwas Schattierung unten
    static Texture2D MakePuff(int n)
    {
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        float c = (n - 1) / 2f, rad = n / 2f - 0.3f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x - c, dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > rad) { tex.SetPixel(x, y, Color.clear); continue; }
                // unten links etwas dunkler = rundlich
                float shade = (dx + dy) / (2f * rad) < -0.35f ? 0.82f : 1f;
                tex.SetPixel(x, y, new Color(shade, shade, shade, 1f));
            }
        tex.Apply();
        return tex;
    }
}