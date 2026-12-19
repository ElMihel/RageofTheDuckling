using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// HeartBar: Herzleiste oben links. Zeigt so viele Herzen, wie die Ente "Max Hearts" hat.
// Verliert die Ente ein Herz: Herz hüpft kurz und verschwindet (oder wird zum leeren Herz).
// Aufbau: auf ein leeres UI-Objekt in einem Canvas legen.
[RequireComponent(typeof(RectTransform))]
public class HeartBar : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Leer = wird automatisch gefunden.")]
    public DuckController duck;

    [Header("Bilder")]
    [Tooltip("Volles Herz.")]
    public Sprite heartFull;
    [Tooltip("Optional: leeres Herz. Leer lassen = verlorene Herzen verschwinden ganz.")]
    public Sprite heartEmpty;
    [Tooltip("Optional: Behälter/Rahmen, der IMMER hinter jedem Herz liegt. Verlorene Herzen schrumpfen weg und lassen den leeren Behälter zurück.")]
    public Sprite heartContainer;
    [Tooltip("Größe des Behälters im Verhältnis zum Herz (1 = gleich groß).")]
    public float containerScale = 1f;
    [Tooltip("Feines Verschieben des Herzens im Behälter (Pixel).")]
    public Vector2 heartOffset = Vector2.zero;

    [Header("Größe und Abstand (in Bildschirm-Pixeln bei 1920 x 1080)")]
    public float heartSize = 64f;
    public float spacing = 10f;

    [Header("Animation")]
    [Tooltip("So groß wird das Herz kurz beim Verlieren.")]
    public float popScale = 1.5f;
    [Tooltip("So lange dauert das Verschwinden.")]
    public float loseTime = 0.35f;
    [Tooltip("So lange dauert das Wieder-Auftauchen (z. B. nach dem Neustart).")]
    public float gainTime = 0.25f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // Ein Herz der Leiste und sein Animationszustand
    class Heart
    {
        public Image image;
        public GameObject slot; // Behälter (falls vorhanden), Herz liegt darin
        public bool full = true;
        public float anim = -1f; // Fortschritt der Animation (0..1), -1 = keine
        public bool losing;
    }

    readonly List<Heart> hearts = new List<Heart>();
    int lastMax = -1;

    // =====================================================================
    // Unity
    // =====================================================================

    // Ente suchen und Herzen anlegen
    void Start()
    {
        if (!duck) duck = FindFirstObjectByType<DuckController>();
        Build();
    }

    // Im Play-Modus Werte ändern: Herzen neu aufbauen (zum Einstellen)
    void OnValidate() { if (Application.isPlaying) lastMax = -1; }

    // Jedes Frame: Herzen mit den Leben der Ente vergleichen und animieren
    void Update()
    {
        if (!duck) return;
        if (duck.maxHearts != lastMax) Build();

        int current = Mathf.Clamp(duck.Hearts, 0, hearts.Count);
        for (int i = 0; i < hearts.Count; i++)
        {
            var h = hearts[i];
            bool shouldBeFull = i < current;
            if (shouldBeFull != h.full)
            {
                h.full = shouldBeFull;
                h.losing = !shouldBeFull;
                h.anim = 0f;
            }
            Animate(h);
        }
    }

    // =====================================================================
    // Herzen
    // =====================================================================

    // Für jedes Max-Herz ein Bild nebeneinander anlegen (alte vorher löschen)
    void Build()
    {
        foreach (var h in hearts) if (h.image) Destroy(h.slot ? h.slot : h.image.gameObject);
        hearts.Clear();
        if (!duck) return;
        lastMax = duck.maxHearts;

        for (int i = 0; i < duck.maxHearts; i++)
        {
            Vector2 pos = new Vector2(heartSize * 0.5f + i * (heartSize + spacing), -heartSize * 0.5f);
            Transform parent = transform;
            GameObject slot = null;

            // Behälter dahinter (bleibt immer stehen)
            if (heartContainer)
            {
                slot = new GameObject("Behälter " + (i + 1), typeof(RectTransform), typeof(Image));
                slot.transform.SetParent(transform, false);
                var srt = (RectTransform)slot.transform;
                srt.anchorMin = srt.anchorMax = new Vector2(0f, 1f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = Vector2.one * heartSize * containerScale;
                srt.anchoredPosition = pos;
                var simg = slot.GetComponent<Image>();
                simg.sprite = heartContainer;
                simg.preserveAspect = true;
                simg.raycastTarget = false;
                parent = slot.transform;
            }

            var go = new GameObject("Herz " + (i + 1), typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            if (slot)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); // mittig im Behälter
                rt.anchoredPosition = heartOffset;
            }
            else
            {
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); // oben links
                rt.anchoredPosition = pos + heartOffset;
            }
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(heartSize, heartSize);
            var img = go.GetComponent<Image>();
            img.sprite = heartFull;
            img.preserveAspect = true;
            img.raycastTarget = false;
            hearts.Add(new Heart { image = img, slot = slot });
        }
    }

    // Verlieren: aufploppen, wackeln, schrumpfen. Zurückbekommen: klein anfangen, kurz zu groß, dann normal
    void Animate(Heart h)
    {
        var rt = h.image.rectTransform;
        if (h.anim < 0f)
        {
            rt.localScale = Vector3.one;
            ShowState(h, h.full, 1f);
            return;
        }

        // unskalierte Zeit: läuft auch während des Hit-Stops
        float duration = h.losing ? loseTime : gainTime;
        h.anim += duration > 0f ? Time.unscaledDeltaTime / duration : 1f;
        float t = Mathf.Clamp01(h.anim);

        if (h.losing)
        {
            float scale = t < 0.3f ? Mathf.Lerp(1f, popScale, t / 0.3f) : Mathf.Lerp(popScale, 0.2f, (t - 0.3f) / 0.7f);
            rt.localScale = Vector3.one * scale;
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 40f) * 15f * (1f - t));
            ShowState(h, true, 1f - Mathf.Clamp01((t - 0.3f) / 0.7f));
        }
        else
        {
            float scale = t < 0.7f ? Mathf.Lerp(0.2f, 1.2f, t / 0.7f) : Mathf.Lerp(1.2f, 1f, (t - 0.7f) / 0.3f);
            rt.localScale = Vector3.one * scale;
            rt.localRotation = Quaternion.identity;
            ShowState(h, true, 1f);
        }

        if (h.anim >= 1f)
        {
            h.anim = -1f;
            rt.localRotation = Quaternion.identity;
        }
    }

    // Volles Herz (mit Sichtbarkeit alpha), leeres Herz oder gar nichts anzeigen
    void ShowState(Heart h, bool showFull, float alpha)
    {
        var img = h.image;
        if (showFull && (h.full || h.anim >= 0f) && alpha > 0.01f)
        {
            img.sprite = heartFull;
            img.enabled = true;
            img.color = new Color(1f, 1f, 1f, alpha);
        }
        else if (heartEmpty && !heartContainer) // mit Behälter: einfach leer lassen, der Behälter ist ja da
        {
            img.sprite = heartEmpty;
            img.enabled = true;
            img.color = Color.white;
        }
        else
        {
            img.enabled = false;
        }
    }
}