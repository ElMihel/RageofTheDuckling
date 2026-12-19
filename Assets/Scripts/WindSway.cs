using System.Collections.Generic;
using UnityEngine;

// WindSway: lässt Gräser, Pflanzen, Blumen usw. leicht im Wind wippen.
// Aufbau: auf ein Eltern-Objekt legen (z. B. "Pflanzen") – dann wippen ALLE Kinder mit Sprite Renderer.
// Oder direkt auf eine einzelne Pflanze.
// Gekippt wird immer um die UNTERKANTE des Bildes (die Pflanze bleibt also am Boden "festgewachsen"),
// egal wo der Pivot des Sprites liegt.
// Objekte mit Collider werden übersprungen (Plattformen sollen nicht wackeln).
public class WindSway : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Wind")]
    [Tooltip("Wie weit die Pflanzen höchstens kippen (Grad)")]
    public float strength = 4f;
    [Tooltip("Wie schnell sie wippen")]
    public float speed = 1.2f;
    [Range(0f, 1f), Tooltip("Wind kommt eher aus einer Richtung (0 = gleichmäßig hin und her, 1 = immer zur gleichen Seite gedrückt)")]
    public float windLean = 0.3f;
    [Tooltip("Windböen laufen als Welle durchs Level (wie schnell sich die Welle seitlich bewegt). 0 = alle wippen unabhängig")]
    public float gustTravel = 0.15f;

    [Header("Ente streift durch")]
    [Tooltip("Pflanzen werden zur Seite gedrückt, wenn die Ente durchläuft")]
    public bool reactToDuck = true;
    [Tooltip("So nah muss die Ente sein (Einheiten)")]
    public float duckRadius = 0.8f;
    [Tooltip("So weit werden sie dann weggedrückt (Grad)")]
    public float duckPush = 18f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // Eine wippende Pflanze mit ihrer Ausgangslage
    class Plant
    {
        public Transform t;
        public Vector3 startPos;  // lokal (im Eltern-Objekt) – so funktioniert es auch auf Parallax-Ebenen
        public Quaternion startRot;
        public Vector3 root;      // Unterkante des Bildes (Drehpunkt), lokal
        public float rootWorldX;  // für die Böen-Welle
        public float seed;        // Zufallswert, damit nicht alle gleich wippen
        public float push, pushVel; // Wegdrücken durch die Ente (Feder)
        public float height;
    }

    readonly List<Plant> plants = new List<Plant>();
    Transform duck;

    // =====================================================================
    // Unity
    // =====================================================================

    // Alle Pflanzen sammeln (ohne Collider, ohne Teile anderer Pflanzen) und die Ente suchen
    void Start()
    {
        foreach (var sr in GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr.GetComponentInParent<Collider2D>()) continue; // Plattformen o. Ä. nicht bewegen
            if (HasSpriteParent(sr.transform)) continue;        // Teil einer anderen Pflanze: wippt mit dieser mit
            var b = sr.bounds;
            var parent = sr.transform.parent;
            Vector3 rootW = new Vector3(b.center.x, b.min.y, sr.transform.position.z);
            plants.Add(new Plant
            {
                t = sr.transform,
                startPos = sr.transform.localPosition,
                startRot = sr.transform.localRotation,
                root = parent ? parent.InverseTransformPoint(rootW) : rootW,
                rootWorldX = rootW.x,
                seed = Random.Range(0f, 100f),
                height = Mathf.Max(0.1f, b.size.y),
            });
        }
        var d = FindFirstObjectByType<DuckController>();
        if (d) duck = d.transform;
    }

    // Jedes Bild: Wind-Winkel + Wegdrücken durch die Ente berechnen und um die Unterkante drehen
    void Update()
    {
        float time = Time.time * speed;
        Vector2 duckPos = duck ? (Vector2)duck.position : new Vector2(99999f, 99999f);
        float dt = Time.deltaTime;

        foreach (var p in plants)
        {
            if (!p.t) continue;

            // Wind: weiches Rauschen + Welle, die durchs Level läuft
            float wave = Mathf.PerlinNoise(time * 0.8f - p.rootWorldX * gustTravel, p.seed * 0.01f) * 2f - 1f;
            float flutter = Mathf.Sin(time * 3.1f + p.seed) * 0.25f;
            float angle = (wave + flutter + windLean) * strength / (1f + windLean);

            // kleine Pflanzen etwas mehr, große etwas weniger (wirkt natürlicher)
            angle *= Mathf.Lerp(1.3f, 0.8f, Mathf.Clamp01(p.height / 2f));

            // Ente streift durch: zur Seite drücken, dann federnd zurück
            if (reactToDuck)
            {
                Vector3 rw = p.t.parent ? p.t.parent.TransformPoint(p.root) : p.root; // Pflanze bewegt sich evtl. mit Parallax
                float dx = rw.x - duckPos.x;
                float dy = duckPos.y - rw.y;
                float target = 0f;
                if (Mathf.Abs(dx) < duckRadius && dy > -0.3f && dy < p.height + 0.3f)
                    target = -Mathf.Sign(dx) * duckPush * (1f - Mathf.Abs(dx) / duckRadius);
                // Feder: drückt schnell weg, schwingt weich zurück
                p.pushVel += ((target - p.push) * 60f - p.pushVel * 8f) * dt;
                p.push += p.pushVel * dt;
                angle += p.push;
            }

            // um die Unterkante drehen
            var rot = Quaternion.Euler(0f, 0f, angle);
            p.t.localPosition = p.root + rot * (p.startPos - p.root);
            p.t.localRotation = rot * p.startRot;
        }
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Liegt zwischen diesem Objekt und dem Skript-Objekt schon ein Bild? Dann nicht doppelt drehen.
    bool HasSpriteParent(Transform t)
    {
        if (t == transform) return false;
        for (var p = t.parent; p != null; p = p.parent)
        {
            if (p.GetComponent<SpriteRenderer>()) return true;
            if (p == transform) break;
        }
        return false;
    }
}