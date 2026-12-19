using UnityEngine;

// LilyPad: Seerose, eine Plattform auf dem Wasser. Wippt beim Draufspringen nach.
// Optional (Can Sink): Steht die Ente zu lange drauf, wackelt sie, geht unter und taucht später wieder auf.
// Aufbau: dieses Objekt mit Box Collider 2D (+ Platform Effector 2D), Layer Ground.
//         Kind "Visual" mit dem Seerosen-Sprite (wird hier als Visual eingetragen).
[RequireComponent(typeof(Collider2D))]
public class LilyPad : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Wippen")]
    [Tooltip("Das Seerosen-Sprite (Kind-Objekt).")]
    public Transform visual;
    [Tooltip("So weit wird die Seerose beim Draufspringen runtergedrückt.")]
    public float landDip = 0.08f;
    [Tooltip("Wie straff sie zurückfedert.")]
    public float springStiffness = 120f;
    [Tooltip("Wie schnell das Nachwippen aufhört.")]
    public float springDamping = 8f;

    [Header("Wellen")]
    [Tooltip("Mit den Wellen im Wasser auf und ab schaukeln (braucht WaterRipple am Wasser).")]
    public bool followWaves = true;
    [Tooltip("Wie stark sie der Welle folgt (1 = genau mit der Welle).")]
    public float waveFollow = 1f;
    [Tooltip("Wie stark sie mit der Welle kippt (1 = so schräg wie die Welle, 0 = gar nicht).")]
    public float waveTilt = 0.6f;

    [Header("Untergehen")]
    [Tooltip("An: Diese Seerose geht unter, wenn man zu lange drauf steht.")]
    public bool canSink = false;
    [Tooltip("So lange kann man drauf stehen, bis sie untergeht (Sekunden).")]
    public float standTime = 1.5f;
    [Tooltip("So lange vorher fängt sie an zu wackeln (Warnung).")]
    public float warnTime = 0.6f;
    [Tooltip("Wie stark sie beim Warnen wackelt.")]
    public float shakeStrength = 0.04f;
    [Tooltip("Geht man runter, fängt die Zeit wieder von vorne an.")]
    public bool resetWhenLeaving = true;
    [Tooltip("So schnell sinkt sie.")]
    public float sinkSpeed = 1.5f;
    [Tooltip("So tief sinkt sie, bevor sie verschwindet.")]
    public float sinkDepth = 0.6f;
    [Tooltip("So lange bleibt sie unter Wasser, bevor sie wieder auftaucht.")]
    public float respawnTime = 2.5f;
    [Tooltip("So schnell taucht sie wieder auf.")]
    public float riseSpeed = 1f;
    [Range(0f, 1f), Tooltip("So durchsichtig wird sie ganz unten (0 = ganz ausgeblendet).")]
    public float underwaterAlpha = 0f;
    [Tooltip("Optional: Spritzer an den Rändern beim Untergehen (z. B. dein Wasser-Spritzer-Prefab).")]
    public GameObject splashEffect;
    [Range(0f, 1f), Tooltip("Wie weit außen die Spritzer sind: 1 = ganz am Rand, 0.5 = halb so weit, 0 = beide in der Mitte.")]
    public float splashSpread = 0.6f;
    [Tooltip("Spritzer hoch/runter verschieben (Einheiten).")]
    public float splashOffsetY = 0f;
    [Tooltip("Auch beim Draufspringen spritzen (an beiden Rändern).")]
    public bool splashOnLand = true;
    [Tooltip("Beim Draufspringen Wellen im Wasser auslösen (braucht WaterRipple am Wasser). 0 = aus.")]
    public float landRipple = 2f;
    [Tooltip("Auch beim Auftauchen spritzen.")]
    public bool splashOnRise = true;
    [Tooltip("Sound beim Untergehen.")]
    public Sfx sinkSound;
    [Tooltip("Sound beim Wieder-Auftauchen.")]
    public Sfx riseSound;
    [Tooltip("Optional: Warn-Sound, wenn sie anfängt zu wackeln.")]
    public Sfx warnSound;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    enum State { Floating, Sinking, Under, Rising }
    State state = State.Floating;

    Collider2D col;
    Rigidbody2D body;
    SpriteRenderer visualRenderer;
    Color normalColor;
    SpriteRenderer[] fadeRenderers; // alle Bilder der Seerose (auch die Blüte davor)
    Color[] fadeColors;
    Vector3 startPos, visualBasePos;
    float standTimer, underTimer, sunk;
    float offset, velocity; // Nachwippen
    bool wasOnTop;

    DuckController duck;
    Collider2D duckCol;
    float lastTargetY = float.NaN; // für VerticalSpeed
    WaterZone water;               // Wasser unter der Seerose
    bool waterSearched;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Wie schnell sich die Seerose gerade hoch/runter bewegt (Einheiten pro Sekunde) – für die Ente
    public float VerticalSpeed { get; private set; }

    // =====================================================================
    // Unity
    // =====================================================================

    // Startwerte merken; kinematischer Rigidbody, damit die Seerose die Ente beim Auftauchen mit hochschiebt
    void Awake()
    {
        col = GetComponent<Collider2D>();
        startPos = transform.position;
        lastTargetY = startPos.y;
        body = GetComponent<Rigidbody2D>();
        if (!body) body = gameObject.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        if (visual)
        {
            visualBasePos = visual.localPosition;
            visualRenderer = visual.GetComponent<SpriteRenderer>();
            if (visualRenderer) normalColor = visualRenderer.color;
            fadeRenderers = visual.GetComponentsInChildren<SpriteRenderer>(true);
            fadeColors = new Color[fadeRenderers.Length];
            for (int i = 0; i < fadeRenderers.Length; i++) fadeColors[i] = fadeRenderers[i].color;
        }
    }

    // Physik: Ente drauf? Dann Zeit zählen, untergehen, unten warten, wieder auftauchen
    void FixedUpdate()
    {
        bool onTop = DuckStandingOnTop();
        if (onTop && !wasOnTop && state == State.Floating)
        {
            // Aufsetzen: kurz runterdrücken, spritzen, Wellen
            offset = -landDip;
            velocity = 0f;
            if (splashOnLand) SplashAtEdges();
            if (landRipple > 0f)
            {
                Bounds b = visualRenderer ? visualRenderer.bounds : col.bounds;
                foreach (var w in WaterZone.All)
                    if (w.ContainsX(b.center.x) && Mathf.Abs(w.SurfaceY - b.center.y) < 1.5f)
                    {
                        w.Disturb(b.center.x - b.extents.x * splashSpread, landRipple);
                        w.Disturb(b.center.x + b.extents.x * splashSpread, landRipple);
                    }
            }
        }
        wasOnTop = onTop;

        float dt = Time.fixedDeltaTime;
        switch (state)
        {
            case State.Floating:
                if (!canSink) break;
                if (onTop)
                {
                    float timeBefore = standTimer;
                    standTimer += dt;
                    if (timeBefore < standTime - warnTime && standTimer >= standTime - warnTime) SoundFX.Play(warnSound);
                }
                else if (resetWhenLeaving) standTimer = 0f;

                if (standTimer >= standTime)
                {
                    state = State.Sinking;
                    standTimer = 0f;
                    SplashAtEdges();
                    SoundFX.Play(sinkSound);
                }
                break;

            case State.Sinking:
                sunk += sinkSpeed * dt;
                if (sunk >= sinkDepth * 0.4f) col.enabled = false; // Ente fällt ins Wasser
                if (sunk >= sinkDepth)
                {
                    sunk = sinkDepth;
                    state = State.Under;
                    underTimer = respawnTime;
                }
                break;

            case State.Under:
                underTimer -= dt;
                if (underTimer <= 0f)
                {
                    state = State.Rising;
                    col.enabled = true; // schon beim Auftauchen fest: schiebt die Ente mit hoch
                }
                break;

            case State.Rising:
                sunk -= riseSpeed * dt;
                if (sunk <= 0f)
                {
                    sunk = 0f;
                    state = State.Floating;
                    if (splashOnRise) SplashAtEdges();
                    SoundFX.Play(riseSound);
                }
                break;
        }
        // mit den Wellen auf und ab schaukeln (und leicht kippen), wie die Ente beim Schwimmen
        float wave = 0f, tilt = 0f;
        if (followWaves && state != State.Under)
        {
            var w = Water();
            if (w)
            {
                Bounds b = col.bounds;
                float half = Mathf.Max(b.extents.x, 0.1f);
                float left = w.WaveAt(startPos.x - half * 0.8f), right = w.WaveAt(startPos.x + half * 0.8f);
                wave = w.WaveAt(startPos.x) * waveFollow;
                tilt = Mathf.Atan2(right - left, half * 1.6f) * Mathf.Rad2Deg * waveTilt;
            }
        }
        Vector3 target = startPos + Vector3.down * sunk + Vector3.up * wave;
        VerticalSpeed = (target.y - lastTargetY) / Mathf.Max(dt, 0.0001f); // für die Ente: wie schnell der Boden gerade hoch/runter geht
        lastTargetY = target.y;
        body.MovePosition(target);
        body.MoveRotation(tilt);
        UpdateFade();
    }

    // Jedes Frame: Nachwippen und Warn-Wackeln am Sprite
    void Update()
    {
        if (!visual) return;
        float dt = Time.deltaTime;
        velocity += (-springStiffness * offset - springDamping * velocity) * dt;
        offset += velocity * dt;

        float shake = 0f;
        if (canSink && state == State.Floating && standTimer > standTime - warnTime)
        {
            float k = Mathf.InverseLerp(standTime - warnTime, standTime, standTimer);
            shake = Mathf.Sin(Time.time * 40f) * shakeStrength * k;
        }
        visual.localPosition = visualBasePos + new Vector3(shake, offset, 0f);
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Wasser unter der Seerose (einmal suchen und merken)
    WaterZone Water()
    {
        if (waterSearched && water) return water;
        waterSearched = true;
        float best = 2f;
        foreach (var w in WaterZone.All)
        {
            if (!w.ContainsX(startPos.x)) continue;
            float d = Mathf.Abs(w.SurfaceY - startPos.y);
            if (d < best) { best = d; water = w; }
        }
        return water;
    }

    // Steht die Ente oben drauf? Direkt bei der Ente nachfragen (zuverlässiger als Berührungs-Meldungen)
    bool DuckStandingOnTop()
    {
        if (!col.enabled) return false;
        if (!duck)
        {
            duck = FindFirstObjectByType<DuckController>();
            if (duck) duckCol = duck.GetComponent<Collider2D>();
            if (!duck || !duckCol) return false;
        }
        Bounds b = col.bounds;
        Bounds d = duckCol.bounds;
        float gap = d.min.y - b.max.y; // Abstand Füße – Oberkante Seerose
        bool above = d.center.x > b.min.x - 0.1f && d.center.x < b.max.x + 0.1f;
        return duck.IsGrounded && !duck.IsSwimming && above && gap > -0.25f && gap < 0.3f;
    }

    // Beim Sinken ausblenden, beim Auftauchen wieder einblenden
    void UpdateFade()
    {
        if (fadeRenderers == null || sinkDepth <= 0f) return;
        float a = Mathf.Lerp(1f, underwaterAlpha, sunk / sinkDepth);
        // alle Teile ausblenden (Blatt UND Blüte), sonst bleibt die Blüte auf dem Wasser sichtbar
        for (int i = 0; i < fadeRenderers.Length; i++)
        {
            if (!fadeRenderers[i]) continue;
            Color c = fadeColors[i];
            c.a *= a;
            fadeRenderers[i].color = c;
        }
    }

    // Spritzer am linken und rechten Rand der Seerose
    void SplashAtEdges()
    {
        if (!splashEffect) return;
        Bounds b = visualRenderer ? visualRenderer.bounds : col.bounds;
        float y = b.center.y + splashOffsetY;
        float half = b.extents.x * splashSpread; // 1 = ganz am Rand, 0 = Mitte
        Instantiate(splashEffect, new Vector3(b.center.x - half, y, 0f), Quaternion.identity);
        Instantiate(splashEffect, new Vector3(b.center.x + half, y, 0f), Quaternion.identity);
    }

    // =====================================================================
    // Editor-Hilfen
    // =====================================================================

    // Im Scene View anzeigen, wie tief sie sinkt
    void OnDrawGizmosSelected()
    {
        if (!canSink) return;
        Gizmos.color = new Color(0.3f, 0.6f, 1f);
        Vector3 p = Application.isPlaying ? startPos : transform.position;
        Gizmos.DrawLine(p, p + Vector3.down * sinkDepth);
    }
}