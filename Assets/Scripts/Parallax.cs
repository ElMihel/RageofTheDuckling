using UnityEngine;

// Parallax-Ebene: bewegt sich langsamer (oder schneller) als die Kamera.
// Auf jede Hintergrund-Ebene legen (Objekt mit Sprite Renderer oder leeres Objekt mit mehreren Sprites darunter).
[DefaultExecutionOrder(100)] // nach der Kamera, sonst ruckelt es
public class Parallax : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Leer = Main Camera.")]
    public Transform cam;

    [Tooltip("Wie stark die Ebene mit der Kamera mitwandert.\n" +
             "1 = bleibt wie festgeklebt am Bildschirm (Himmel)\n" +
             "0.8 = sehr weit weg (Berge)\n" +
             "0.4 = mittlere Ferne (Bäume)\n" +
             "0 = bewegt sich wie das Level\n" +
             "negativ (z. B. -0.3) = Vordergrund, zieht schneller vorbei")]
    [Range(-1f, 1f)] public float factorX = 0.5f;

    [Tooltip("Dasselbe für hoch/runter. Meist kleiner oder gleich wie X.")]
    [Range(-1f, 1f)] public float factorY = 0.5f;

    [Tooltip("Eigene langsame Bewegung, z. B. Wolken im Wind (Einheiten pro Sekunde, negativ = nach links).")]
    public float driftX = 0f;

    [Tooltip("Ebene endlos nebeneinander wiederholen (braucht einen Sprite Renderer auf diesem Objekt).")]
    public bool loopX = false;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    Vector3 startPos, camStart;
    float width;

    // =====================================================================
    // Unity
    // =====================================================================

    // Startpositionen merken; für Endlos-Schleife links und rechts eine Kopie anlegen
    void Start()
    {
        if (!cam && Camera.main) cam = Camera.main.transform;
        startPos = transform.position;
        camStart = cam ? cam.position : Vector3.zero;

        var sr = GetComponent<SpriteRenderer>();
        if (loopX && sr && sr.sprite)
        {
            width = sr.bounds.size.x;
            MakeCopy(sr, -width);
            MakeCopy(sr, width);
        }
    }

    // Nach der Kamera: Ebene passend zur Kamerabewegung verschieben
    void LateUpdate()
    {
        if (!cam) return;
        Vector3 delta = cam.position - camStart;
        Vector3 pos = startPos + new Vector3(delta.x * factorX + driftX * Time.time, delta.y * factorY, 0f);

        if (loopX && width > 0f)
        {
            // ist die Kamera eine ganze Breite weiter, Ebene nachrücken
            float camRel = cam.position.x - pos.x;
            pos.x += Mathf.Floor((camRel + width * 0.5f) / width) * width;
        }
        transform.position = pos;
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Kopie des Sprites als Kind-Objekt mit Abstand offsetX anlegen
    void MakeCopy(SpriteRenderer sr, float offsetX)
    {
        var go = new GameObject(name + " (Kopie)");
        go.transform.SetParent(transform, false);
        // Position relativ, Skalierung des Elternobjekts wird ausgeglichen
        go.transform.localPosition = new Vector3(offsetX / Mathf.Max(transform.lossyScale.x, 0.0001f), 0f, 0f);
        var copy = go.AddComponent<SpriteRenderer>();
        copy.sprite = sr.sprite;
        copy.color = sr.color;
        copy.sharedMaterial = sr.sharedMaterial;
        copy.sortingLayerID = sr.sortingLayerID;
        copy.sortingOrder = sr.sortingOrder;
        copy.flipX = sr.flipX;
        copy.flipY = sr.flipY;
    }
}