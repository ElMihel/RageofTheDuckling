using UnityEngine;

// BreakableWall: rissige Wand oder rissiger Boden, dahinter/darunter eine geheime Stelle.
//  - Wand: geht mit dem Stier-Dash kaputt.
//  - Boden: geht mit dem Sturzflug kaputt.
//  - Optional von unten: einfach von unten dagegen springen.
// Aufbau: Sprite + Box Collider 2D (KEIN Trigger), Layer Ground, dieses Skript drauf.
public class BreakableWall : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Wodurch es kaputtgeht")]
    [Tooltip("Geht kaputt durch den Stier-Dash (für Wände)")]
    public bool breakByDash = true;
    [Tooltip("Geht kaputt durch den Sturzflug (für Böden)")]
    public bool breakByDownDash = false;
    [Tooltip("Von unten aufbrechen: einfach von unten dagegen springen (oder Dash nach oben).\n" +
             "Z. B. rissiger Boden, wenn man aus der Höhle wieder hoch will.")]
    public bool breakFromBelow = true;
    [Tooltip("So nah muss die Ente sein")]
    public float touchDistance = 0.12f;

    [Header("Beim Zerbrechen")]
    public Sfx breakSound;
    [Tooltip("Optional: Effekt (Staub, Splitter-Partikel)")]
    public GameObject breakEffect;
    [Tooltip("Bildschirmwackeln: Stärke")]
    public float shakeStrength = 0.3f;
    [Tooltip("Bildschirmwackeln: Dauer (Sekunden)")]
    public float shakeDuration = 0.2f;
    [Tooltip("Kurzes Einfrieren beim Zerbrechen (Sekunden)")]
    public float hitStop = 0.08f;

    [Header("Gang sichtbar machen")]
    [Tooltip("Sprites, die den Gang dahinter verdecken (z. B. Sand/Erde VOR der Höhle). Beim Zerbrechen werden sie ausgeblendet.\n" +
             "WICHTIG: eigene Objekte, NICHT Kinder dieser Wand.")]
    public SpriteRenderer[] revealOnBreak;
    [Tooltip("So lange dauert das Ausblenden")]
    public float revealTime = 0.4f;

    [Header("Bruchstücke")]
    [Tooltip("Kleine Bilder von Steinen/Holzsplittern. Leer = keine Bruchstücke")]
    public Sprite[] debrisSprites;
    public int debrisCount = 8;
    public float debrisSpeed = 6f;
    [Tooltip("So lange fliegen die Bruchstücke, bevor sie verschwinden (Sekunden)")]
    public float debrisLife = 1f;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    public bool IsBroken => broken;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    Collider2D[] wallColliders;
    SpriteRenderer[] sprites;
    DuckController duck;
    Collider2D[] duckColliders;
    Rigidbody2D duckBody;
    bool broken;
    float revealTimer = -1f;   // läuft, solange die Verdeckung ausgeblendet wird
    float[] revealAlpha;       // Start-Durchsichtigkeit der Verdeckungen
    float attackGrace, upGrace; // kurzes "Nachwirken" von Dash bzw. Sprung nach oben

    // =====================================================================
    // Unity
    // =====================================================================

    // Eigene Collider/Sprites und die Ente holen
    void Start()
    {
        wallColliders = GetComponentsInChildren<Collider2D>();
        sprites = GetComponentsInChildren<SpriteRenderer>();
        duck = FindFirstObjectByType<DuckController>();
        if (duck) { duckColliders = duck.GetComponentsInChildren<Collider2D>(); duckBody = duck.GetComponent<Rigidbody2D>(); }
    }

    // Jeden Physik-Schritt prüfen: von unten dagegen gesprungen? Mit Dash/Sturzflug berührt?
    void FixedUpdate()
    {
        if (broken || !duck) return;

        // von unten: Ente bewegt sich nach oben (Sprung oder Dash) – kurz merken, weil der Kopfstoß das Tempo sofort auf 0 setzt
        bool goingUp = duckBody && duckBody.linearVelocity.y > 0.5f || duck.IsDashing && duck.DashDirection.y > 0.5f;
        if (breakFromBelow && goingUp) upGrace = 0.1f; else upGrace -= Time.fixedDeltaTime;
        if (breakFromBelow && upGrace > 0f && duckBody && duckBody.position.y < Bottom() && TouchesDuck()) { Break(); return; }

        // Dash/Sturzflug: kurz nachwirken lassen, der Dash endet oft genau im Moment des Aufpralls
        if ((breakByDash && duck.IsDashing) || (breakByDownDash && duck.IsDownDashing)) attackGrace = 0.1f;
        else attackGrace -= Time.fixedDeltaTime;
        if (attackGrace > 0f && TouchesDuck()) Break();
    }

    // Verdeckung nach dem Zerbrechen weich ausblenden
    void Update()
    {
        if (revealTimer < 0f) return;
        revealTimer += Time.deltaTime;
        float k = Mathf.Clamp01(revealTimer / Mathf.Max(0.01f, revealTime));
        for (int i = 0; i < revealOnBreak.Length; i++)
        {
            var sr = revealOnBreak[i];
            if (!sr) continue;
            Color c = sr.color;
            c.a = revealAlpha[i] * (1f - k);
            sr.color = c;
            if (k >= 1f) sr.enabled = false;
        }
        if (k >= 1f) revealTimer = -1f;
    }

    // =====================================================================
    // Zerbrechen
    // =====================================================================

    // Vom Sturzflug der Ente beim Aufprall aufgerufen. true = ist zerbrochen
    public bool BreakFromDownDash()
    {
        if (broken || !breakByDownDash) return false;
        Break();
        return true;
    }

    // Kaputtmachen: Collider und Bild weg, Ton, Wackeln, Bruchstücke, Verdeckung ausblenden
    public void Break()
    {
        if (broken) return;
        broken = true;

        foreach (var c in wallColliders) c.enabled = false;
        foreach (var s in sprites) s.enabled = false;

        SoundFX.Play(breakSound);
        TutorialHint.Raise(breakByDownDash && !breakByDash ? "BodenKaputt" : "WandKaputt"); // für den Höhlen-Hinweis
        if (breakEffect) Instantiate(breakEffect, transform.position, Quaternion.identity);
        CameraFollow.Shake(shakeStrength, shakeDuration);
        if (hitStop > 0f) GameFeel.HitStop(hitStop);
        SpawnDebris();

        if (revealOnBreak != null && revealOnBreak.Length > 0)
        {
            revealAlpha = new float[revealOnBreak.Length];
            for (int i = 0; i < revealOnBreak.Length; i++) if (revealOnBreak[i]) revealAlpha[i] = revealOnBreak[i].color.a;
            revealTimer = 0f;
        }
    }

    // Bruchstücke von der Ente weg fliegen lassen (verblassen und löschen sich selbst)
    void SpawnDebris()
    {
        if (debrisSprites == null || debrisSprites.Length == 0) return;
        Bounds b = sprites.Length > 0 ? sprites[0].bounds : new Bounds(transform.position, Vector3.one);
        float away = duck && duck.transform.position.x < b.center.x ? 1f : -1f;
        int order = sprites.Length > 0 ? sprites[0].sortingOrder + 1 : 0;
        string layer = sprites.Length > 0 ? sprites[0].sortingLayerName : "Default";

        for (int i = 0; i < debrisCount; i++)
        {
            var go = new GameObject("Bruchstueck");
            go.transform.position = new Vector3(Random.Range(b.min.x, b.max.x), Random.Range(b.min.y, b.max.y), transform.position.z);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = debrisSprites[Random.Range(0, debrisSprites.Length)];
            sr.sortingLayerName = layer;
            sr.sortingOrder = order;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 2.5f;
            rb.linearVelocity = new Vector2(away * Random.Range(0.3f, 1f), Random.Range(0.4f, 1f)) * debrisSpeed;
            rb.angularVelocity = Random.Range(-540f, 540f);
            go.AddComponent<FadeAndDestroy>().life = debrisLife * Random.Range(0.7f, 1.2f);
        }
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Berührt die Ente die Wand (oder ist ganz nah dran)?
    bool TouchesDuck()
    {
        foreach (var w in wallColliders)
        {
            if (!w.enabled) continue;
            foreach (var d in duckColliders)
            {
                if (!d || d.isTrigger || !d.enabled) continue;
                var dist = w.Distance(d);
                if (dist.isValid && dist.distance <= touchDistance) return true;
            }
        }
        return false;
    }

    // Unterkante der Wand (darunter = Ente kommt von unten)
    float Bottom()
    {
        float y = float.MaxValue;
        foreach (var w in wallColliders) if (w.enabled) y = Mathf.Min(y, w.bounds.min.y);
        return y;
    }
}

// FadeAndDestroy: kleiner Helfer – blendet ein Sprite in der zweiten Hälfte seiner Lebenszeit aus und löscht es dann.
// Wird per Code angehängt (Bruchstücke).
public class FadeAndDestroy : MonoBehaviour
{
    public float life = 1f;
    float t;
    SpriteRenderer sr;

    // Sprite holen
    void Awake() => sr = GetComponent<SpriteRenderer>();

    // Altern, ausblenden, am Ende löschen
    void Update()
    {
        t += Time.deltaTime;
        if (sr)
        {
            Color c = sr.color;
            c.a = 1f - Mathf.Clamp01((t - life * 0.5f) / (life * 0.5f));
            sr.color = c;
        }
        if (t >= life) Destroy(gameObject);
    }
}