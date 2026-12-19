using UnityEngine;

// Sparkle: Glitzer-Effekt aus kleinen Sternchen. Zwei Arten:
//  - Loop an:  funkelt dauerhaft um das Objekt herum (z. B. als Kind der goldenen Feder, damit man sie sieht)
//  - Loop aus: einmaliger Glitzer-Ausbruch, danach löscht sich das Objekt selbst (z. B. als "Collect Effect")
// Ohne eigenes Bild wird automatisch ein kleiner Pixel-Stern erzeugt.
// Aufbau: als Kind-Objekt anlegen (Loop an) bzw. als Prefab für einen Effekt speichern (Loop aus).
public class Sparkle : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Eigenes Sternchen-Bild. Leer = automatischer Pixel-Stern")]
    public Sprite sparkleSprite;
    [Tooltip("Zufällig eine dieser Farben pro Sternchen")]
    public Color[] colors = { new Color(1f, 0.85f, 0.25f), Color.white, new Color(1f, 0.95f, 0.6f) };
    [Tooltip("Größe der Sternchen in Einheiten (von / bis)")]
    public Vector2 size = new Vector2(0.05f, 0.1f);
    [Tooltip("Wie lange ein Sternchen lebt")]
    public float life = 0.5f;
    [Tooltip("Reihenfolge relativ zum Bild des Eltern-Objekts (z. B. der Feder): +1 = knapp davor.\n" +
             "So verdeckt alles, was vor der Feder liegt (z. B. eine Höhlenwand), auch das Glitzern.")]
    public int orderOffset = 1;

    [Header("Dauerhaft funkeln")]
    [Tooltip("An: dauerhaft funkeln. Aus: einmaliger Ausbruch, danach löscht sich das Objekt")]
    public bool loop = true;
    [Tooltip("Sternchen pro Sekunde")]
    public float rate = 4.9f;
    [Tooltip("In diesem Umkreis erscheinen sie")]
    public float radius = 0.38f;

    [Header("Einmaliger Ausbruch (Loop aus)")]
    [Tooltip("So viele Sternchen beim Ausbruch")]
    public int burstCount = 14;
    [Tooltip("Wie schnell sie nach außen fliegen")]
    public float burstSpeed = 3.5f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static Sprite generated; // automatischer Pixel-Stern
    float spawnTimer;

    // =====================================================================
    // Unity
    // =====================================================================

    // Ausbruch (Loop aus): alle Sternchen auf einmal nach außen schießen, dann sich selbst löschen
    void Start()
    {
        if (loop) return;
        for (int i = 0; i < burstCount; i++)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            Spawn((Vector2)transform.position + dir * 0.1f, dir * burstSpeed * Random.Range(0.5f, 1f), false);
        }
        Destroy(gameObject, life * 1.3f + 0.1f);
    }

    // Dauerhaft funkeln (Loop an): regelmäßig neue Sternchen im Umkreis
    void Update()
    {
        if (!loop) return;
        spawnTimer += Time.deltaTime * rate;
        while (spawnTimer >= 1f)
        {
            spawnTimer -= 1f;
            Spawn((Vector2)transform.position + Random.insideUnitCircle * radius, Vector2.zero, true);
        }
    }

    // =====================================================================
    // Sternchen
    // =====================================================================

    // Ein Sternchen erzeugen (attach = mit dem Objekt mitwandern)
    void Spawn(Vector2 pos, Vector2 velocity, bool attach)
    {
        var go = new GameObject("Sternchen");
        go.transform.position = new Vector3(pos.x, pos.y, transform.position.z);
        // beim Funkeln mitwandern (z. B. mit der schwebenden Feder), beim Ausbruch frei fliegen
        go.transform.localScale = Vector3.zero; // klein starten, sonst ist es im ersten Bild riesig
        if (attach) go.transform.SetParent(transform, true);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sparkleSprite ? sparkleSprite : GetGenerated();
        sr.color = colors.Length > 0 ? colors[Random.Range(0, colors.Length)] : Color.white;
        ApplySorting(sr);
        var p = go.AddComponent<SparkleParticle>();
        p.life = life * Random.Range(0.7f, 1.2f);
        p.velocity = velocity;
        p.maxSize = Random.Range(size.x, size.y);
        p.spin = Random.Range(-180f, 180f);
    }

    // Gleiche Sortier-Ebene wie das Bild des Eltern-Objekts, knapp davor (ohne Eltern-Bild: weit vorne)
    void ApplySorting(SpriteRenderer sr)
    {
        var owner = GetComponent<SpriteRenderer>();
        if (!owner && transform.parent) owner = transform.parent.GetComponentInParent<SpriteRenderer>();
        if (owner)
        {
            sr.sortingLayerID = owner.sortingLayerID;
            sr.sortingOrder = owner.sortingOrder + orderOffset;
        }
        else sr.sortingOrder = 60 + orderOffset;
    }

    // Kleiner 7x7-Pixelstern, einmal erzeugt
    static Sprite GetGenerated()
    {
        if (generated) return generated;
        var tex = new Texture2D(7, 7, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var clear = new Color(0, 0, 0, 0);
        for (int x = 0; x < 7; x++) for (int y = 0; y < 7; y++) tex.SetPixel(x, y, clear);
        for (int i = 0; i < 7; i++) { tex.SetPixel(3, i, Color.white); tex.SetPixel(i, 3, Color.white); }
        tex.SetPixel(2, 2, Color.white); tex.SetPixel(4, 4, Color.white);
        tex.SetPixel(2, 4, Color.white); tex.SetPixel(4, 2, Color.white);
        tex.Apply();
        generated = Sprite.Create(tex, new Rect(0, 0, 7, 7), new Vector2(0.5f, 0.5f), 7f); // 1 Einheit groß, Größe kommt über die Skalierung
        return generated;
    }
}

// SparkleParticle: ein einzelnes Sternchen – aufploppen, kleiner werden, verschwinden. Wird per Code angehängt.
public class SparkleParticle : MonoBehaviour
{
    public float life = 0.5f, maxSize = 0.2f, spin;
    public Vector2 velocity;
    float t;

    // Wachsen und schrumpfen, drehen, fliegen und abbremsen, am Ende löschen
    void Update()
    {
        t += Time.deltaTime;
        float k = t / life;
        if (k >= 1f) { Destroy(gameObject); return; }
        float s = k < 0.25f ? k / 0.25f : 1f - (k - 0.25f) / 0.75f; // schnell auf, langsam zu
        float parentScale = transform.parent ? Mathf.Max(0.0001f, Mathf.Abs(transform.parent.lossyScale.x)) : 1f;
        transform.localScale = Vector3.one * maxSize * s / parentScale;
        transform.Rotate(0f, 0f, spin * Time.deltaTime);
        transform.position += (Vector3)(velocity * Time.deltaTime);
        velocity *= 1f - Mathf.Clamp01(6f * Time.deltaTime); // abbremsen
    }
}