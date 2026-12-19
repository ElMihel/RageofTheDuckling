using System.Collections.Generic;
using UnityEngine;

// BackgroundBirds: kleine Vögel, die ab und zu im Hintergrund vorbeifliegen (einzeln oder als kleiner Schwarm).
// Sie tauchen knapp außerhalb des Bildes auf, fliegen quer durch und verschwinden auf der anderen Seite.
// Aufbau: leeres Objekt "Hintergrund-Vögel" in die Szene, dieses Skript drauf, Flügel-Bilder bei "Frames" reinziehen.
// Läuft NACH Kamera und Parallax (sonst zittern die Vögel), aber VOR der Pixel-Kamera.
[DefaultExecutionOrder(9000)]
public class BackgroundBirds : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Bilder")]
    [Tooltip("Flügelschlag-Bilder in der Reihenfolge, in der sie abgespielt werden (z. B. Flügel oben → Mitte → unten → Mitte)")]
    public Sprite[] frames;
    [Tooltip("Bild beim Gleiten (Flügel ausgebreitet). Leer = erstes Bild")]
    public Sprite glideFrame;
    [Tooltip("Bilder pro Sekunde beim Flattern")]
    public float flapFps = 10f;
    [Range(0f, 1f), Tooltip("Wie oft sie zwischendurch gleiten statt flattern (0 = nie, 1 = fast immer)")]
    public float glideChance = 0.4f;

    [Header("Aussehen")]
    [Tooltip("Größe eines Vogels (Höhe in Einheiten), von / bis")]
    public Vector2 size = new Vector2(0.15f, 0.25f);
    [Tooltip("Farbe (dunkel + leicht durchsichtig wirkt weit weg)")]
    public Color color = new Color(0.15f, 0.2f, 0.25f, 0.8f);
    public string sortingLayer = "Default";
    [Tooltip("Hinter Bäumen/Boden, aber vor dem Himmel")]
    public int orderInLayer = -50;

    [Header("Wann")]
    [Tooltip("Sekunden zwischen zwei Vogel-Durchflügen (von / bis)")]
    public Vector2 interval = new Vector2(6f, 15f);
    [Tooltip("Wie viele Vögel pro Durchflug (von / bis)")]
    public Vector2Int flockSize = new Vector2Int(1, 4);

    [Header("Flug")]
    [Tooltip("Höhe im Bild: 0 = unterer Bildrand, 1 = oberer Bildrand (von / bis)")]
    public Vector2 screenHeight = new Vector2(0.6f, 0.9f);
    [Tooltip("Fluggeschwindigkeit in Einheiten pro Sekunde (von / bis)")]
    public Vector2 speed = new Vector2(1.5f, 3f);
    [Tooltip("Leichtes Auf und Ab beim Fliegen (Einheiten)")]
    public float bob = 0.08f;
    [Range(0f, 1f), Tooltip("Wie stark die Vögel mit der Kamera mitwandern (1 = kleben am Bild, 0.9 = weit weg im Hintergrund)")]
    public float followCamera = 1f;
    [Tooltip("Am besten: deine Himmel-Ebene (das Objekt mit Parallax) hier reinziehen.\n" +
             "Dann kleben die Vögel genau am Himmel und bewegen sich exakt wie er – Follow Camera wird dann ignoriert.")]
    public Transform skyLayer;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // Ein Vogel und sein Flugzustand
    class Bird
    {
        public Transform t;
        public SpriteRenderer sr;
        public Vector2 skyPos;     // Position relativ zum "Himmel"
        public float dir, speed, frameTime, bobPhase, glideTimer, flapTimer;
    }

    readonly List<Bird> birds = new List<Bird>();
    Camera cam;
    float timer;

    // =====================================================================
    // Unity
    // =====================================================================

    // Kamera holen, erster Durchflug nach kurzer Wartezeit
    void Start()
    {
        cam = Camera.main;
        timer = Random.Range(1f, interval.y * 0.5f); // erster Durchflug nicht sofort, aber auch nicht ewig
    }

    // Der "Himmel" wandert mit der Kamera mit (wie eine Parallax-Ebene)
    Vector2 Anchor => skyLayer ? (Vector2)skyLayer.position
                    : cam ? (Vector2)cam.transform.position * followCamera : Vector2.zero;

    // Jedes Bild: neue Vögel losschicken, alle bewegen und animieren, Vögel außerhalb des Bildes löschen
    void LateUpdate()
    {
        if (!cam) { cam = Camera.main; if (!cam) return; }
        if (frames == null || frames.Length == 0) return;

        timer -= Time.deltaTime;
        if (timer <= 0f)
        {
            SpawnFlock();
            timer = Random.Range(interval.x, interval.y);
        }

        float halfW = cam.orthographicSize * cam.aspect;
        Vector2 anchor = Anchor;
        for (int i = birds.Count - 1; i >= 0; i--)
        {
            var b = birds[i];
            b.skyPos.x += b.dir * b.speed * Time.deltaTime;
            b.bobPhase += Time.deltaTime * 2f;

            // flattern oder gleiten
            if (b.glideTimer > 0f)
            {
                b.glideTimer -= Time.deltaTime;
                b.sr.sprite = glideFrame ? glideFrame : frames[0];
            }
            else
            {
                b.frameTime += Time.deltaTime * flapFps;
                b.sr.sprite = frames[(int)b.frameTime % frames.Length];
                b.flapTimer -= Time.deltaTime;
                if (b.flapTimer <= 0f)
                {
                    if (Random.value < glideChance) b.glideTimer = Random.Range(0.5f, 1.5f);
                    b.flapTimer = Random.Range(0.8f, 2f);
                }
            }

            Vector2 pos = anchor + b.skyPos + Vector2.up * Mathf.Sin(b.bobPhase) * bob;
            b.t.position = new Vector3(pos.x, pos.y, transform.position.z);

            // aus dem Bild raus = weg
            float camX = cam.transform.position.x;
            if ((b.dir > 0f && pos.x > camX + halfW + 2f) || (b.dir < 0f && pos.x < camX - halfW - 2f))
            {
                Destroy(b.t.gameObject);
                birds.RemoveAt(i);
            }
        }
    }

    // =====================================================================
    // Vögel losschicken
    // =====================================================================

    // Einen Schwarm (1 oder mehr Vögel in lockerer Keil-Form) knapp außerhalb des Bildes starten
    void SpawnFlock()
    {
        float halfH = cam.orthographicSize;
        float halfW = halfH * cam.aspect;
        Vector2 camPos = cam.transform.position;
        Vector2 anchor = Anchor;

        float dir = Random.value < 0.5f ? 1f : -1f;
        float spd = Random.Range(speed.x, speed.y);
        float y = camPos.y - halfH + Random.Range(screenHeight.x, screenHeight.y) * halfH * 2f;
        float startX = camPos.x - dir * (halfW + 0.5f); // knapp außerhalb vom Bild
        int count = Random.Range(flockSize.x, flockSize.y + 1);

        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Vogel");
            go.transform.SetParent(transform, true);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = frames[0];
            sr.color = color;
            sr.sortingLayerName = sortingLayer;
            sr.sortingOrder = orderInLayer;
            sr.flipX = dir < 0f; // Bilder schauen nach rechts

            // auf die gewünschte Höhe skalieren
            float h = sr.sprite.bounds.size.y;
            float s = h > 0f ? Random.Range(size.x, size.y) / h : 1f;
            go.transform.localScale = Vector3.one * s;

            // Schwarm: leicht versetzt hinter dem ersten (lockere Keil-Form)
            Vector2 offset = new Vector2(-dir * i * Random.Range(0.35f, 0.6f), (i % 2 == 0 ? 1f : -1f) * i * Random.Range(0.08f, 0.18f));
            Vector2 world = new Vector2(startX, y) + offset;

            birds.Add(new Bird
            {
                t = go.transform,
                sr = sr,
                skyPos = world - anchor,
                dir = dir,
                speed = spd * Random.Range(0.95f, 1.05f),
                frameTime = Random.Range(0f, frames.Length),   // nicht alle im Gleichtakt
                bobPhase = Random.Range(0f, 6.3f),
                flapTimer = Random.Range(0.5f, 2f),
            });
        }
    }

    // Rechtsklick auf die Komponente im Play Mode: sofort einen Schwarm losschicken
    [ContextMenu("Jetzt Vögel losschicken (Test)")]
    void TestSpawn()
    {
        if (Application.isPlaying && cam) SpawnFlock();
    }
}