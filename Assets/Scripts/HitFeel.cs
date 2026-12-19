using UnityEngine;

// HitFeel: Treffer-Gefühl für die Schnabel-Combo – Funken, Ring (Druckwelle), Gegner-Wackeln, Sound.
// Bilder werden automatisch erzeugt (Pixel-Look). Alles live einstellbar.
// Aufbau: auf die Ente ziehen (gleiches Objekt wie DuckController).
public class HitFeel : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    public enum SparkDirection { ZurEnte, VonDerEnteWeg }

    [Header("Funken")]
    [Tooltip("Wohin die Funken spritzen")]
    public SparkDirection sparkDirection = SparkDirection.ZurEnte;
    [Tooltip("So viele Funken pro Treffer")]
    public int sparkCount = 8;
    [Tooltip("So schnell fliegen sie")]
    public float sparkSpeed = 9f;
    [Tooltip("Wie weit sie sich auffächern (Grad)")]
    public float sparkSpread = 60f;
    [Tooltip("Länge der Funken (von / bis)")]
    public Vector2 sparkLength = new Vector2(0.15f, 0.35f);
    [Tooltip("Dicke der Funken")]
    public float sparkThickness = 0.06f;
    [Tooltip("So lange sind sie zu sehen (Sekunden)")]
    public float sparkLife = 0.22f;
    [Tooltip("Zufällige Farben der Funken")]
    public Color[] sparkColors = { Color.white, new Color(1f, 0.92f, 0.45f), new Color(1f, 0.65f, 0.25f) };

    [Header("Ring (Druckwelle) pro Combo-Schlag")]
    [Tooltip("Ein Eintrag pro Schlag der Combo (1. Pick, 2. Pick, Kopfnuss): an/aus und Größe")]
    public RingStage[] ringStages =
    {
        new RingStage { show = false, size = 1.0f },
        new RingStage { show = false, size = 1.2f },
        new RingStage { show = true,  size = 1.7f },
    };
    [Tooltip("Ring zusätzlich so viel größer, wenn der Gegner stirbt")]
    public float ringKillBonus = 1.3f;
    [Tooltip("Ring so weit vor dem Trefferpunkt zeigen, in Schlagrichtung (Einheiten). Größer = weiter weg von der Ente.\nY = höher/tiefer.")]
    public Vector2 ringOffset = new Vector2(0.4f, 0f);
    [Tooltip("So lange dauert der Ring (Sekunden)")]
    public float ringTime = 0.14f;
    public Color ringColor = new Color(1f, 1f, 1f, 0.8f);

    [Header("Gegner wackelt beim Treffer")]
    [Tooltip("So stark wackelt das Bild des Gegners")]
    public float enemyShake = 0.08f;
    [Tooltip("So lange (Sekunden)")]
    public float enemyShakeTime = 0.12f;

    [Header("Steigerung")]
    [Tooltip("Jeder weitere Schlag der Combo wird so viel stärker (0.2 = 20 %)")]
    public float comboStep = 0.2f;
    [Tooltip("Letzter Schlag der Combo (Kopfnuss) so viel stärker")]
    public float finisherMultiplier = 1.6f;
    [Tooltip("Wenn der Gegner dabei stirbt, so viel stärker")]
    public float killMultiplier = 1.8f;

    [Header("Panzer (Schnabel prallt ab)")]
    [Tooltip("Farben der Funken, wenn der Schnabel am Panzer abprallt")]
    public Color[] blockColors = { new Color(0.85f, 0.85f, 0.9f), new Color(1f, 0.95f, 0.7f) };
    [Tooltip("Funken beim Landen auf dem Panzer: Anzahl")]
    public int shellSparkCount = 10;
    [Tooltip("Funken beim Landen auf dem Panzer: wie weit sie fliegen")]
    public float shellSparkPower = 1f;

    [Header("Sounds (optional)")]
    public Sfx hitSound;
    [Tooltip("Jeder Combo-Schlag klingt so viel höher (0.08 = 8 %)")]
    public float pitchPerCombo = 0.08f;
    [Tooltip("Zusätzlicher Ton, wenn der Gegner dabei stirbt")]
    public Sfx killSound;

    [Header("Ebene")]
    [Tooltip("Order in Layer der Effekte (über Ente und Gegnern)")]
    public int sortingOrder = 80;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static Sprite pixel, circle; // automatisch erzeugte Bilder

    // =====================================================================
    // Für die Ente
    // =====================================================================

    // Von der Ente bei jedem Treffer aufgerufen
    public void Play(Vector2 point, Vector2 dir, int comboIndex, bool finisher, bool killed, Transform target)
    {
        float power = 1f + comboIndex * comboStep;
        if (finisher) power *= finisherMultiplier;
        if (killed) power *= killMultiplier;
        dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.right;

        Vector2 sparkDir = sparkDirection == SparkDirection.ZurEnte ? new Vector2(-dir.x, 0.5f) : new Vector2(dir.x, 0.3f);
        Sparks(point, sparkDir, power, sparkColors, Mathf.RoundToInt(sparkCount * Mathf.Sqrt(power)));
        if (ringStages != null && ringStages.Length > 0)
        {
            var stage = ringStages[Mathf.Clamp(comboIndex, 0, ringStages.Length - 1)];
            Vector2 ringPos = point + new Vector2(Mathf.Sign(dir.x) * ringOffset.x, ringOffset.y);
            if (stage.show) Ring(ringPos, stage.size * (killed ? ringKillBonus : 1f));
        }
        if (target) HitShake.Shake(target, enemyShake * power, enemyShakeTime * Mathf.Sqrt(power));

        SoundFX.Play(hitSound, 1f + comboIndex * pitchPerCombo, 1f, 0f);
        if (killed) SoundFX.Play(killSound);
    }

    // Schnabel prallt am Panzer ab: kleine graue Funken zurück, kein Ring
    public void PlayBlock(Vector2 point, Vector2 dir, float power = 1f)
    {
        Sparks(point, -dir + Vector2.up * 0.6f, 0.7f * power, blockColors, Mathf.Max(3, Mathf.RoundToInt(sparkCount / 2 * power)));
    }

    // Auf den Panzer gesprungen: Funken spritzen nach oben und zur Seite
    public void PlayShellLanding(Vector2 point, float power = 1f)
    {
        int n = Mathf.Max(4, Mathf.RoundToInt(shellSparkCount * power));
        Sparks(point, new Vector2(0.6f, 1f), shellSparkPower * power, blockColors, n / 2);
        Sparks(point, new Vector2(-0.6f, 1f), shellSparkPower * power, blockColors, n - n / 2);
    }

    // =====================================================================
    // Effekte
    // =====================================================================

    // Funken in Richtung dir auffächern (mehr und schneller bei mehr Power)
    void Sparks(Vector2 p, Vector2 dir, float power, Color[] colors, int count)
    {
        float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        for (int i = 0; i < count; i++)
        {
            float a = (baseAngle + Random.Range(-sparkSpread, sparkSpread) * 0.5f) * Mathf.Deg2Rad;
            Vector2 v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sparkSpeed * Random.Range(0.6f, 1.2f) * Mathf.Sqrt(power);
            Color c = colors != null && colors.Length > 0 ? colors[Random.Range(0, colors.Length)] : Color.white;
            var sr = NewSprite("Funke", p, GetPixel(), c, sortingOrder + 1);
            var fx = sr.gameObject.AddComponent<HitParticle>();
            fx.mode = HitParticle.Mode.Streak;
            fx.velocity = v;
            fx.life = sparkLife * Random.Range(0.7f, 1.2f);
            fx.size = new Vector2(Random.Range(sparkLength.x, sparkLength.y) * Mathf.Sqrt(power), sparkThickness);
        }
    }

    // Druckwellen-Ring, der schnell wächst und verblasst
    void Ring(Vector2 p, float size)
    {
        var sr = NewSprite("Ring", p, GetCircle(), ringColor, sortingOrder);
        var fx = sr.gameObject.AddComponent<HitParticle>();
        fx.mode = HitParticle.Mode.Ring;
        fx.life = ringTime;
        fx.size = Vector2.one * size;
    }

    // Neues Sprite-Objekt für einen Effekt anlegen (startet unsichtbar klein)
    SpriteRenderer NewSprite(string name, Vector2 p, Sprite s, Color c, int order)
    {
        var go = new GameObject(name);
        go.transform.position = new Vector3(p.x, p.y, 0f);
        go.transform.localScale = Vector3.zero;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.color = c;
        sr.sortingOrder = order;
        return sr;
    }

    // =====================================================================
    // Automatisch erzeugte Pixel-Bilder (je 1 Einheit groß)
    // =====================================================================

    // Ein weißer Pixel (für Funken)
    static Sprite GetPixel()
    {
        if (pixel) return pixel;
        var t = new Texture2D(1, 1) { filterMode = FilterMode.Point };
        t.SetPixel(0, 0, Color.white); t.Apply();
        return pixel = Sprite.Create(t, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }

    // Ein dünner weißer Pixel-Ring (für die Druckwelle)
    static Sprite GetCircle()
    {
        if (circle) return circle;
        const int n = 16;
        var t = NewTex(n);
        for (int x = 0; x < n; x++) for (int y = 0; y < n; y++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                if (d <= n / 2f && d >= n / 2f - 1.5f) t.SetPixel(x, y, Color.white);
            }
        t.Apply();
        return circle = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    // Leere, durchsichtige Pixel-Textur n x n
    static Texture2D NewTex(int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var clear = new Color(0, 0, 0, 0);
        for (int x = 0; x < n; x++) for (int y = 0; y < n; y++) t.SetPixel(x, y, clear);
        return t;
    }
}

// HitParticle: ein Effekt-Teilchen – Streak (Funke) oder Ring (Druckwelle). Wird per Code angehängt.
public class HitParticle : MonoBehaviour
{
    public enum Mode { Streak, Ring }
    public Mode mode;
    public float life = 0.2f;
    public Vector2 size = Vector2.one;
    public Vector2 velocity;
    float t;
    SpriteRenderer sr;
    Color baseColor;

    // Sprite und Startfarbe holen
    void Awake() { sr = GetComponent<SpriteRenderer>(); }
    void Start() { baseColor = sr.color; Apply(0f); }

    // Altern (friert beim Hit-Stop mit ein: der Effekt bleibt im Standbild sichtbar), am Ende löschen
    void Update()
    {
        t += Time.deltaTime;
        float k = t / Mathf.Max(0.01f, life);
        if (k >= 1f) { Destroy(gameObject); return; }
        Apply(k);
    }

    // Aussehen zum Zeitpunkt k (0 = Start, 1 = Ende)
    void Apply(float k)
    {
        switch (mode)
        {
            case Mode.Streak:
                // fliegen, abbremsen, leicht fallen, in Flugrichtung drehen, kürzer werden
                transform.position += (Vector3)(velocity * Time.deltaTime);
                velocity *= 1f - Mathf.Clamp01(8f * Time.deltaTime); // abbremsen
                velocity.y -= 6f * Time.deltaTime;
                float ang = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, ang);
                float len = size.x * (1f - k);
                transform.localScale = new Vector3(Mathf.Max(size.y, len), size.y, 1f);
                break;

            case Mode.Ring:
                // schnell wachsen, dabei verblassen
                float r = Mathf.Lerp(0.2f, 1f, 1f - (1f - k) * (1f - k));
                transform.localScale = new Vector3(size.x * r, size.y * r, 1f);
                Color c = baseColor; c.a *= 1f - k; sr.color = c;
                break;
        }
    }
}

// HitShake: lässt das Bild eines Gegners kurz wackeln (läuft auch während des Hit-Stops). Wird per Code angehängt.
public class HitShake : MonoBehaviour
{
    float strength, until;
    Vector3 basePos;

    // Das Bild (Kind "Visual" bzw. Kind mit Sprite) des Ziels für time Sekunden wackeln lassen
    public static void Shake(Transform target, float strength, float time)
    {
        // das Bild suchen (Kind mit SpriteRenderer), nicht den Körper mit der Physik
        Transform v = target.Find("Visual");
        if (!v)
        {
            var sr = target.GetComponentInChildren<SpriteRenderer>();
            if (!sr || sr.transform == target) return;
            v = sr.transform;
        }
        var hs = v.GetComponent<HitShake>();
        if (!hs) { hs = v.gameObject.AddComponent<HitShake>(); hs.basePos = v.localPosition; }
        hs.strength = strength;
        hs.until = Time.unscaledTime + time;
    }

    // Wackeln, am Ende zurück an die Ausgangsstelle und sich selbst entfernen
    void LateUpdate()
    {
        if (Time.unscaledTime >= until)
        {
            transform.localPosition = basePos;
            Destroy(this);
            return;
        }
        float k = (until - Time.unscaledTime);
        transform.localPosition = basePos + (Vector3)(Random.insideUnitCircle * strength * Mathf.Clamp01(k * 10f));
    }
}

// RingStage: Ring-Einstellung für einen Combo-Schlag
[System.Serializable]
public class RingStage
{
    public bool show = true;
    public float size = 1.3f;
}