using System.Collections.Generic;
using UnityEngine;

// Spiegelt alle Sprites dieses Objekts (und seiner Kinder) an der Wasserlinie.
// Auf Bäume, Hügel, Ente, Kröte ... legen. Das Spiegelbild bewegt sich live mit.
// Braucht ein Material mit dem Shader "RageOfTheDuckling/WaterReflection".
[DefaultExecutionOrder(200)] // nach Kamera und Parallax
public class WaterReflection : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Leeres Objekt genau an der Wasser-Oberkante (am besten Kind des Wassers, damit es mitwandert).")]
    public Transform waterLine;
    [Tooltip("Ist Water Line leer (z. B. im Prefab), wird beim Start ein Objekt mit diesem Namen gesucht, z. B. 'WaterLineFront'.")]
    public string findWaterLineByName = "";
    [Tooltip("Material mit dem Shader 'RageOfTheDuckling/WaterReflection'.")]
    public Material reflectionMaterial;
    [Tooltip("An: Spiegelbild klebt in der Höhe fest am Wasser (für Hintergrund: Bäume, Hügel, Wolken).\nAus: Spiegelbild folgt live der Höhe des Originals (für Figuren, die springen).")]
    public bool lockToWater = true;

    [Header("Aussehen")]
    [Tooltip("Färbung des Spiegelbilds. Alpha = wie deutlich es zu sehen ist.")]
    public Color tint = new Color(0.6f, 0.8f, 0.9f, 0.55f);
    [Tooltip("Wie stark die Wellen das Bild verschieben (in Bild-Pixeln).")]
    public float waveStrength = 3f;
    [Tooltip("Wie dicht die Wellen liegen.")]
    public float waveDensity = 18f;
    [Tooltip("Wie schnell die Wellen laufen.")]
    public float waveSpeed = 2f;
    [Tooltip("Nach so vielen Einheiten unter der Wasserlinie ist das Spiegelbild ganz verschwunden.")]
    public float fadeLength = 3f;
    [Range(0.3f, 1f), Tooltip("Spiegelbild etwas flacher als das Original (wirkt natürlicher).")]
    public float squash = 0.85f;
    [Range(0f, 1f), Tooltip("Wie weit unter der Wasserlinie das Spiegelbild liegt. 1 = echt (so tief wie das Original darüber ist), 0.3 = viel näher an der Wasserlinie.")]
    public float distanceScale = 1f;

    [Header("Reihenfolge")]
    [Tooltip("Order in Layer der Spiegelbilder: über dem Wasser, unter dem Boden.")]
    public int reflectionOrder = -9;
    [Tooltip("Auch Sprites in Kind-Objekten spiegeln (z. B. alle Bäume einer Gruppe).")]
    public bool includeChildren = true;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    class Pair { public SpriteRenderer source; public SpriteRenderer copy; public float startOffset; }
    readonly List<Pair> pairs = new List<Pair>();
    MaterialPropertyBlock block;

    static readonly int TintId = Shader.PropertyToID("_Tint");
    static readonly int AmpId = Shader.PropertyToID("_WaveAmp");
    static readonly int FreqId = Shader.PropertyToID("_WaveFreq");
    static readonly int SpeedId = Shader.PropertyToID("_WaveSpeed");
    static readonly int WaterId = Shader.PropertyToID("_WaterY");
    static readonly int FadeId = Shader.PropertyToID("_FadeLength");
    static readonly int CutId = Shader.PropertyToID("_CutY");

    // =====================================================================
    // Unity
    // =====================================================================

    // Wasserlinie finden und für jedes Sprite eine Spiegel-Kopie anlegen
    void Start()
    {
        if (!waterLine && !string.IsNullOrEmpty(findWaterLineByName))
        {
            var found = GameObject.Find(findWaterLineByName);
            if (found) waterLine = found.transform;
        }
        if (!waterLine)
        {
            Debug.LogWarning($"{name}: Keine Wasserlinie (Water Line leer und '{findWaterLineByName}' nicht gefunden) – Spiegelung aus.", this);
            enabled = false;
            return;
        }
        if (!reflectionMaterial)
        {
            Debug.LogWarning($"{name}: Kein Reflection Material eingetragen – Spiegelung aus.", this);
            enabled = false;
            return;
        }

        var sources = includeChildren ? GetComponentsInChildren<SpriteRenderer>(true) : GetComponents<SpriteRenderer>();
        foreach (var src in sources)
        {
            var go = new GameObject(src.name + " (Spiegelbild)");
            var copy = go.AddComponent<SpriteRenderer>();
            copy.sharedMaterial = reflectionMaterial;
            copy.sortingLayerID = src.sortingLayerID;
            copy.sortingOrder = reflectionOrder;
            pairs.Add(new Pair { source = src, copy = copy, startOffset = src.transform.position.y - waterLine.position.y });
        }
        block = new MaterialPropertyBlock();
    }

    // Nach allen Bewegungen: jede Kopie an das aktuelle Original anpassen und spiegeln
    void LateUpdate()
    {
        float w = waterLine.position.y;
        for (int i = pairs.Count - 1; i >= 0; i--)
        {
            var p = pairs[i];
            if (p.source == null)
            {
                // Original wurde gelöscht (z. B. Kröte besiegt)
                if (p.copy) Destroy(p.copy.gameObject);
                pairs.RemoveAt(i);
                continue;
            }
            UpdateCopy(p, w);
        }
    }

    // Beim Löschen die Spiegelbilder mit aufräumen
    void OnDestroy()
    {
        foreach (var p in pairs)
            if (p.copy) Destroy(p.copy.gameObject);
    }

    // =====================================================================
    // Spiegeln
    // =====================================================================

    // Bild, Farbe und Größe übernehmen, an der Wasserlinie spiegeln, Shader-Werte setzen
    void UpdateCopy(Pair p, float w)
    {
        var src = p.source;
        var copy = p.copy;
        copy.enabled = src.enabled && src.gameObject.activeInHierarchy && src.sprite != null;
        if (!copy.enabled) return;

        copy.sprite = src.sprite;
        // gekachelte Sprites (z. B. Boden mit Draw Mode Tiled) richtig übernehmen
        if (copy.drawMode != src.drawMode) copy.drawMode = src.drawMode;
        if (src.drawMode != SpriteDrawMode.Simple)
        {
            copy.tileMode = src.tileMode;
            copy.size = src.size;
        }
        copy.flipX = src.flipX;
        copy.flipY = src.flipY;
        copy.color = src.color;

        Transform t = src.transform;
        Vector3 pos = t.position;
        Vector3 s = t.lossyScale;
        float height = lockToWater ? p.startOffset : pos.y - w; // Abstand des Originals über dem Wasser
        // Distance Scale nur, wenn das Original über Wasser ist. Steckt es im Wasser (Schwimmen),
        // wird genau gespiegelt, damit das Spiegelbild direkt an der Wasserlinie beginnt.
        float h = height > 0f ? height * distanceScale : height;
        float copyY = w - h * squash;
        copy.transform.position = new Vector3(pos.x, copyY, pos.z);
        copy.transform.rotation = Quaternion.Euler(0f, 0f, -t.eulerAngles.z);
        copy.transform.localScale = new Vector3(s.x, -s.y * squash, s.z);

        // Teile, die beim Original unter Wasser liegen (z. B. Beine beim Schwimmen), nicht spiegeln
        float cutY = lockToWater ? 100000f : copyY - (w - pos.y) * squash;

        copy.GetPropertyBlock(block);
        block.SetColor(TintId, tint);
        block.SetFloat(AmpId, waveStrength);
        block.SetFloat(FreqId, waveDensity);
        block.SetFloat(SpeedId, waveSpeed);
        block.SetFloat(WaterId, w);
        block.SetFloat(FadeId, fadeLength);
        block.SetFloat(CutId, cutY);
        copy.SetPropertyBlock(block);
    }
}