using UnityEngine;

// Seerose: Plattform auf dem Wasser. Wippt beim Draufspringen nach.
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
    Vector3 startPos, visualBasePos;
    float standTimer, underTimer, sunk;
    float offset, velocity; // Nachwippen
    bool wasOnTop;

    DuckController duck;
    Collider2D duckCol;

    // =====================================================================
    // Unity
    // =====================================================================

    // Startwerte merken; kinematischer Rigidbody, damit die Seerose die Ente beim Auftauchen mit hochschiebt
    void Awake()
    {
        col = GetComponent<Collider2D>();
        startPos = transform.position;
        body = GetComponent<Rigidbody2D>();
        if (!body) body = gameObject.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        if (visual)
        {
            visualBasePos = visual.localPosition;
            visualRenderer = visual.GetComponent<SpriteRenderer>();
            if (visualRenderer) normalColor = visualRenderer.color;
        }
    }

    // Physik: Ente drauf? Dann Zeit zählen, untergehen, unten warten, wieder auftauchen
    void FixedUpdate()
    {
        bool onTop = DuckStandingOnTop();
        if (onTop && !wasOnTop && state == State.Floating)
        {
            // Aufsetzen: kurz runterdrücken
            offset = -landDip;
            velocity = 0f;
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
        body.MovePosition(startPos + Vector3.down * sunk);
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
        if (!visualRenderer || sinkDepth <= 0f) return;
        Color c = normalColor;
        c.a *= Mathf.Lerp(1f, underwaterAlpha, sunk / sinkDepth);
        visualRenderer.color = c;
    }

    // Spritzer am linken und rechten Rand der Seerose
    void SplashAtEdges()
    {
        if (!splashEffect) return;
        Bounds b = visualRenderer ? visualRenderer.bounds : col.bounds;
        float y = b.center.y;
        Instantiate(splashEffect, new Vector3(b.min.x, y, 0f), Quaternion.identity);
        Instantiate(splashEffect, new Vector3(b.max.x, y, 0f), Quaternion.identity);
    }

    // Im Scene-Fenster anzeigen, wie tief sie sinkt
    void OnDrawGizmosSelected()
    {
        if (!canSink) return;
        Gizmos.color = new Color(0.3f, 0.6f, 1f);
        Vector3 p = Application.isPlaying ? startPos : transform.position;
        Gizmos.DrawLine(p, p + Vector3.down * sinkDepth);
    }
}