using UnityEngine;

// DuckDust: Staub-Effekte für die Ente – Loslaufen, Abspringen, Landen, Dash am Boden, Sturzflug-Aufprall.
// Die Bilder (Pixel-Wölkchen) werden automatisch erzeugt. Alles live einstellbar.
// Aufbau: auf die Ente ziehen (gleiches Objekt wie DuckController).
public class DuckDust : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Aussehen")]
    public Color dustColor = new Color(0.93f, 0.86f, 0.68f, 0.9f);
    [Tooltip("Zweite Farbe (zufällig gemischt), z. B. etwas dunkler")]
    public Color dustColor2 = new Color(0.82f, 0.72f, 0.52f, 0.9f);
    [Tooltip("Pixel pro Wölkchen-Bild (weniger = pixeliger)")]
    [Range(4, 16)] public int puffPixels = 7;
    [Tooltip("Order in Layer relativ zur Ente (-1 = knapp dahinter)")]
    public int orderOffset = -1;
    [Tooltip("Füße der Ente relativ zu ihrer Position (falls Ground Check fehlt)")]
    public Vector2 footOffset = new Vector2(0f, -0.45f);

    [Header("Loslaufen: kurze Staubspur an den Füßen")]
    public bool startDust = true;
    [Tooltip("Ab diesem Tempo zählt es als Laufen")]
    public float runMinSpeed = 2.5f;
    [Tooltip("So lange zieht die Ente nach dem Loslaufen eine Staubspur hinter sich her")]
    public float trailDuration = 0.25f;
    [Tooltip("Alle so viele Sekunden ein Wölkchen in der Spur (kleiner = dichter)")]
    public float trailInterval = 0.025f;
    [Tooltip("Größe der Wölkchen: direkt am Fuß / am Ende der Spur")]
    public Vector2 trailSize = new Vector2(0.3f, 0.12f);
    [Tooltip("So schnell verblasst jedes Wölkchen der Spur (Sekunden)")]
    public float trailFade = 0.22f;
    [Tooltip("Größe der Wölkchen beim Abspringen und Dash (von / bis)")]
    public Vector2 runSize = new Vector2(0.18f, 0.32f);

    [Header("Abspringen / Landen")]
    public int jumpPuffs = 3;
    [Tooltip("So lange bleibt der Absprung-Staub (Sekunden)")]
    public float jumpLife = 0.35f;
    public int landPuffs = 6;
    [Tooltip("So lange bleibt der Lande-Staub (Sekunden)")]
    public float landLife = 0.4f;
    [Tooltip("So schnell muss sie fallen, damit Landestaub kommt")]
    public float landMinFallSpeed = 4f;
    [Tooltip("Ab diesem Fall-Tempo gibt es den vollen Landestaub. Dazwischen weniger und kleiner (kleine Hüpfer = wenig Staub)")]
    public float landFullFallSpeed = 12f;
    [Tooltip("Absprung-Staub nur, wenn sie vorher so lange am Boden stand (verhindert Staub bei schnellem Dauer-Hüpfen)")]
    public float jumpDustMinGroundTime = 0.2f;
    [Tooltip("Mindestabstand zwischen zwei Absprung-/Lande-Staubwolken (Sekunden)")]
    public float dustCooldown = 0.25f;
    public Vector2 landSize = new Vector2(0.22f, 0.4f);

    [Header("Dash am Boden")]
    public bool dashDust = true;
    public float dashInterval = 0.04f;
    [Tooltip("So lange bleibt der Dash-Staub (Sekunden)")]
    public float dashLife = 0.35f;

    [Header("Sturzflug")]
    [Tooltip("Großer Staub-Aufprall beim Landen aus dem Sturzflug")]
    public int diveImpactPuffs = 14;
    public float diveImpactSpeed = 5f;
    public Vector2 diveImpactSize = new Vector2(0.3f, 0.55f);
    [Tooltip("So lange bleibt der Sturzflug-Staub (Sekunden)")]
    public float diveImpactLife = 0.5f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    DuckController duck;
    Rigidbody2D rb;
    SpriteRenderer duckSprite;
    bool wasGrounded, wasDiving, wasRunning;
    float dashTimer, trailTimer = -1f, trailSpawn, lastGroundY, fastestFall, groundTime, cooldown;
    Sprite puff;      // das erzeugte Wölkchen-Bild
    int madePixels;   // für welche Pixelgröße es erzeugt wurde

    // =====================================================================
    // Unity
    // =====================================================================

    // Ente und ihr Sprite holen (für die Sortierung der Wölkchen)
    void Start()
    {
        duck = GetComponent<DuckController>();
        rb = GetComponent<Rigidbody2D>();
        duckSprite = duck && duck.visual ? duck.visual.GetComponentInChildren<SpriteRenderer>() : GetComponentInChildren<SpriteRenderer>();
    }

    // Jedes Bild: erkennen, was die Ente gerade tut (loslaufen, springen, landen, dashen) und passenden Staub machen
    void Update()
    {
        if (!duck || !rb) return;
        if (!puff || madePixels != puffPixels) MakeSprites();

        bool grounded = duck.IsGrounded && !duck.IsSwimming;
        bool diving = duck.IsDownDashing;
        Vector2 v = rb.linearVelocity;
        Vector2 feet = Feet();
        int facing = duck.Facing;

        // Loslaufen: nur im Moment, in dem sie aus dem Stand losrennt
        bool running = grounded && !duck.IsDashing && Mathf.Abs(v.x) > runMinSpeed;
        if (startDust && running && !wasRunning && wasGrounded) { trailTimer = 0f; trailSpawn = 0f; }
        wasRunning = running;

        // Staubspur: am Fuß dicht und groß, bleibt in der Welt liegen und verblasst schnell -> zieht sich hinter der Ente her
        if (trailTimer >= 0f)
        {
            trailTimer += Time.deltaTime;
            float k = trailTimer / Mathf.Max(0.01f, trailDuration);
            if (k >= 1f || !grounded) trailTimer = -1f;
            else
            {
                trailSpawn -= Time.deltaTime;
                while (trailSpawn <= 0f)
                {
                    trailSpawn += trailInterval;
                    float size = Mathf.Lerp(trailSize.x, trailSize.y, k); // am Anfang mehr Staub
                    TrailPuff(feet + new Vector2(-facing * 0.1f, Random.Range(0f, 0.05f)), size, facing);
                }
            }
        }


        // Dash am Boden
        if (dashDust && grounded && duck.IsDashing)
        {
            dashTimer -= Time.deltaTime;
            if (dashTimer <= 0f)
            {
                dashTimer = dashInterval;
                Puff(feet, new Vector2(-facing * Random.Range(0.5f, 1.5f), Random.Range(0.2f, 0.8f)), runSize * 1.3f, dashLife);
            }
        }

        // Landen / Abspringen
        if (grounded && !wasGrounded)
        {
            if (wasDiving) DiveImpact(feet);
            else if (fastestFall < -landMinFallSpeed && cooldown <= 0f)
            {
                // je tiefer der Fall, desto mehr und größerer Staub
                float k = Mathf.InverseLerp(landMinFallSpeed, landFullFallSpeed, -fastestFall);
                int count = Mathf.Max(1, Mathf.RoundToInt(Mathf.Lerp(1f, landPuffs, k)));
                Burst(feet, count, Mathf.Lerp(0.8f, 1.5f, k), landSize * Mathf.Lerp(0.6f, 1f, k), landLife);
                cooldown = dustCooldown;
            }
        }
        else if (!grounded && wasGrounded && v.y > 3f && groundTime >= jumpDustMinGroundTime && cooldown <= 0f)
        {
            Burst(new Vector2(feet.x, lastGroundY), jumpPuffs, 0.8f, runSize, jumpLife); // auf dem Boden, nicht in der Luft
            cooldown = dustCooldown;
        }

        groundTime = grounded ? groundTime + Time.deltaTime : 0f;
        cooldown -= Time.deltaTime;

        if (grounded) lastGroundY = feet.y; // letzte Bodenhöhe merken

        // schnellstes Fallen in der Luft merken (der Aufprall selbst bremst das Tempo schon vorher auf 0)
        if (grounded) fastestFall = 0f;
        else fastestFall = Mathf.Min(fastestFall, v.y);

        wasGrounded = grounded;
        wasDiving = diving;
    }

    // Position der Füße (Ground Check der Ente, sonst Foot Offset)
    Vector2 Feet()
    {
        if (duck.groundCheck) return duck.groundCheck.position;
        return (Vector2)transform.position + footOffset;
    }

    // =====================================================================
    // Effekte
    // =====================================================================

    // Mehrere Wölkchen abwechselnd nach links und rechts
    void Burst(Vector2 p, int count, float speed, Vector2 size, float life)
    {
        for (int i = 0; i < count; i++)
        {
            float dir = i % 2 == 0 ? 1f : -1f;
            Puff(p, new Vector2(dir * Random.Range(0.5f, 1f) * speed, Random.Range(0.2f, 0.6f)), size, life);
        }
    }

    // Großer Staub-Aufprall nach einem Sturzflug
    void DiveImpact(Vector2 p)
    {
        for (int i = 0; i < diveImpactPuffs; i++)
        {
            float dir = i % 2 == 0 ? 1f : -1f;
            float sp = diveImpactSpeed * Random.Range(0.4f, 1f);
            Puff(p + new Vector2(dir * 0.1f, 0f), new Vector2(dir * sp, Random.Range(0.2f, 1.2f)), diveImpactSize, diveImpactLife);
        }
    }

    // Ein Wölkchen der Staubspur: bleibt fast liegen und verblasst schnell
    void TrailPuff(Vector2 p, float size, int facing)
    {
        var go = new GameObject("Staubspur");
        go.transform.position = new Vector3(p.x, p.y, 0f);
        go.transform.localScale = Vector3.one * size;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = puff;
        sr.color = Random.value < 0.5f ? dustColor : dustColor2;
        if (duckSprite) { sr.sortingLayerID = duckSprite.sortingLayerID; sr.sortingOrder = duckSprite.sortingOrder + orderOffset; }
        var d = go.AddComponent<DustPuff>();
        d.velocity = new Vector2(-facing * Random.Range(0.1f, 0.4f), Random.Range(0.1f, 0.4f)); // fast liegen bleiben
        d.life = trailFade * Random.Range(0.85f, 1.15f);
        d.startSize = size;
        d.endSize = size * 1.3f;
        d.fadeFromStart = true;
    }

    // Ein normales Wölkchen: fliegt los, wächst, steigt leicht und blendet aus
    void Puff(Vector2 p, Vector2 vel, Vector2 size, float life)
    {
        var go = new GameObject("Staub");
        go.transform.position = new Vector3(p.x, p.y, 0f);
        go.transform.localScale = Vector3.zero;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = puff;
        sr.color = Random.value < 0.5f ? dustColor : dustColor2;
        if (duckSprite) { sr.sortingLayerID = duckSprite.sortingLayerID; sr.sortingOrder = duckSprite.sortingOrder + orderOffset; }
        var d = go.AddComponent<DustPuff>();
        d.velocity = vel;
        d.life = life * Random.Range(0.8f, 1.2f);
        d.startSize = size.x;
        d.endSize = size.y * Random.Range(0.9f, 1.2f);
    }

    // Das runde Pixel-Wölkchen-Bild erzeugen (Größe = Puff Pixels)
    void MakeSprites()
    {
        madePixels = puffPixels;
        int n = puffPixels;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int x = 0; x < n; x++) for (int y = 0; y < n; y++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                t.SetPixel(x, y, d <= n / 2f ? Color.white : new Color(0, 0, 0, 0));
            }
        t.Apply();
        puff = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}

// DustPuff: ein Staub-Wölkchen – wächst, steigt leicht, bremst ab, blendet aus. Wird per Code angehängt.
public class DustPuff : MonoBehaviour
{
    public Vector2 velocity;
    public float life = 0.35f, startSize = 0.2f, endSize = 0.35f;
    public bool fadeFromStart; // Spur: sofort an voll, dann gleich verblassen
    float t;
    SpriteRenderer sr;
    Color baseColor;

    // Sprite und Startfarbe merken
    void Start() { sr = GetComponent<SpriteRenderer>(); baseColor = sr.color; }

    // Bewegen, wachsen, ausblenden, am Ende löschen
    void Update()
    {
        t += Time.deltaTime;
        float k = t / Mathf.Max(0.01f, life);
        if (k >= 1f) { Destroy(gameObject); return; }

        transform.position += (Vector3)(velocity * Time.deltaTime);
        velocity *= 1f - Mathf.Clamp01(5f * Time.deltaTime);
        velocity.y += 0.6f * Time.deltaTime; // Staub steigt leicht
        float s = Mathf.Lerp(startSize, endSize, 1f - (1f - k) * (1f - k));
        transform.localScale = new Vector3(s, s, 1f);
        Color c = baseColor;
        c.a *= fadeFromStart ? (1f - k) * (1f - k) : (k < 0.5f ? 1f : 1f - (k - 0.5f) / 0.5f);
        sr.color = c;
    }
}