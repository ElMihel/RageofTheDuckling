using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// LevelIntroTitle: zeigt beim Levelstart groß in der Bildmitte den Levelnamen und darunter kleiner einen Untertitel,
// z. B. "Level 1: Teich" / "Rette deine Entenfamilie!". Blendet ein, bleibt kurz, blendet aus. Alles live einstellbar.
// Solange er zu sehen ist, kann sich die Ente nicht bewegen.
// Aufbau: auf ein leeres Objekt in der Szene legen – Canvas und Texte baut das Skript selbst.
public class LevelIntroTitle : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Text")]
    [Tooltip("Großer Text (Levelname)")]
    public string title = "Level 1: Teich";
    [Tooltip("Kleiner Text darunter")]
    public string subtitle = "Rette deine Entenfamilie!";
    [Tooltip("Schrift vom Titel. Leer lassen = Standard-Schrift von TextMeshPro")]
    public TMP_FontAsset font;
    [Tooltip("Schrift vom Untertitel. Leer lassen = gleiche Schrift wie der Titel")]
    public TMP_FontAsset subtitleFont;
    [Tooltip("Schriftgröße Titel / Untertitel")]
    public float titleSize = 72f;
    public float subtitleSize = 36f;
    [Tooltip("Farbe Titel / Untertitel")]
    public Color titleColor = Color.white;
    public Color subtitleColor = new Color(1f, 0.92f, 0.6f);
    [Tooltip("Abstand zwischen Titel und Untertitel")]
    public float spacing = 70f;
    [Tooltip("Höhe über der Bildmitte (0 = genau mittig)")]
    public float heightOffset = 40f;
    [Tooltip("Dunkler Rand um die Schrift, damit man sie überall lesen kann")]
    public float outline = 0.25f;

    [Header("Zeit")]
    [Tooltip("Wartezeit nach dem Spawnen")]
    public float delay = 0.6f;
    [Tooltip("So lange dauert das Einblenden")]
    public float fadeInTime = 0.7f;
    [Tooltip("So lange bleibt der Text voll sichtbar")]
    public float holdTime = 2.5f;
    [Tooltip("So lange dauert das Ausblenden")]
    public float fadeOutTime = 1f;
    [Tooltip("Der Untertitel kommt so viel später als der Titel")]
    public float subtitleDelay = 0.4f;
    [Tooltip("Beim Einblenden ein Stück von unten hochgleiten")]
    public float slideUp = 20f;

    [Header("Steuerung")]
    [Tooltip("Die Ente kann sich erst bewegen, wenn der Titel ganz weg ist")]
    public bool lockPlayerWhileShown = true;
    [Tooltip("Steuerung schon freigeben, sobald das Ausblenden beginnt (statt erst am Ende)")]
    public bool unlockOnFadeOut = false;

    [Header("Sound")]
    [Tooltip("Ton, wenn der Titel erscheint (optional)")]
    public Sfx showSound;

    [Header("Test")]
    [Tooltip("Im Play Mode: Text dauerhaft zeigen, um alles live einzustellen")]
    public bool testKeepVisible;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    TextMeshProUGUI titleText, subText;
    Canvas canvas;
    DuckController duck;
    bool wasTesting; // war "Test Keep Visible" im letzten Bild an?

    // =====================================================================
    // Unity
    // =====================================================================

    // Canvas und Texte bauen, Ablauf starten
    void Start()
    {
        Build();
        StartCoroutine(Show());
    }

    // Jedes Bild die Inspector-Werte übernehmen (live einstellbar); im Pause-Menü ausblenden; Test-Anzeige
    void LateUpdate()
    {
        if (!canvas) return;
        canvas.enabled = !PauseMenu.IsPaused; // im Pause-Menü ausblenden (läuft danach weiter)
        Apply();
        if (testKeepVisible)
        {
            StopAllCoroutines();
            if (!wasTesting) Lock(false); // beim Einstellen frei bewegen
            SetAlpha(titleText, 1f);
            SetAlpha(subText, 1f);
            Place(1f, 1f);
            wasTesting = true;
        }
        else if (wasTesting)
        {
            wasTesting = false;
            SetAlpha(titleText, 0f);
            SetAlpha(subText, 0f);
        }
    }

    // Wird das Objekt ausgeschaltet: Ente sicher freigeben
    void OnDisable() => Lock(false);

    // Rechtsklick auf die Komponente im Play Mode: Titel nochmal zeigen
    [ContextMenu("Test: Titel nochmal zeigen")]
    void TestShow()
    {
        if (!Application.isPlaying) return;
        if (!canvas) Build();
        StopAllCoroutines();
        StartCoroutine(Show());
    }

    // =====================================================================
    // Aufbau
    // =====================================================================

    // Eigenen Canvas (über dem Spiel) mit Titel und Untertitel anlegen
    void Build()
    {
        var go = new GameObject("LevelIntroCanvas");
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        titleText = MakeText(go.transform, "Titel");
        subText = MakeText(go.transform, "Untertitel");
        Apply();
        SetAlpha(titleText, 0f);
        SetAlpha(subText, 0f);
    }

    // Ein mittiges Textfeld anlegen
    TextMeshProUGUI MakeText(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }

    // Inspector-Werte auf beide Texte übertragen
    void Apply()
    {
        ApplyTo(titleText, title, font, titleSize, titleColor);
        ApplyTo(subText, subtitle, subtitleFont ? subtitleFont : font, subtitleSize, subtitleColor);
    }

    // Schrift, Text, Größe, Farbe und Umriss auf einen Text übertragen (ohne das Ein-/Ausblenden zu stören)
    void ApplyTo(TextMeshProUGUI t, string text, TMP_FontAsset f, float size, Color color)
    {
        if (!t) return;
        var wantFont = f ? f : TMP_Settings.defaultFontAsset;
        if (wantFont && t.font != wantFont) t.font = wantFont;
        if (t.text != text) t.text = text;
        t.fontSize = size;
        float a = t.alpha;
        t.color = new Color(color.r, color.g, color.b, 1f);
        t.alpha = a; // Ein-/Ausblenden nicht stören
        ((RectTransform)t.transform).sizeDelta = new Vector2(1600f, size * 1.6f);

        var mat = t.fontMaterial;
        if (outline > 0f) mat.EnableKeyword("OUTLINE_ON"); else mat.DisableKeyword("OUTLINE_ON");
        t.outlineWidth = outline;
        t.outlineColor = new Color32(0, 0, 0, 200);
    }

    // =====================================================================
    // Ablauf
    // =====================================================================

    // Ente sperren/freigeben (nur wenn "Lock Player While Shown" an ist)
    void Lock(bool on)
    {
        if (!duck) duck = FindAnyObjectByType<DuckController>();
        if (duck) duck.SetInputLocked(on && lockPlayerWhileShown);
    }

    // Ablauf: warten, einblenden (Untertitel etwas später, beide gleiten hoch), halten, ausblenden, Ente freigeben
    IEnumerator Show()
    {
        Lock(true);
        Place(0f, 0f);
        SetAlpha(titleText, 0f);
        SetAlpha(subText, 0f);
        yield return Wait(delay);
        if (showSound != null && showSound.HasClip) SoundFX.Play(showSound);

        float total = Mathf.Max(fadeInTime + subtitleDelay, 0.01f);
        for (float t = 0f; t < total; t += Dt)
        {
            float a = Ease(t / Mathf.Max(fadeInTime, 0.01f));
            float b = Ease((t - subtitleDelay) / Mathf.Max(fadeInTime, 0.01f));
            SetAlpha(titleText, a);
            SetAlpha(subText, b);
            Place(a, b);
            yield return null;
        }
        SetAlpha(titleText, 1f); SetAlpha(subText, 1f); Place(1f, 1f);

        yield return Wait(holdTime);
        if (unlockOnFadeOut) Lock(false);

        for (float t = 0f; t < fadeOutTime; t += Dt)
        {
            float a = 1f - t / Mathf.Max(fadeOutTime, 0.01f);
            SetAlpha(titleText, a);
            SetAlpha(subText, a);
            yield return null;
        }
        SetAlpha(titleText, 0f);
        SetAlpha(subText, 0f);
        Lock(false);
    }

    // a/b = wie weit Titel/Untertitel eingeblendet sind (gleiten dabei hoch)
    void Place(float a, float b)
    {
        float y = heightOffset;
        ((RectTransform)titleText.transform).anchoredPosition = new Vector2(0f, y + spacing * 0.5f - slideUp * (1f - a));
        ((RectTransform)subText.transform).anchoredPosition = new Vector2(0f, y - spacing * 0.5f - slideUp * (1f - b));
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Weiche Kurve: schnell los, sanft ankommen
    static float Ease(float x) { x = Mathf.Clamp01(x); return 1f - (1f - x) * (1f - x); }

    // Durchsichtigkeit eines Texts setzen
    static void SetAlpha(TextMeshProUGUI t, float a)
    {
        if (!t) return;
        t.alpha = Mathf.Clamp01(a);
    }

    // Zeit läuft nur, solange nicht pausiert ist
    static float Dt => PauseMenu.IsPaused ? 0f : Time.unscaledDeltaTime;

    // s Sekunden warten (steht im Pause-Menü still)
    static IEnumerator Wait(float s)
    {
        for (float t = 0f; t < s; t += Dt) yield return null;
    }
}