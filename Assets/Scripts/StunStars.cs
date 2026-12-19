using UnityEngine;

// StunStars: Sterne, die wie im Cartoon um den Kopf kreisen (für betäubte Gegner).
// Vorne sind sie groß und vor dem Gegner, hinten kleiner und dahinter.
// Aufbau: leeres Objekt, dieses Skript drauf, Stern-Bild eintragen, als Prefab speichern und bei den Gegnern als "Stun Effect" eintragen.
public class StunStars : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Bild eines Sterns")]
    public Sprite starSprite;
    [Tooltip("Anzahl der Sterne")]
    public int count = 3;
    [Tooltip("Größe des Kreises (X = Breite, Y = Höhe). Flach = sieht aus wie ein Ring um den Kopf")]
    public Vector2 radius = new Vector2(0.35f, 0.1f);
    [Tooltip("Geschwindigkeit in Grad pro Sekunde")]
    public float speed = 300f;
    [Tooltip("Größe der Sterne (1 = Originalgröße des Bildes)")]
    public float starScale = 1f;
    [Tooltip("Wie schnell sich jeder Stern um sich selbst dreht")]
    public float selfSpin = 180f;
    [Tooltip("Färbung der Sterne")]
    public Color color = Color.white;
    [Tooltip("Order in Layer: Sterne vorne (vor dem Gegner) und hinten (dahinter)")]
    public int frontOrder = 6;
    public int backOrder = 4;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    SpriteRenderer[] stars;

    // =====================================================================
    // Unity
    // =====================================================================

    // Sterne sofort anlegen und gleich richtig hinsetzen (sonst ist im ersten Bild ein Stern riesig zu sehen)
    void Awake()
    {
        // ein Sprite direkt auf dem Prefab (z. B. als Vorschau) nicht anzeigen
        var own = GetComponent<SpriteRenderer>();
        if (own) own.enabled = false;

        stars = new SpriteRenderer[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Star" + i);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = starSprite;
            sr.color = color;
            go.transform.localScale = Vector3.zero;
            stars[i] = sr;
        }
        Update();
    }

    // Sterne im flachen Kreis bewegen; vorne groß und davor, hinten kleiner, blasser und dahinter
    void Update()
    {
        if (stars == null) return;

        for (int i = 0; i < stars.Length; i++)
        {
            float a = (Time.time * speed + i * 360f / stars.Length) * Mathf.Deg2Rad;
            float sin = Mathf.Sin(a);
            bool front = sin < 0f; // untere Hälfte des Kreises = vorne

            var t = stars[i].transform;
            t.localPosition = new Vector3(Mathf.Cos(a) * radius.x, sin * radius.y, 0f);
            float s = starScale * (front ? 1f : 0.7f);
            t.localScale = new Vector3(s, s, 1f);
            t.localRotation = Quaternion.Euler(0f, 0f, Time.time * selfSpin + i * 40f);

            stars[i].sortingOrder = front ? frontOrder : backOrder;
            Color c = color;
            c.a *= front ? 1f : 0.7f;
            stars[i].color = c;
        }
    }
}