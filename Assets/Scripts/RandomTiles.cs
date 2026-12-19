using System.Collections.Generic;
using UnityEngine;

// RandomTiles: legt Hintergrund-Bilder ODER Prefabs (z. B. Baumgruppen) zufällig nebeneinander, bis die Länge erreicht ist.
// Optional mit Dunst davor (wirkt weit weg).
// Aufbau: auf ein leeres Objekt legen (gern zusammen mit dem Parallax-Skript, dort Loop X AUS lassen).
public class RandomTiles : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Bilder oder Prefabs")]
    [Tooltip("Einzelne Bilder, die zufällig aneinandergereiht werden (z. B. Hügel-Streifen).")]
    public Sprite[] sprites;
    [Tooltip("ODER: Prefabs (z. B. Baumgruppen). Sind hier welche eingetragen, werden diese statt der Bilder benutzt.")]
    public GameObject[] prefabs;
    [Tooltip("Nie zweimal dasselbe direkt nebeneinander.")]
    public bool noRepeat = true;
    [Tooltip("Gleiche Zahl = immer dieselbe Reihenfolge. 0 = bei jedem Start anders.")]
    public int seed = 1;

    [Header("Länge und Abstand")]
    [Tooltip("So weit nach links vom Objekt fängt die Reihe an (Einheiten).")]
    public float startOffset = -20f;
    [Tooltip("So lang wird die ganze Reihe (Einheiten). Etwas länger als das Level.")]
    public float length = 600f;
    [Tooltip("Überlappung (positiv) oder Lücke (negativ) zwischen zwei Teilen. Für Streifen etwa 0.1.")]
    public float overlap = 0.1f;
    [Tooltip("Zusätzlicher zufälliger Abstand zwischen zwei Teilen (von - bis, Einheiten). Für Bäume z. B. 0 bis 3.")]
    public Vector2 randomGap = Vector2.zero;

    [Header("Abwechslung")]
    [Tooltip("Teile zufällig spiegeln (links/rechts).")]
    public bool randomFlip = false;
    [Tooltip("Zufällige Größe (von - bis, 1 = Originalgröße). Für Bäume z. B. 0.85 bis 1.1.")]
    public Vector2 randomScale = Vector2.one;

    [Header("Darstellung")]
    [Tooltip("Sorting Layer der Teile")]
    public string sortingLayerName = "Default";
    [Tooltip("Order in Layer. Bei Prefabs bleibt die Reihenfolge innerhalb des Prefabs erhalten (wird draufaddiert).")]
    public int orderInLayer = -10;
    [Tooltip("Färbung (weiß = Originalfarbe). Für weit weg z. B. ein helles Blaugrau.")]
    public Color color = Color.white;
    [Tooltip("Optional: eigenes Material. Leer = Standard.")]
    public Material material;

    [Header("Dunst (statt Transparenz)")]
    [Tooltip("Halb durchsichtiger Dunst VOR den Teilen, nur in deren Form (z. B. Himmelfarbe). Wirkt weit weg, flackert nicht. Alpha 0 = aus.")]
    public Color hazeColor = new Color(0.55f, 0.9f, 1f, 0f);

    // =====================================================================
    // Interne Werte
    // =====================================================================

    const string ContainerName = "Kacheln (automatisch)"; // Eltern-Objekt der erzeugten Reihe

    // =====================================================================
    // Unity
    // =====================================================================

    // Beim Start die Reihe immer frisch erzeugen (damit geänderte Einstellungen sicher gelten)
    void Awake() => Build();

    // =====================================================================
    // Erzeugen
    // =====================================================================

    // Im Inspector: drei Punkte der Komponente -> "Jetzt erzeugen" zeigt die Reihe schon im Editor
    [ContextMenu("Jetzt erzeugen")]
    public void Build()
    {
        Clear();
        bool usePrefabs = prefabs != null && prefabs.Length > 0;
        int count = usePrefabs ? prefabs.Length : (sprites != null ? sprites.Length : 0);
        if (count == 0) return;

        var container = new GameObject(ContainerName).transform;
        container.SetParent(transform, false);

        var rng = seed != 0 ? new System.Random(seed) : new System.Random();
        bool haze = hazeColor.a > 0.001f;
        var pieces = new List<GameObject>();
        float x = startOffset;
        int last = -1, maxOrderOffset = 0, guard = 0;
        float minY = float.MaxValue, maxY = float.MinValue;

        while (x < startOffset + length && guard++ < 5000)
        {
            int index = PickIndex(rng, count, last);
            last = index;
            GameObject piece = usePrefabs ? MakePrefabPiece(index, container, ref maxOrderOffset) : MakeSpritePiece(index, container);
            if (piece == null) continue;

            // zufällig spiegeln und skalieren
            float scale = Mathf.Lerp(randomScale.x, randomScale.y, (float)rng.NextDouble());
            bool flip = randomFlip && rng.NextDouble() < 0.5;
            Vector3 s = piece.transform.localScale * scale;
            if (flip) s.x = -s.x;
            piece.transform.localScale = s;

            // linke Kante genau an x setzen (egal, wo der Pivot liegt)
            piece.transform.localPosition = Vector3.zero;
            if (!LocalBounds(piece, container, out Vector2 bMin, out Vector2 bMax)) { DestroySafe(piece); continue; }
            piece.transform.localPosition = new Vector3(x - bMin.x, 0f, 0f);
            minY = Mathf.Min(minY, bMin.y);
            maxY = Mathf.Max(maxY, bMax.y);

            float gap = Mathf.Lerp(randomGap.x, randomGap.y, (float)rng.NextDouble());
            x += (bMax.x - bMin.x) - overlap + gap;
            pieces.Add(piece);
        }

        if (haze && maxY > minY)
        {
            int hazeOrder = orderInLayer + maxOrderOffset + 1;
            foreach (var p in pieces) AddMasks(p, hazeOrder);
            BuildHaze(container, startOffset, x, minY, maxY, hazeOrder);
        }
    }

    // Ein einzelnes Bild als Teil anlegen
    GameObject MakeSpritePiece(int index, Transform container)
    {
        Sprite sp = sprites[index];
        if (sp == null) return null;
        var go = new GameObject(sp.name);
        go.transform.SetParent(container, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        ApplyLook(sr, orderInLayer);
        return go;
    }

    // Ein Prefab als Teil anlegen; alle Sprites darin bekommen Färbung und Order (Reihenfolge im Prefab bleibt)
    GameObject MakePrefabPiece(int index, Transform container, ref int maxOrderOffset)
    {
        GameObject prefab = prefabs[index];
        if (prefab == null) return null;
        var go = Instantiate(prefab, container);
        go.name = prefab.name;
        // Sorting Groups würden die Reihenfolge überschreiben (Dunst/Order wirken dann nicht) -> in der Kopie entfernen
        foreach (var group in go.GetComponentsInChildren<UnityEngine.Rendering.SortingGroup>(true)) DestroySafe(group);
        var renderers = go.GetComponentsInChildren<SpriteRenderer>(true);
        if (renderers.Length == 0) return go;
        int minOrder = int.MaxValue;
        foreach (var r in renderers) minOrder = Mathf.Min(minOrder, r.sortingOrder);
        foreach (var r in renderers)
        {
            int offset = r.sortingOrder - minOrder;
            maxOrderOffset = Mathf.Max(maxOrderOffset, offset);
            ApplyLook(r, orderInLayer + offset);
        }
        return go;
    }

    // Farbe, Sorting Layer, Order und Material setzen
    void ApplyLook(SpriteRenderer sr, int order)
    {
        sr.color = sr.color * color;
        sr.sortingLayerName = sortingLayerName;
        sr.sortingOrder = order;
        if (material) sr.sharedMaterial = material;
    }

    // Umriss aller Sprites eines Teils, umgerechnet in die Koordinaten der Reihe
    bool LocalBounds(GameObject piece, Transform container, out Vector2 min, out Vector2 max)
    {
        min = new Vector2(float.MaxValue, float.MaxValue);
        max = new Vector2(float.MinValue, float.MinValue);
        bool any = false;
        foreach (var r in piece.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r.sprite == null) continue;
            Bounds b = r.bounds;
            Vector2 a = container.InverseTransformPoint(b.min);
            Vector2 c = container.InverseTransformPoint(b.max);
            min = Vector2.Min(min, Vector2.Min(a, c));
            max = Vector2.Max(max, Vector2.Max(a, c));
            any = true;
        }
        return any;
    }

    // Jeder Sprite eines Teils wird zur Maske: der Dunst erscheint nur in deren Form
    void AddMasks(GameObject piece, int hazeOrder)
    {
        int layerId = SortingLayer.NameToID(sortingLayerName);
        foreach (var r in piece.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r.sprite == null) continue;
            // Maske auf eigenem Kind-Objekt, das genauso gespiegelt ist wie das Bild (Flip X / Flip Y)
            var maskGo = new GameObject("Dunst-Maske");
            maskGo.transform.SetParent(r.transform, false);
            maskGo.transform.localScale = new Vector3(r.flipX ? -1f : 1f, r.flipY ? -1f : 1f, 1f);
            var mask = maskGo.AddComponent<SpriteMask>();
            mask.sprite = r.sprite;
            mask.alphaCutoff = 0.1f;
            // Maske wirkt NUR auf den Dunst dieser Reihe, nicht auf andere Ebenen
            mask.isCustomRangeActive = true;
            mask.frontSortingLayerID = layerId;
            mask.backSortingLayerID = layerId;
            mask.frontSortingOrder = hazeOrder;
            mask.backSortingOrder = hazeOrder - 1;
        }
    }

    // Einen einzigen Dunst-Streifen über die ganze Reihe legen (eine Fläche = kein Flackern)
    void BuildHaze(Transform container, float fromX, float toX, float minY, float maxY, int order)
    {
        var tex = Texture2D.whiteTexture;
        var white = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        var go = new GameObject("Dunst");
        go.transform.SetParent(container, false);
        go.transform.localPosition = new Vector3((fromX + toX) * 0.5f, (minY + maxY) * 0.5f, 0f);
        go.transform.localScale = new Vector3(toX - fromX, maxY - minY, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = white;
        sr.color = hazeColor;
        sr.sortingLayerName = sortingLayerName;
        sr.sortingOrder = order;
        sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
    }

    // Zufälligen Index wählen, auf Wunsch nicht derselbe wie davor
    int PickIndex(System.Random rng, int count, int last)
    {
        if (count == 1 || !noRepeat || last < 0) return rng.Next(count);
        int i = rng.Next(count - 1);
        return i >= last ? i + 1 : i;
    }

    // Im Inspector: drei Punkte der Komponente -> "Löschen" entfernt die erzeugte Reihe
    [ContextMenu("Löschen")]
    public void Clear()
    {
        var old = transform.Find(ContainerName);
        if (old == null) return;
        DestroySafe(old.gameObject);
    }

    // Im Editor sofort löschen, im Spiel normal
    void DestroySafe(Object obj)
    {
        if (Application.isPlaying) Object.Destroy(obj);
        else DestroyImmediate(obj);
    }
}