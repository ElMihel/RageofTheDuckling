using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// GameOverScreen: Verliert die Ente alle Herzen, gibt es keinen Respawn, sondern das hier: das Spiel friert ein,
// die Ente fliegt im hohen Bogen aus dem Bild, der Bildschirm wird abgedunkelt, deine Tafel ploppt auf
// (Text wackelt), darunter "Nochmal?" (Szene neu starten) und "Zurück zum Hauptmenü".
// Gilt nur in Szenen, in denen er liegt (z. B. im Bosskampf) – sonst respawnt die Ente wie immer.
// Aufbau: eigenen Canvas anlegen, darin deine Tafel (Panel) mit Text (TextMeshPro) und zwei Buttons,
// dieses Skript auf den Canvas legen und die Teile reinziehen (kein OnClick im Inspector nötig).
// Das Abdunkeln dahinter baut das Skript selbst. Braucht im DuckController GameOverScreen.Show() statt Respawn.
public class GameOverScreen : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Deine Teile")]
    [Tooltip("Deine Tafel mit Text und Buttons (wird beim Start ausgeschaltet, ploppt bei Game Over auf)")]
    public GameObject panel;
    [Tooltip("Der Text \"Das Entlein hat's nicht geschafft …\" (wackelt)")]
    public RectTransform title;
    [Tooltip("Die Buttons (erscheinen kurz nach der Tafel)")]
    public Button retryButton;
    public Button mainMenuButton;
    [Tooltip("Optional: dein Bild vom traurigen Entlein (zittert). Wird bis zum Game Over versteckt, egal wo es in der Hierarchy liegt")]
    public RectTransform sadDuck;

    [Header("Zittern des Entleins")]
    [Tooltip("So weit wackelt es hin und her (Pixel bei 1920x1080), so stark kippt es (Grad) und so schnell")]
    public float shakeDistance = 3f;
    public float shakeAngle = 2f;
    public float shakeSpeed = 30f;

    [Header("Abdunkeln (hinter der Tafel)")]
    [Tooltip("Farbe und Durchsichtigkeit (Alpha) des Abdunkelns – kleines Alpha = man sieht das Spiel noch durch")]
    public Color dimColor = new Color(0f, 0f, 0f, 0.6f);
    [Tooltip("So lange dauert das Abdunkeln")]
    public float fadeTime = 0.6f;

    [Header("Ente fliegt raus")]
    [Tooltip("Kurz alles anhalten, bevor sie wegfliegt (Sekunden)")]
    public float hitPause = 0.3f;
    [Tooltip("Schwung nach oben und zur Seite (weg von dem, der sie getroffen hat)")]
    public float flyUp = 16f;
    public float flySide = 5f;
    [Tooltip("Schwerkraft beim Fliegen und Drehung (Grad pro Sekunde)")]
    public float flyGravity = 35f;
    public float flySpin = 720f;
    [Tooltip("Höchstens so lange fliegt sie, dann geht es weiter (falls sie nicht vorher unten aus dem Bild ist)")]
    public float flyTime = 1.6f;

    [Header("Ablauf")]
    [Tooltip("Name der Hauptmenü-Szene (muss in den Build Profiles stehen)")]
    public string mainMenuScene = "MainMenu";
    [Tooltip("So lange dauert das Aufploppen der Tafel")]
    public float popTime = 0.4f;

    [Header("Wackeln des Texts")]
    [Tooltip("Kippen (Grad), Pulsieren (0.04 = 4 %) und Tempo")]
    public float wobbleAngle = 3f;
    public float wobbleScale = 0.04f;
    public float wobbleSpeed = 1.5f;

    [Header("Sounds (optional)")]
    [Tooltip("Wenn die Ente wegfliegt / wenn die Tafel kommt / beim Klicken")]
    public Sfx flySound;
    public Sfx showSound;
    public Sfx clickSound;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Ist der Game-Over-Bildschirm gerade da (oder kommt gleich)?
    public static bool IsShown { get; private set; }

    // Gibt es in dieser Szene einen Game-Over-Bildschirm? (sonst normaler Respawn) – findet ihn auch, wenn er ausgeschaltet ist
    public static bool Exists => Find();

    // Ente hat alle Herzen verloren: Game Over zeigen (vom DuckController aufgerufen)
    public static void Show()
    {
        if (IsShown || !Find()) return;
        // war das Objekt (oder der Canvas darüber) ausgeschaltet? Dann jetzt einschalten, sonst läuft nichts
        for (Transform t = instance.transform; t; t = t.parent)
            if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        instance.StartCoroutine(instance.Run());
    }

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static GameOverScreen instance;
    Image dim;                 // Abdunkeln hinter der Tafel (baut das Skript selbst)
    float wobbleTime = -1f;    // läuft, sobald die Tafel da ist
    bool frozen;               // Spiel angehalten (bis ein Button gedrückt wird)
    Vector2 duckBasePos;       // Platz des Entleins (zittert um diesen Punkt)

    // =====================================================================
    // Unity
    // =====================================================================

    // Merken, Abdunkeln anlegen, alles verstecken, Buttons verbinden
    void Awake()
    {
        instance = this;
        IsShown = false;
        if (sadDuck) duckBasePos = sadDuck.anchoredPosition;
        BuildDim();
        Hide();
        Hook(retryButton, () => { Leave(); SceneFader.LoadScene(SceneManager.GetActiveScene().name); });
        Hook(mainMenuButton, () => { Leave(); SceneFader.LoadScene(mainMenuScene); });
    }

    // Jedes Bild (echte Zeit): Text wackeln, Spiel angehalten lassen
    void Update()
    {
        if (frozen && Time.timeScale != 0f) Time.timeScale = 0f; // Hit-Stops o. Ä. dürfen nicht weiterlaufen lassen
        if (wobbleTime < 0f) return;
        wobbleTime += Time.unscaledDeltaTime;
        ShakeDuck();
        if (!title) return;
        float w = wobbleTime * wobbleSpeed * Mathf.PI;
        title.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(w) * wobbleAngle);
        title.localScale = Vector3.one * (1f + Mathf.Sin(w * 2f + 0.5f) * wobbleScale);
    }

    // Beim Verlassen der Szene: Zeit und Musik sicher zurücksetzen
    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (frozen) { Time.timeScale = 1f; LevelMusic.Muffle(false); }
        IsShown = false;
    }

    // =====================================================================
    // Ablauf
    // =====================================================================

    // Einfrieren, Ente rausfliegen lassen, abdunkeln, Tafel aufploppen, Buttons zeigen
    IEnumerator Run()
    {
        IsShown = true;
        Time.timeScale = 0f;                                 // alles bleibt stehen (auch der Boss)
        frozen = true;
        Rumble.Stop();
        var duck = FindFirstObjectByType<DuckController>();
        if (duck) duck.SetInputLocked(true);
        yield return new WaitForSecondsRealtime(hitPause);

        // Ente fliegt im Bogen aus dem Bild
        if (duck) yield return FlyAway(duck);

        // abdunkeln
        LevelMusic.Muffle(true);
        SoundFX.Play(showSound);
        if (dim) dim.gameObject.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(fadeTime, 0.01f))
        {
            SetDim(t);
            yield return null;
        }
        SetDim(1f);

        // Tafel ploppt auf (schießt etwas über die Größe hinaus)
        if (panel) panel.SetActive(true);
        if (title) title.gameObject.SetActive(true);
        if (sadDuck) sadDuck.gameObject.SetActive(true);
        SetButtons(false);
        Transform pop = panel ? panel.transform : title;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(popTime, 0.01f))
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float e = 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f); // Ease Out Back
            if (pop) pop.localScale = Vector3.one * e;
            yield return null;
        }
        if (pop) pop.localScale = Vector3.one;
        wobbleTime = 0f;

        // Buttons
        yield return new WaitForSecondsRealtime(0.3f);
        SetButtons(true);
        SettingsMenu.Select(retryButton ? retryButton : mainMenuButton);
    }

    // Entlein zittert: kleine, schnelle Ruckler hin und her (wie vor Angst/Kälte)
    void ShakeDuck()
    {
        if (!sadDuck) return;
        float t = wobbleTime * shakeSpeed;
        // zwei ungleiche Sinus-Wellen = unruhiges, aber nicht chaotisches Zittern
        float x = (Mathf.Sin(t) + Mathf.Sin(t * 2.3f + 1f) * 0.5f) / 1.5f;
        float y = Mathf.Sin(t * 1.7f + 2f) * 0.4f;
        sadDuck.anchoredPosition = duckBasePos + new Vector2(x, y) * shakeDistance;
        sadDuck.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.3f) * shakeAngle);
    }

    // Ente vom Spiel lösen und in hohem Bogen (sich drehend) aus dem Bild fliegen lassen – läuft in echter Zeit
    IEnumerator FlyAway(DuckController duck)
    {
        duck.enabled = false;                                // steuert nichts mehr, Animation bleibt stehen
        var rb = duck.GetComponent<Rigidbody2D>();
        if (rb) { rb.linearVelocity = Vector2.zero; rb.simulated = false; }
        SoundFX.Play(flySound);

        var cam = Camera.main;
        Transform t = duck.transform;
        float side = -duck.Facing;                           // weg von dem, der sie getroffen hat (sie schaut nach dem Treffer zu ihm)
        Vector2 vel = new Vector2(side * flySide, flyUp);
        float bottom = cam ? cam.transform.position.y - cam.orthographicSize - 2f : t.position.y - 20f;
        for (float time = 0f; time < flyTime && t.position.y > bottom; time += Time.unscaledDeltaTime)
        {
            float dt = Time.unscaledDeltaTime;
            vel.y -= flyGravity * dt;
            t.position += (Vector3)(vel * dt);
            t.Rotate(0f, 0f, -side * flySpin * dt);
            yield return null;
        }
    }

    // Button gedrückt: Zeit und Musik wieder normal (die neue Szene lädt dann)
    void Leave()
    {
        frozen = false;
        Time.timeScale = 1f;
        LevelMusic.Muffle(false);
        SetButtons(false);
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Den Game-Over-Bildschirm der Szene suchen (auch ausgeschaltete)
    static bool Find()
    {
        if (!instance) instance = FindFirstObjectByType<GameOverScreen>(FindObjectsInactive.Include);
        return instance;
    }

    // Abdunkeln über den ganzen Bildschirm anlegen, ganz hinten im Canvas (hinter der Tafel)
    void BuildDim()
    {
        var canvas = GetComponentInParent<Canvas>(true);
        if (!canvas) return;
        dim = new GameObject("Abdunkeln", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        dim.transform.SetParent(canvas.transform, false);
        dim.transform.SetAsFirstSibling();
        var r = dim.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        dim.raycastTarget = true;                            // Klicks gehen nicht ins Spiel durch
    }

    // Alles verstecken. Liegt das Skript auf der Tafel selbst, wird sie nicht ausgeschaltet (sonst schaltet es sich selbst aus)
    void Hide()
    {
        SetButtons(false);
        if (dim) dim.gameObject.SetActive(false);
        if (sadDuck) sadDuck.gameObject.SetActive(false);
        if (panel && panel != gameObject && !transform.IsChildOf(panel.transform)) panel.SetActive(false);
        else if (panel) panel.transform.localScale = Vector3.zero;
    }

    // Button verbinden: erst Klick-Ton, dann die Aktion
    void Hook(Button b, UnityEngine.Events.UnityAction a)
    {
        if (!b) return;
        b.onClick.AddListener(() => { SoundFX.Play(clickSound); a(); });
    }

    // Buttons zeigen bzw. verstecken
    void SetButtons(bool on)
    {
        if (retryButton) retryButton.gameObject.SetActive(on);
        if (mainMenuButton) mainMenuButton.gameObject.SetActive(on);
    }

    // Abdunkeln einblenden (0 = durchsichtig, 1 = Dim Color voll)
    void SetDim(float k)
    {
        if (!dim) return;
        Color c = dimColor;
        c.a *= Mathf.Clamp01(k);
        dim.color = c;
    }
}