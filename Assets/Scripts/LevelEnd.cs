using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// LevelEnd: Levelende. Läuft die Ente durch diesen Bereich, übernimmt das Spiel – sie watschelt allein weiter,
// die Musik wird leiser, das Bild blendet zu Schwarz. Danach wird "Next Scene Name" geladen (z. B. der Boss).
// Leer = bleibt schwarz mit Text.
// Aufbau: leeres Objekt "LevelEnd" ans Levelende, Box Collider 2D drauf (Is Trigger an),
// so hoch machen, dass die Ente auf keinen Fall drüberspringen kann.
[RequireComponent(typeof(Collider2D))]
public class LevelEnd : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Ablauf")]
    [Tooltip("In diese Richtung läuft die Ente allein weiter (1 = rechts, -1 = links)")]
    public int walkDirection = 1;
    [Tooltip("So lange läuft sie noch, bevor das Bild schwarz wird")]
    public float walkBeforeFade = 0.6f;
    [Tooltip("So lange dauert das Abdunkeln")]
    public float fadeTime = 1.5f;
    [Tooltip("So lange bleibt es schwarz, bevor die nächste Szene geladen wird")]
    public float blackTime = 1f;

    [Header("Danach")]
    [Tooltip("Szene, die danach geladen wird (z. B. der Boss). Leer = schwarz bleiben und Text zeigen. Die Szene muss in den Build Profiles stehen!")]
    public string nextSceneName = "";
    [Tooltip("Wird auf Schwarz gezeigt, solange es noch keine nächste Szene gibt")]
    public string placeholderText = "Fortsetzung folgt …";
    [Tooltip("Leer lassen = Standard-Schrift von TextMeshPro")]
    public TMP_FontAsset font;
    [Tooltip("Schriftgröße des Texts")]
    public float textSize = 48f;

    [Header("Sound")]
    [Tooltip("Spielt beim Durchlaufen (z. B. kleiner Jubel)")]
    public Sfx finishSound;
    [Tooltip("Musik in dieser Zeit ausblenden")]
    public float musicFadeTime = 1.5f;

    [Header("Test")]
    [Tooltip("Zeigt im Scene View den Bereich grün an")]
    public bool showArea = true;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    bool done;               // schon ausgelöst?
    Image black;             // Schwarzblende
    TextMeshProUGUI label;   // "Fortsetzung folgt …"

    // =====================================================================
    // Unity
    // =====================================================================

    // Beim Hinzufügen der Komponente: Collider gleich zum Trigger machen
    void Reset()
    {
        var c = GetComponent<Collider2D>();
        if (c) c.isTrigger = true;
    }

    // Ente läuft durch: Levelende starten
    void OnTriggerEnter2D(Collider2D other)
    {
        if (done) return;
        var duck = other.GetComponentInParent<DuckController>();
        if (!duck) return;
        done = true;
        StartCoroutine(Finish(duck));
    }

    // =====================================================================
    // Ablauf
    // =====================================================================

    // Rechtsklick auf die Komponente im Play Mode: Levelende sofort auslösen
    [ContextMenu("Test: Levelende auslösen")]
    void TestFinish()
    {
        if (!Application.isPlaying || done) return;
        var duck = FindAnyObjectByType<DuckController>();
        if (!duck) return;
        done = true;
        StartCoroutine(Finish(duck));
    }

    // Ablauf: Ziel zählen, Ente läuft allein weiter, Musik aus, zu Schwarz, nächste Szene (oder Text)
    IEnumerator Finish(DuckController duck)
    {
        LevelProgress.ReachGoal();
        duck.SetAutoWalk(walkDirection >= 0 ? 1 : -1);
        if (finishSound != null && finishSound.HasClip) SoundFX.Play(finishSound);
        LevelMusic.FadeOutMusic(musicFadeTime);

        BuildOverlay();
        yield return Wait(walkBeforeFade);

        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            SetBlack(t / Mathf.Max(fadeTime, 0.01f));
            yield return null;
        }
        SetBlack(1f);
        yield return Wait(blackTime);

        if (!string.IsNullOrEmpty(nextSceneName))
        {
            SceneManager.LoadScene(nextSceneName);
            yield break;
        }

        // noch kein Boss: schwarz bleiben, Text einblenden, Ente anhalten
        duck.SetAutoWalk(0);
        var body = duck.GetComponent<Rigidbody2D>();
        if (body) body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        duck.enabled = false;
        if (label && !string.IsNullOrEmpty(placeholderText))
        {
            label.text = placeholderText;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime)
            {
                label.alpha = t;
                yield return null;
            }
            label.alpha = 1f;
        }
    }

    // Schwarzes Bild und Text über allem anlegen (anfangs unsichtbar)
    void BuildOverlay()
    {
        var go = new GameObject("LevelEndFade");
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900; // über allem (auch über dem Titel und den Menüs)
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var img = new GameObject("Schwarz", typeof(RectTransform));
        img.transform.SetParent(go.transform, false);
        var rt = (RectTransform)img.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        black = img.AddComponent<Image>();
        black.color = new Color(0f, 0f, 0f, 0f);
        black.raycastTarget = false;

        var txt = new GameObject("Text", typeof(RectTransform));
        txt.transform.SetParent(go.transform, false);
        var trt = (RectTransform)txt.transform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
        trt.sizeDelta = new Vector2(1600f, textSize * 2f);
        label = txt.AddComponent<TextMeshProUGUI>();
        if (font) label.font = font;
        label.fontSize = textSize;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.alpha = 0f;
    }

    // Schwarzblende auf a setzen (0 = durchsichtig, 1 = schwarz), weich
    void SetBlack(float a)
    {
        if (black) black.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, a));
    }

    // s Sekunden warten (echte Zeit)
    static IEnumerator Wait(float s)
    {
        for (float t = 0f; t < s; t += Time.unscaledDeltaTime) yield return null;
    }

    // =====================================================================
    // Editor-Hilfen
    // =====================================================================

    // Im Scene View: Bereich grün anzeigen
    void OnDrawGizmos()
    {
        if (!showArea) return;
        var c = GetComponent<Collider2D>();
        if (!c) return;
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.35f);
        Gizmos.DrawCube(c.bounds.center, c.bounds.size);
        Gizmos.color = new Color(0.2f, 1f, 0.3f, 1f);
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }
}