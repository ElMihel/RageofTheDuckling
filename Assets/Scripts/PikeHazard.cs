using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// PikeHazard: der Hecht im Teich. Ablauf, solange die Ente im Wasser ist:
//  1. Nach "Appear Delay" taucht ein dunkelblauer, pixeliger Schatten im Wasser auf und folgt der Ente. Ein paar Spritzer.
//  2. Während "Danger Time" wird der Schatten dunkler und größer, es spritzt immer mehr.
//  3. Danach schnappt er zu: großer Spritzer, die Ente wird runtergezogen und ist weg.
//     Nach ein paar Sekunden noch ein letzter Spritzer, dann Schwarzblende und die Ente startet am Checkpoint.
// Geht die Ente vorher aus dem Wasser, verschwindet der Schatten wieder. Unter einer PikeSafeZone (z. B. Steg) ist man sicher.
// Aufbau: einmal in die Szene legen (leeres Objekt "Hecht" + dieses Skript).
public class PikeHazard : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Zeiten")]
    [Tooltip("So lange darf man im Wasser sein, bevor der Schatten kommt")]
    public float appearDelay = 1f;
    [Tooltip("So lange wird es gefährlicher, bevor er zuschnappt")]
    public float dangerTime = 2.5f;
    [Tooltip("Nach dem Zuschnappen: so lange bis zum letzten Spritzer")]
    public float lastSplashDelay = 1.5f;
    [Tooltip("Nach dem letzten Spritzer: so lange bis es schwarz wird")]
    public float blackDelay = 0.6f;
    [Tooltip("Beim Zuschnappen: so lange holt der Schatten kurz aus (hoch und breit)")]
    public float grabAnticipation = 0.12f;
    [Tooltip("Beim Zuschnappen: so schnell reißt er die Ente runter")]
    public float grabPullTime = 0.28f;
    [Tooltip("Wie stark er sich beim Runterreißen in die Länge zieht (0.7 = 70 % länger)")]
    public float grabStretch = 0.7f;
    [Tooltip("So viele Herzen kostet es")]
    public int heartsLost = 1;

    [Header("Schatten")]
    [Tooltip("Eigenes Bild für den Schatten. Leer = automatischer ovaler Pixel-Schatten")]
    public Sprite shadowSprite;
    [Tooltip("Wie viele Pixel breit der automatische Schatten ist. Mehr = feiner, weniger = pixeliger")]
    [Range(3, 64)] public int shadowPixels = 16;
    [Tooltip("Höhe im Verhältnis zur Breite (0.4 = flaches Oval, 1 = Kreis)")]
    [Range(0.2f, 1f)] public float shadowRoundness = 0.45f;
    [Tooltip("Schatten hoch (+) oder runter (-) verschieben")]
    public float shadowOffsetY = 0f;

    [Header("Schatten im Wasser")]
    [Range(0f, 1f), Tooltip("1 = bewegt sich genau wie die Wellen des Wassers (jede Spalte für sich), 0 = gar nicht")]
    public float waveFollow = 1f;
    [Tooltip("Wabern wie unter Wasser: um so viele Pixel verschieben sich die Zeilen hin und her (0 = aus)")]
    public float wobblePixels = 0f;
    [Tooltip("Wie schnell es wabert")]
    public float wobbleSpeed = 3f;
    [Tooltip("Die Farbtöne von außen nach innen. Radius 1 = Rand des Ovals, 0.5 = halb so groß.\n" +
             "Jeder Pixel bekommt die Farbe des innersten Rings, in dem er liegt. Alpha der Farbe = wie deckend.")]
    public ShadowTone[] tonesList =
    {
        new ShadowTone { radius = 1f,    color = new Color(0.12f, 0.32f, 0.45f, 0.4f) },
        new ShadowTone { radius = 0.75f, color = new Color(0.06f, 0.2f, 0.33f, 0.65f) },
        new ShadowTone { radius = 0.45f, color = new Color(0.02f, 0.1f, 0.2f, 0.9f) },
    };
    [Tooltip("Nur für ein eigenes Bild (Shadow Sprite): damit wird es eingefärbt")]
    public Color shadowColor = new Color(0.02f, 0.12f, 0.25f, 1f);
    [Tooltip("Abschneiden knapp unter der Wasserlinie (Einheiten). Nichts vom Schatten ragt über das Wasser")]
    public float clipBelowSurface = 0.05f;
    [Tooltip("Durchsichtigkeit am Anfang und kurz vor dem Zuschnappen")]
    public Vector2 shadowAlpha = new Vector2(0.25f, 0.8f);
    [Tooltip("Größe (Länge in Einheiten) am Anfang und am Ende")]
    public Vector2 shadowSize = new Vector2(2.2f, 3f);
    [Tooltip("Wie tief unter der Oberfläche, am Anfang und am Ende")]
    public Vector2 shadowDepth = new Vector2(1.4f, 0.6f);
    [Tooltip("Wie schnell er der Ente folgt")]
    public float followSpeed = 4f;
    [Tooltip("Order in Layer: über dem Wasser-Hintergrund, so dass er IM vorderen Wasser liegt")]
    public int shadowOrder = 12;

    [Header("Spritzer")]
    [Tooltip("Spritzer pro Sekunde am Anfang und am Ende")]
    public Vector2 splashRate = new Vector2(1.5f, 9f);
    [Tooltip("Tropfen pro Spritzer am Anfang und am Ende")]
    public Vector2Int dropsPerSplash = new Vector2Int(3, 8);
    [Tooltip("Farbe der Tropfen")]
    public Color dropColor = new Color(0.8f, 0.95f, 1f, 1f);
    [Tooltip("Order in Layer der Tropfen")]
    public int dropOrder = 40;

    [Header("Zum Einstellen")]
    [Tooltip("An: Der Hecht schnappt nie zu. So kannst du Schatten und Spritzer in Ruhe live einstellen")]
    public bool testNeverGrab = false;

    [Header("Sounds (optional)")]
    [Tooltip("Der Schatten taucht auf")]
    public Sfx appearSound;
    [Tooltip("Jeder kleine Spritzer")]
    public Sfx splashSound;
    [Tooltip("Zuschnappen")]
    public Sfx grabSound;
    [Tooltip("Die Ente schreit – genau in dem Moment, in dem sie runtergezogen wird")]
    public Sfx duckScreamSound;
    [Tooltip("Runterziehen ins Wasser (Gluckern/Wusch) – genau beim Runterziehen")]
    public Sfx pullUnderSound;
    [Tooltip("Schrei und Runterzieh-Sound so viele Sekunden FRÜHER starten (z. B. wenn der Clip am Anfang kurz still ist)")]
    public float pullSoundLead = 0f;
    [Tooltip("Der letzte Spritzer, kurz vor der Schwarzblende")]
    public Sfx lastSplashSound;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    DuckController duck;
    Rigidbody2D duckBody;
    SpriteRenderer shadow;
    float inWaterTimer, splashTimer, shadowAlphaNow;
    Vector2 shadowPos;
    bool grabbing, appearedThisDive;
    WaterZone currentWater;
    Image black;
    static Sprite dropSprite;
    int madePixels;
    float madeRoundness;
    Texture2D shadowTex;
    Color32[] shadowPixelsBuf;
    // Schatten-Textur: Form in groben Pixeln (Shadow Pixels), Textur feiner (Sub), damit Wellen und das Abschneiden
    // an der Wasserlinie sauber aussehen. Oben und unten Platz (Pad), damit er sich mit den Wellen bewegen kann.
    const int Sub = 6;
    int coarseW, coarseH, pad;

    // =====================================================================
    // Unity
    // =====================================================================

    // Ente holen, Schatten-Objekt anlegen (anfangs unsichtbar)
    void Start()
    {
        duck = FindFirstObjectByType<DuckController>();
        if (duck) duckBody = duck.GetComponent<Rigidbody2D>();

        var go = new GameObject("HechtSchatten");
        go.transform.SetParent(transform, false);
        shadow = go.AddComponent<SpriteRenderer>();
        if (shadowSprite) shadow.sprite = shadowSprite;
        else CreateShadowTexture();
        shadow.sortingOrder = shadowOrder;
        shadow.color = Clear(shadowColor);
    }

    // Jedes Bild: Ente in Gefahr? Schatten folgen lassen, dunkler und größer werden, spritzen, am Ende zuschnappen
    void Update()
    {
        if (!duck || grabbing) return;

        // live einstellbar
        shadow.sortingOrder = shadowOrder;
        if (shadowSprite && shadow.sprite != shadowSprite) shadow.sprite = shadowSprite;
        if (!shadowSprite)
        {
            if (madePixels != shadowPixels || !Mathf.Approximately(madeRoundness, shadowRoundness)) CreateShadowTexture();
        }

        Vector2 duckPos = duck.transform.position;
        bool inDanger = duck.IsSwimming && !PikeSafeZone.Contains(duckPos);
        if (inDanger) currentWater = FindWater(duckPos.x);
        if (!currentWater) inDanger = false;

        if (inDanger) inWaterTimer += Time.deltaTime;
        else { inWaterTimer = 0f; appearedThisDive = false; }

        float k = Mathf.Clamp01((inWaterTimer - appearDelay) / Mathf.Max(0.01f, dangerTime)); // 0..1 Gefahr
        bool visible = inDanger && inWaterTimer >= appearDelay;

        if (visible && !appearedThisDive)
        {
            appearedThisDive = true;
            SoundFX.Play(appearSound);
            shadowPos = new Vector2(duckPos.x - duck.Facing * 2.5f, 0f); // kommt von hinten
        }

        // Schatten: folgt der Ente, wird dunkler, größer, kommt höher
        float targetAlpha = visible ? Mathf.Lerp(shadowAlpha.x, shadowAlpha.y, k) : 0f;
        shadowAlphaNow = Mathf.MoveTowards(shadowAlphaNow, targetAlpha, Time.deltaTime * 1.5f);
        if (currentWater)
        {
            float surface = currentWater.SurfaceY;
            shadowPos.x = Mathf.Lerp(shadowPos.x, duckPos.x, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
            float depth = Mathf.Lerp(shadowDepth.x, shadowDepth.y, k);
            // Grundhöhe; die Wellen selbst macht DrawShadow Spalte für Spalte (genau wie das Wasser)
            shadow.transform.position = new Vector3(shadowPos.x, surface - depth + shadowOffsetY, 0f);
            shadow.transform.rotation = Quaternion.identity;
            float len = Mathf.Lerp(shadowSize.x, shadowSize.y, k);
            shadow.transform.localScale = new Vector3(len, len, 1f);
        }
        shadow.color = Tint(shadowAlphaNow);
        if (!shadowSprite && shadowAlphaNow > 0f && currentWater) DrawShadow(); // Wabern + Abschneiden an der Wasserlinie

        // Spritzer, immer mehr
        if (visible)
        {
            splashTimer += Time.deltaTime * Mathf.Lerp(splashRate.x, splashRate.y, k);
            while (splashTimer >= 1f)
            {
                splashTimer -= 1f;
                float x = shadowPos.x + Random.Range(-0.8f, 0.8f) * Mathf.Lerp(1f, 0.5f, k);
                Splash(x, Mathf.RoundToInt(Mathf.Lerp(dropsPerSplash.x, dropsPerSplash.y, k)), Mathf.Lerp(0.6f, 1.2f, k));
                SoundFX.Play(splashSound, Random.Range(0.9f, 1.2f), Mathf.Lerp(0.4f, 1f, k), 0f);
            }
            if (k > 0.6f) CameraFollow.Shake(0.03f * k, 0.05f);
        }

        if (inDanger && k >= 1f && !testNeverGrab) StartCoroutine(Grab());
    }

    // =====================================================================
    // Zuschnappen
    // =====================================================================

    // Zuschnappen: ausholen, Ente runterreißen (Schrei + Gluckern), nachfedern, Stille, letzter Spritzer, Schwarzblende, Checkpoint
    IEnumerator Grab()
    {
        grabbing = true;
        Vector2 p = duck.transform.position;
        float surface = currentWater.SurfaceY;

        SoundFX.Play(grabSound);
        Splash(p.x, 18, 1.8f);
        CameraFollow.Shake(0.35f, 0.3f);
        GameFeel.HitStop(0.1f);

        // Ente festhalten und runterziehen
        duck.enabled = false;
        duckBody.linearVelocity = Vector2.zero;
        duckBody.simulated = false;
        var renderers = duck.GetComponentsInChildren<SpriteRenderer>();
        Vector3 start = duck.transform.position;
        Vector3 end = new Vector3(p.x, surface - 2.5f, start.z);
        Vector3 baseScale = shadow.transform.localScale;
        float shadowY = shadow.transform.position.y;
        float downY = surface - 2.5f;

        // 1. Ausholen: kurz hoch und breit (Schrei + Runterzieh-Sound kommen genau zum Runterreißen, ggf. etwas früher)
        bool pullSoundsPlayed = false;
        // Schrei und Runterzieh-Sound genau einmal abspielen
        void PlayPullSounds()
        {
            if (pullSoundsPlayed) return;
            pullSoundsPlayed = true;
            SoundFX.Play(duckScreamSound);
            SoundFX.Play(pullUnderSound);
        }
        for (float t = 0f; t < grabAnticipation; t += Time.deltaTime)
        {
            if (t >= grabAnticipation - pullSoundLead) PlayPullSounds();
            float e = Mathf.Sin(t / grabAnticipation * Mathf.PI * 0.5f);
            shadow.transform.position = new Vector3(p.x, shadowY + 0.2f * e, 0f);
            shadow.transform.localScale = Vector3.Scale(baseScale, new Vector3(1f + 0.2f * e, 1f - 0.2f * e, 1f));
            if (!shadowSprite) DrawShadow();
            yield return null;
        }

        // 2. Runterreißen: schnell, in der Mitte der Bewegung lang gezogen (Y gedehnt, X schmal), Ente mit
        PlayPullSounds(); // genau jetzt (falls nicht schon durch den Vorlauf gespielt)
        float fromY = shadowY + 0.2f;
        for (float t = 0f; t < grabPullTime; t += Time.deltaTime)
        {
            float k = t / grabPullTime;
            float e = k * k; // wird immer schneller
            float stretch = Mathf.Sin(k * Mathf.PI) * grabStretch;
            shadow.transform.position = new Vector3(p.x, Mathf.Lerp(fromY, downY, e), 0f);
            shadow.transform.localScale = Vector3.Scale(baseScale, new Vector3(1f - stretch * 0.4f, 1f + stretch, 1f));
            duck.transform.position = Vector3.Lerp(start, end, e);
            if (!shadowSprite) DrawShadow(); // neu zeichnen: unter Wasser wieder ganz rund
            yield return null;
        }
        duck.transform.position = end;
        foreach (var r in renderers) if (r) r.enabled = false;

        // 3. Unten nachfedern (gestaucht, gedehnt, immer schwächer) und dabei verschwinden
        const float settle = 0.45f;
        for (float t = 0f; t < settle; t += Time.deltaTime)
        {
            float k = t / settle;
            float bounce = Mathf.Sin(k * Mathf.PI * 3f) * (1f - k) * grabStretch * 0.5f;
            shadow.transform.position = new Vector3(p.x, downY, 0f);
            shadow.transform.localScale = Vector3.Scale(baseScale, new Vector3(1f + bounce, 1f - bounce, 1f));
            shadow.color = Tint(Mathf.Lerp(shadowAlphaNow, 0f, k * k));
            if (!shadowSprite) DrawShadow();
            yield return null;
        }
        shadow.color = Clear(shadowColor);
        shadowAlphaNow = 0f;

        // Stille ... dann noch ein letzter Spritzer
        yield return new WaitForSeconds(lastSplashDelay);
        Splash(p.x, 6, 0.8f);
        SoundFX.Play(lastSplashSound);
        yield return new WaitForSeconds(blackDelay);

        // Schwarzblende, Ente am Checkpoint, wieder einblenden
        yield return FadeBlack(0f, 1f, 0.5f);
        duck.transform.position = start;
        duckBody.simulated = true;
        duck.enabled = true;
        foreach (var r in renderers) if (r) r.enabled = true;
        duck.RespawnAtCheckpoint(heartsLost);
        yield return new WaitForSeconds(0.5f); // Kamera kommt hinterher
        yield return FadeBlack(1f, 0f, 0.6f);

        inWaterTimer = 0f;
        appearedThisDive = false;
        grabbing = false;
    }

    // =====================================================================
    // Spritzer
    // =====================================================================

    // Spritzer an der Wasseroberfläche: Welle auslösen und Tropfen hochfliegen lassen
    void Splash(float x, int drops, float strength)
    {
        if (!currentWater) return;
        float y = currentWater.SurfaceY + currentWater.WaveAt(x);
        currentWater.Disturb(x, strength);
        for (int i = 0; i < drops; i++)
        {
            var go = new GameObject("Tropfen");
            go.transform.position = new Vector3(x + Random.Range(-0.2f, 0.2f), y, 0f);
            go.transform.localScale = Vector3.one * Random.Range(0.06f, 0.12f) * Mathf.Lerp(1f, 1.4f, strength - 0.6f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = GetDrop();
            sr.color = dropColor;
            sr.sortingOrder = dropOrder;
            var d = go.AddComponent<WaterDrop>();
            d.velocity = new Vector2(Random.Range(-1.5f, 1.5f), Random.Range(2.5f, 5f) * strength);
            d.surfaceY = y - 0.1f;
        }
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Das Wasser unter der Ente (die Oberfläche, die ihr am nächsten ist)
    WaterZone FindWater(float x)
    {
        WaterZone best = null;
        float bestDist = float.MaxValue;
        foreach (var w in WaterZone.All)
        {
            if (!w || !w.ContainsX(x)) continue;
            float d = Mathf.Abs(w.SurfaceY - duck.transform.position.y);
            if (d < bestDist) { bestDist = d; best = w; }
        }
        return best;
    }

    // Schwarzblende von from nach to (Bild wird beim ersten Mal angelegt)
    IEnumerator FadeBlack(float from, float to, float time)
    {
        if (!black)
        {
            var go = new GameObject("HechtSchwarz", typeof(Canvas));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 9000;
            black = new GameObject("Schwarz", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            black.transform.SetParent(go.transform, false);
            var rt = black.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            black.raycastTarget = false;
        }
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            black.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / time));
            yield return null;
        }
        black.color = new Color(0f, 0f, 0f, to);
    }

    // Dieselbe Farbe, aber ganz durchsichtig
    static Color Clear(Color c) { c.a = 0f; return c; }

    // Färbung: eigenes Bild mit Shadow Color, automatischer Schatten hat die Farben schon drin
    Color Tint(float alpha)
    {
        Color c = shadowSprite ? shadowColor : Color.white;
        c.a = alpha;
        return c;
    }

    // =====================================================================
    // Schatten zeichnen
    // =====================================================================

    // Textur für den ovalen Schatten anlegen (neu, wenn sich Shadow Pixels oder Roundness ändern)
    void CreateShadowTexture()
    {
        coarseW = Mathf.Max(3, shadowPixels);
        coarseH = Mathf.Max(2, Mathf.RoundToInt(coarseW * shadowRoundness));
        pad = coarseH * Sub / 2;
        int w = coarseW * Sub, h = coarseH * Sub + pad * 2;
        shadowTex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        shadowPixelsBuf = new Color32[w * h];
        shadow.sprite = Sprite.Create(shadowTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), w);
        madePixels = shadowPixels;
        madeRoundness = shadowRoundness;
        DrawShadow();
    }

    // Farbe eines groben Pixels mit Abstand r zur Mitte (1 = Rand): innerster Ring, in dem er liegt
    Color ToneAt(float r)
    {
        Color result = new Color(0, 0, 0, 0);
        float best = float.MaxValue;
        if (tonesList == null) return result;
        foreach (var tone in tonesList)
            if (r <= tone.radius && tone.radius < best) { best = tone.radius; result = tone.color; }
        return result;
    }

    // Oval in groben Pixeln zeichnen, jede Spalte genau mit der Welle an dieser Stelle verschoben,
    // alles über der Wasserlinie sauber abgeschnitten
    void DrawShadow()
    {
        int w = shadowTex.width, h = shadowTex.height;
        float t = Time.time * wobbleSpeed;

        // Farbe jedes groben Pixels einmal ausrechnen
        var cell = new Color[coarseW * coarseH];
        for (int cy = 0; cy < coarseH; cy++)
        {
            float shift = Mathf.Round(Mathf.Sin(t + cy * 0.9f) * wobblePixels);
            float dy = (cy + 0.5f) / coarseH * 2f - 1f;
            for (int cx = 0; cx < coarseW; cx++)
            {
                float dx = (cx - shift + 0.5f) / coarseW * 2f - 1f;
                cell[cy * coarseW + cx] = ToneAt(Mathf.Sqrt(dx * dx + dy * dy));
            }
        }

        Vector3 center = shadow.transform.position;
        float sx = shadow.transform.lossyScale.x;
        float texel = shadow.transform.lossyScale.y / w; // Höhe eines feinen Pixels in Einheiten
        float surface = currentWater ? currentWater.SurfaceY - clipBelowSurface : float.MaxValue;
        float bottom = center.y - h * 0.5f * texel;

        for (int x = 0; x < w; x++)
        {
            float wx = center.x + ((x + 0.5f) / w - 0.5f) * sx;
            // Welle: jede grobe Spalte bewegt sich wie das Wasser an ihrer Stelle (Pixel-Look bleibt erhalten)
            int cx = x / Sub;
            float colX = center.x + ((cx + 0.5f) / coarseW - 0.5f) * sx;
            float waveY = currentWater ? currentWater.WaveAt(colX) * waveFollow : 0f;
            int shiftTex = Mathf.RoundToInt(waveY / texel);
            float surfaceHere = currentWater ? surface + currentWater.WaveAt(wx) : float.MaxValue;

            for (int y = 0; y < h; y++)
            {
                Color col = new Color(0, 0, 0, 0);
                int sy = y - shiftTex - pad; // Zeile im Oval
                if (sy >= 0 && sy < coarseH * Sub)
                {
                    col = cell[(sy / Sub) * coarseW + cx];
                    float wy = bottom + (y + 0.5f) * texel;
                    if (wy > surfaceHere) col.a = 0f; // über der Wasserlinie: weg
                }
                shadowPixelsBuf[y * w + x] = col;
            }
        }
        shadowTex.SetPixels32(shadowPixelsBuf);
        shadowTex.Apply();
    }

    // Bild für einen Tropfen (2 x 2 weiße Pixel, wird einmal erzeugt)
    static Sprite GetDrop()
    {
        if (dropSprite) return dropSprite;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++) tex.SetPixel(x, y, Color.white);
        tex.Apply();
        dropSprite = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 2f);
        return dropSprite;
    }
}

// WaterDrop: ein Wassertropfen – fliegt hoch, fällt zurück, verschwindet an der Oberfläche. Wird per Code angehängt.
public class WaterDrop : MonoBehaviour
{
    public Vector2 velocity;
    public float surfaceY;
    float t;

    // Fliegen und fallen; unter der Oberfläche (oder nach 2 Sekunden) löschen
    void Update()
    {
        t += Time.deltaTime;
        velocity.y -= 18f * Time.deltaTime;
        transform.position += (Vector3)(velocity * Time.deltaTime);
        if ((velocity.y < 0f && transform.position.y < surfaceY) || t > 2f) Destroy(gameObject);
    }
}

// ShadowTone: ein Farbton des Hecht-Schattens: bis zu welchem Radius (0..1) er reicht und welche Farbe er hat
[System.Serializable]
public class ShadowTone
{
    [Range(0f, 1f)] public float radius = 1f;
    public Color color = new Color(0.05f, 0.2f, 0.3f, 0.6f);
}