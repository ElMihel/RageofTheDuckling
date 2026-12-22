using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// ScreenNotice: kurze Meldung, die links am Bildschirmrand reinrutscht, ein paar Sekunden bleibt und wieder rausrutscht.
// Aufruf von überall: ScreenNotice.Show("Goldene Feder gefunden! 1/5");
// Ohne Bild (auch wenn bei "Icon" eins eingetragen ist): ScreenNotice.Show("Text", null, true);
// Bleibt stehen, bis ScreenNotice.Hide() kommt: ScreenNotice.Show("Text", null, true, true);
// Aufbau: optional in die Szene legen (leeres Objekt + dieses Skript), um Schrift, Bilder und Größen einzustellen.
// Liegt keins in der Szene, wird beim ersten Aufruf automatisch eins mit Standardwerten erzeugt.
public class ScreenNotice : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Bilder")]
    [Tooltip("Hintergrund der Meldung (z. B. dein Tafel-Sprite). Leer = dunkles Kästchen")]
    public Sprite background;
    [Tooltip("Kleines Bild links neben dem Text (z. B. die goldene Feder)")]
    public Sprite icon;
    [Tooltip("Schrift. Leer = Standard-Schrift von TextMeshPro")]
    public TMP_FontAsset font;

    [Header("Aussehen")]
    [Tooltip("Schriftgröße und -farbe")]
    public float textSize = 36f;
    public Color textColor = Color.white;
    [Tooltip("Farbe des Hintergrunds (mit eigenem Bild: Weiß lassen)")]
    public Color backgroundColor = new Color(0f, 0f, 0f, 0.6f);
    [Tooltip("Größe des Bilds links (Pixel bei 1920x1080)")]
    public float iconSize = 56f;
    [Header("Position")]
    [Tooltip("Höhe auf dem Bildschirm, 0 = unten, 1 = oben")]
    [Range(0f, 1f)] public float screenHeight = 0.7f;
    [Tooltip("Abstand zum linken Bildschirmrand")]
    public float marginLeft = 30f;
    [Tooltip("Feines Verschieben nach oben (+) oder unten (-)")]
    public float offsetY = 0f;

    [Header("Glanz am Bild (wie bei der Feder im Level)")]
    [Tooltip("Leuchten und Glitzern um das Bild links")]
    public bool iconShine = true;
    [Tooltip("Farbe des Scheins")]
    public Color glowColor = new Color(1f, 0.85f, 0.3f, 0.55f);
    [Tooltip("Größe des Scheins im Verhältnis zum Bild")]
    public float glowSize = 2f;
    [Tooltip("Sternchen pro Sekunde")]
    public float sparkleRate = 6f;
    [Tooltip("Größe der Sternchen in Pixeln (von / bis)")]
    public Vector2 sparkleSize = new Vector2(10f, 20f);
    [Tooltip("Zufällige Farben der Sternchen")]
    public Color[] sparkleColors = { new Color(1f, 0.85f, 0.25f), Color.white, new Color(1f, 0.95f, 0.6f) };

    [Header("Wackeln")]
    [Tooltip("Sanftes Hin-und-her-Kippen der Meldung (Grad, 0 = aus)")]
    public float wobbleAngle = 2f;
    [Tooltip("Sanftes Pulsieren der Größe (0.03 = 3 %)")]
    public float wobbleScale = 0.03f;
    [Tooltip("Wie schnell es wackelt")]
    public float wobbleSpeed = 2f;

    [Header("Zeit")]
    [Tooltip("So lange dauert das Rein- und Rausrutschen")]
    public float slideTime = 0.25f;
    [Tooltip("So lange bleibt die Meldung stehen")]
    public float showTime = 2.5f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static ScreenNotice instance;
    static Sprite starSprite;
    const float Padding = 22f;    // Innenabstand

    RectTransform box;
    TextMeshProUGUI label;
    Image iconImage, glowImage;
    float timer = -1f;            // Zeit seit dem Reinrutschen, -1 = keine Meldung
    float boxWidth;
    float sparkleTimer;
    bool stay;                    // bleibt stehen, bis Hide() kommt
    readonly List<(RectTransform rt, float t, float life, float size, float spin)> stars =
        new List<(RectTransform, float, float, float, float)>();

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Meldung zeigen (optional mit eigenem Bild links, noIcon = ganz ohne Bild). Legt bei Bedarf selbst eine ScreenNotice an
    public static void Show(string message, Sprite customIcon = null, bool noIcon = false, bool stay = false)
    {
        if (!instance)
        {
            instance = FindFirstObjectByType<ScreenNotice>();
            if (!instance) instance = new GameObject("ScreenNotice").AddComponent<ScreenNotice>();
        }
        instance.Display(message, customIcon, noIcon);
        instance.stay = stay;
    }

    // Eine stehen gebliebene Meldung (stay) jetzt rausrutschen lassen
    public static void Hide()
    {
        if (!instance || instance.timer < 0f) return;
        instance.stay = false;
        if (instance.timer > instance.slideTime + instance.showTime) instance.timer = instance.slideTime + instance.showTime; // jetzt rausrutschen
    }

    // =====================================================================
    // Unity
    // =====================================================================

    // Nur eine ScreenNotice gleichzeitig; Anzeige bauen
    void Awake()
    {
        if (instance && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Build();
    }

    // Rechtsklick auf die Komponente im Play Mode: Test-Meldung zeigen
    [ContextMenu("Test-Meldung zeigen")]
    void TestShow() { if (Application.isPlaying) Display("Goldene Feder gefunden! 1/5", null); }

    // =====================================================================
    // Meldung
    // =====================================================================

    // Text und Bild setzen, Breite anpassen, losrutschen (läuft schon eine: bleibt drin, zeigt den neuen Text länger)
    void Display(string message, Sprite customIcon, bool noIcon = false)
    {
        if (!box) Build();
        label.text = message;

        Sprite ic = noIcon ? null : (customIcon ? customIcon : icon);
        iconImage.gameObject.SetActive(ic);
        iconImage.sprite = ic;

        // Breite an den Text anpassen
        float textW = label.GetPreferredValues(message).x;
        float iconW = ic ? iconSize + 14f : 0f;
        boxWidth = Padding * 2f + iconW + textW;
        float h = Mathf.Max(iconSize, textSize * 1.3f) + Padding * 1.2f;
        box.sizeDelta = new Vector2(boxWidth, h);
        iconImage.rectTransform.anchoredPosition = new Vector2(Padding + iconSize / 2f, 0f);
        glowImage.gameObject.SetActive(ic && iconShine);
        glowImage.rectTransform.anchoredPosition = iconImage.rectTransform.anchoredPosition;
        label.rectTransform.anchoredPosition = new Vector2(Padding + iconW, 0f);
        label.rectTransform.sizeDelta = new Vector2(textW + 10f, h);

        // Läuft schon eine Meldung? Dann bleibt sie drin und zeigt nur den neuen Text länger
        timer = timer > slideTime && timer < slideTime + showTime ? slideTime : 0f;
        box.gameObject.SetActive(true);
    }

    // Jedes Bild (echte Zeit): reinrutschen, stehen, rausrutschen; dabei sanft wackeln und glänzen
    void Update()
    {
        if (timer < 0f || !box) return;
        timer += Time.unscaledDeltaTime;

        float outX = -boxWidth - 20f;
        float x;
        if (timer < slideTime)
        {
            float k = timer / slideTime;
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float e = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f); // Ease Out Back
            x = Mathf.LerpUnclamped(outX, marginLeft, e);
        }
        else if (timer < slideTime + showTime || stay) x = marginLeft;
        else if (timer < slideTime * 2f + showTime)
        {
            float k = (timer - slideTime - showTime) / slideTime;
            x = Mathf.Lerp(marginLeft, outX, k * k);
        }
        else
        {
            box.gameObject.SetActive(false);
            foreach (var st in stars) if (st.rt) Destroy(st.rt.gameObject);
            stars.Clear();
            timer = -1f;
            return;
        }
        box.anchorMin = box.anchorMax = new Vector2(0f, screenHeight); // live einstellbar
        box.anchoredPosition = new Vector2(x, offsetY);
        float w = timer * wobbleSpeed * Mathf.PI;
        box.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(w) * wobbleAngle);
        box.localScale = Vector3.one * (1f + Mathf.Sin(w * 2f + 0.5f) * wobbleScale);
        UpdateShine(Time.unscaledDeltaTime);
    }

    // Pulsierender Schein + Glitzer-Sternchen um das Bild
    void UpdateShine(float dt)
    {
        bool on = iconShine && iconImage.gameObject.activeSelf;
        if (glowImage.gameObject.activeSelf != on) glowImage.gameObject.SetActive(on);
        if (on)
        {
            float p = 1f + Mathf.Sin(Time.unscaledTime * 1.5f * Mathf.PI) * 0.15f;
            glowImage.rectTransform.sizeDelta = Vector2.one * iconSize * glowSize * p;
            Color c = glowColor; c.a *= Mathf.Lerp(1f, p, 0.7f);
            glowImage.color = c;

            sparkleTimer += dt * sparkleRate;
            while (sparkleTimer >= 1f)
            {
                sparkleTimer -= 1f;
                var img = new GameObject("Sternchen", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                img.transform.SetParent(box, false);
                img.sprite = GetStar();
                img.raycastTarget = false;
                img.color = sparkleColors.Length > 0 ? sparkleColors[Random.Range(0, sparkleColors.Length)] : Color.white;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.anchoredPosition = iconImage.rectTransform.anchoredPosition + Random.insideUnitCircle * iconSize * 0.6f;
                rt.localScale = Vector3.zero;
                stars.Add((rt, 0f, Random.Range(0.35f, 0.6f), Random.Range(sparkleSize.x, sparkleSize.y), Random.Range(-180f, 180f)));
            }
        }

        for (int i = stars.Count - 1; i >= 0; i--)
        {
            var st = stars[i];
            st.t += dt;
            float k = st.t / st.life;
            if (k >= 1f || !st.rt) { if (st.rt) Destroy(st.rt.gameObject); stars.RemoveAt(i); continue; }
            float sc = k < 0.25f ? k / 0.25f : 1f - (k - 0.25f) / 0.75f; // schnell auf, langsam zu
            st.rt.sizeDelta = Vector2.one * st.size;
            st.rt.localScale = Vector3.one * sc;
            st.rt.Rotate(0f, 0f, st.spin * dt);
            stars[i] = st;
        }
    }

    // Kleiner 7x7-Pixelstern (wie beim Glitzern der Feder)
    static Sprite GetStar()
    {
        if (starSprite) return starSprite;
        var tex = new Texture2D(7, 7, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var clear = new Color(0, 0, 0, 0);
        for (int x = 0; x < 7; x++) for (int y = 0; y < 7; y++) tex.SetPixel(x, y, clear);
        for (int i = 0; i < 7; i++) { tex.SetPixel(3, i, Color.white); tex.SetPixel(i, 3, Color.white); }
        tex.SetPixel(2, 2, Color.white); tex.SetPixel(4, 4, Color.white);
        tex.SetPixel(2, 4, Color.white); tex.SetPixel(4, 2, Color.white);
        tex.Apply();
        return starSprite = Sprite.Create(tex, new Rect(0, 0, 7, 7), new Vector2(0.5f, 0.5f), 7f);
    }

    // =====================================================================
    // Aufbau
    // =====================================================================

    // Eigenen Canvas mit Kasten, Schein, Bild und Text anlegen (anfangs versteckt)
    void Build()
    {
        var canvasGo = new GameObject("NoticeCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var bg = new GameObject("Meldung", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        bg.transform.SetParent(canvasGo.transform, false);
        bg.sprite = background;
        bg.color = background ? Color.white : backgroundColor;
        if (background && background.border != Vector4.zero) bg.type = Image.Type.Sliced;
        bg.raycastTarget = false;
        box = bg.rectTransform;
        box.anchorMin = box.anchorMax = new Vector2(0f, screenHeight);
        box.pivot = new Vector2(0f, 0.5f);

        // Schein hinter dem Bild (zuerst anlegen = liegt dahinter)
        glowImage = new GameObject("Schein", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        glowImage.transform.SetParent(box, false);
        glowImage.sprite = Glow.MakeSprite(4);
        glowImage.raycastTarget = false;
        glowImage.rectTransform.anchorMin = glowImage.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        glowImage.gameObject.SetActive(false);

        iconImage = new GameObject("Bild", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        iconImage.transform.SetParent(box, false);
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        var ir = iconImage.rectTransform;
        ir.anchorMin = ir.anchorMax = new Vector2(0f, 0.5f);
        ir.sizeDelta = new Vector2(iconSize, iconSize);

        label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(box, false);
        if (font) label.font = font;
        label.fontSize = textSize;
        label.color = textColor;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        var lr = label.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(0f, 0.5f);
        lr.pivot = new Vector2(0f, 0.5f);

        box.gameObject.SetActive(false);
    }
}