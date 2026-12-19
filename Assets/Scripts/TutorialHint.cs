using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

// TutorialHint: Tutorial-Text in der Luft. Zwei Arten:
//  - Nähe:    erscheint, wenn die Ente nah genug ist, und verschwindet wieder, wenn sie weitergeht.
//  - Ereignis: erscheint erst, wenn im Spiel etwas passiert, z. B. nach dem 3. "Klong" am Krebs.
// Ereignisse werden von anderen Skripten gemeldet: TutorialHint.Raise("KrebsKlong");
// Aufbau: leeres Objekt mit diesem Skript, darunter ein Kind mit "TextMeshPro - Text" (das 3D-Text-Objekt, nicht UI).
// Optional weitere Kinder mit SpriteRenderer (z. B. Sprechblase), die werden mit ein- und ausgeblendet.
public class TutorialHint : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    public enum Mode { Naehe, Ereignis }

    [Header("Text")]
    [Tooltip("Text beim Spielen mit Tastatur und Maus")]
    [TextArea(1, 3)] public string text = "A / D laufen, Leertaste springen";
    [Tooltip("Text beim Spielen mit Controller. Leer lassen = immer den Tastatur-Text zeigen")]
    [TextArea(1, 3)] public string gamepadText = "";
    [Tooltip("Leer lassen: nimmt automatisch den TextMeshPro im Kind-Objekt")]
    public TMP_Text label;

    [Header("Wann erscheint er?")]
    [Tooltip("Nähe: wenn die Ente nah ist. Ereignis: wenn im Spiel etwas passiert ist")]
    public Mode mode = Mode.Naehe;
    [Tooltip("Nähe: ab diesem waagerechten Abstand zur Ente einblenden")]
    public float showDistance = 6f;
    [Tooltip("Ab diesem Abstand wieder ausblenden (etwas größer als Show Distance, damit er nicht flackert)")]
    public float hideDistance = 8f;
    [Tooltip("Ist die Ente höher oder tiefer als das, bleibt der Text aus (0 = egal)")]
    public float maxHeightDifference = 0f;

    [Tooltip("Ereignis: Name des Ereignisses, z. B. KrebsKlong, KrebsUmgeworfen, FroschWarnung, WutVoll")]
    public string eventName = "";
    [Tooltip("Ereignis: so oft muss es passiert sein (3 = nach dem 3. Klong)")]
    public int eventCount = 1;
    [Tooltip("Ereignis: so lange bleibt der Text sichtbar (0 = bis die Ente weiter weg ist als Hide Distance)")]
    public float showDuration = 4f;

    [Header("Wann verschwindet er für immer?")]
    [Tooltip("Nur einmal zeigen. Danach kommt er nicht wieder, auch wenn man zurückläuft")]
    public bool onlyOnce = false;
    [Tooltip("Optional: bei diesem Ereignis sofort ausblenden und nie wieder zeigen (z. B. WutBenutzt beim Q-Hinweis)")]
    public string doneEvent = "";

    [Header("Mitwandern")]
    [Tooltip("Optional: Text hängt über diesem Objekt (z. B. über dem Krebs)")]
    public Transform followTarget;
    [Tooltip("Abstand über dem Objekt")]
    public Vector2 followOffset = new Vector2(0f, 2f);

    [Header("Aussehen")]
    [Tooltip("So lange dauert das Ein-/Ausblenden")]
    public float fadeTime = 0.25f;
    [Tooltip("Beim Einblenden kurz größer und dann normal")]
    public float popScale = 1.15f;
    [Tooltip("Leichtes Auf und Ab")]
    public float bobHeight = 0.08f;
    [Tooltip("Wie schnell es auf und ab geht")]
    public float bobSpeed = 2f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static readonly Dictionary<string, int> counts = new Dictionary<string, int>(); // wie oft ist welches Ereignis passiert?
    static readonly List<TutorialHint> all = new List<TutorialHint>();
    DuckController duck;
    SpriteRenderer[] sprites;
    float[] spriteAlpha;
    Vector3 basePos, baseScale;
    float alpha, popTimer, eventTimer;
    bool visible, triggered, done, shownOnce, shownWithGamepad;

    // =====================================================================
    // Ereignisse (für andere Skripte)
    // =====================================================================

    // Von anderen Skripten aufrufen, wenn etwas passiert
    public static void Raise(string name)
    {
        if (string.IsNullOrEmpty(name)) return;
        counts.TryGetValue(name, out int n);
        counts[name] = ++n;
        for (int i = all.Count - 1; i >= 0; i--) all[i].OnEvent(name, n);
    }

    // Wie oft ist dieses Ereignis schon passiert?
    public static int Count(string name) => counts.TryGetValue(name, out int n) ? n : 0;

    // Beim Drücken von Play: Zähler leeren und auf Szenenwechsel hören (ruft Unity selbst auf)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        counts.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Neue Szene geladen: Zähler leeren
    static void OnSceneLoaded(Scene s, LoadSceneMode m) { if (m == LoadSceneMode.Single) counts.Clear(); }

    // =====================================================================
    // Unity
    // =====================================================================

    // In die Liste aller Hinweise ein- bzw. austragen
    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    // Text und Bilder holen, Startwerte merken, unsichtbar starten
    void Awake()
    {
        if (!label) label = GetComponentInChildren<TMP_Text>(true);
        UpdateText();
        sprites = GetComponentsInChildren<SpriteRenderer>(true);
        spriteAlpha = new float[sprites.Length];
        for (int i = 0; i < sprites.Length; i++) spriteAlpha[i] = sprites[i].color.a;
        basePos = transform.position;
        baseScale = transform.localScale;
        SetAlpha(0f);
    }

    // Ente holen; Ereignis vielleicht schon vorher passiert?
    void Start()
    {
        duck = FindFirstObjectByType<DuckController>();
        // Ereignis schon vorher passiert (z. B. Hinweis wurde erst später aktiviert)?
        if (mode == Mode.Ereignis && Count(eventName) >= eventCount) triggered = true;
        if (Count(doneEvent) > 0) done = true;
    }

    // Ein Ereignis ist passiert: auslösen bzw. für immer beenden
    void OnEvent(string name, int n)
    {
        if (done) return;
        if (name == doneEvent) { done = true; return; }
        if (mode == Mode.Ereignis && name == eventName && n >= eventCount && !triggered)
        {
            triggered = true;
            eventTimer = 0f;
        }
    }

    // Richtigen Text für das gerade benutzte Gerät setzen
    void UpdateText()
    {
        if (!label) return;
        label.text = InputDeviceWatcher.UsingGamepad && !string.IsNullOrEmpty(gamepadText) ? gamepadText : text;
    }

    // Jedes Bild: Text ans Gerät anpassen, ein-/ausblenden, mitwandern, wippen, aufploppen
    void Update()
    {
        if (shownWithGamepad != InputDeviceWatcher.UsingGamepad)
        {
            shownWithGamepad = InputDeviceWatcher.UsingGamepad;
            UpdateText();
        }

        bool want = !done && WantsVisible();

        if (want && !visible) { visible = true; popTimer = 0f; shownOnce = true; }
        if (!want && visible)
        {
            visible = false;
            if (onlyOnce) done = true;
        }

        float target = visible ? 1f : 0f;
        alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime / Mathf.Max(0.01f, fadeTime));
        SetAlpha(alpha);

        // Position: fest oder über dem Ziel, mit leichtem Wippen
        Vector3 pos = followTarget ? followTarget.position + (Vector3)followOffset : basePos;
        pos.z = basePos.z;
        pos.y += Mathf.Sin(Time.time * bobSpeed * Mathf.PI) * bobHeight;
        transform.position = pos;

        // Aufploppen beim Einblenden
        popTimer += Time.deltaTime;
        float pop = visible ? Mathf.Lerp(popScale, 1f, Mathf.Clamp01(popTimer / 0.2f)) : 1f;
        transform.localScale = baseScale * pop;
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Soll der Text gerade zu sehen sein? (Nähe bzw. Ereignis, Höhe, nur einmal …)
    bool WantsVisible()
    {
        if (!duck) duck = FindFirstObjectByType<DuckController>();
        if (!duck) return false;

        Vector2 here = followTarget ? (Vector2)followTarget.position : (Vector2)basePos;
        Vector2 d = (Vector2)duck.transform.position - here;
        float dx = Mathf.Abs(d.x);
        bool heightOk = maxHeightDifference <= 0f || Mathf.Abs(d.y) <= maxHeightDifference;

        if (mode == Mode.Naehe)
        {
            if (onlyOnce && shownOnce && !visible) return false;
            if (!heightOk) return false;
            return visible ? dx <= hideDistance : dx <= showDistance;
        }

        // Ereignis
        if (!triggered) return false;
        eventTimer += Time.deltaTime;
        if (showDuration > 0f && eventTimer >= showDuration) { done = true; return false; }
        return dx <= hideDistance;
    }

    // Text und Bilder gemeinsam ein-/ausblenden
    void SetAlpha(float a)
    {
        if (label) label.alpha = a;
        for (int i = 0; i < sprites.Length; i++)
        {
            if (!sprites[i]) continue;
            Color c = sprites[i].color;
            c.a = spriteAlpha[i] * a;
            sprites[i].color = c;
        }
    }

    // Im Scene View: Einblende- (gelb) und Ausblende-Abstand (orange) anzeigen
    void OnDrawGizmosSelected()
    {
        Vector3 p = followTarget ? followTarget.position : transform.position;
        Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
        Gizmos.DrawLine(p + Vector3.left * showDistance, p + Vector3.right * showDistance);
        Gizmos.color = new Color(1f, 0.5f, 0.2f, 0.5f);
        Gizmos.DrawLine(p + Vector3.left * hideDistance + Vector3.down * 0.2f, p + Vector3.right * hideDistance + Vector3.down * 0.2f);
    }
}

// InputDeviceWatcher: merkt sich, ob zuletzt Tastatur/Maus oder Controller benutzt wurde.
// Aufbau: nichts zu tun – läuft von selbst.
public class InputDeviceWatcher : MonoBehaviour
{
    // Spielt man gerade mit Controller?
    public static bool UsingGamepad { get; private set; }

    // Beim Spielstart unsichtbar anlegen (ruft Unity selbst auf)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("InputDeviceWatcher");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<InputDeviceWatcher>();
        // Start: Controller, wenn einer angeschlossen ist und keine Tastatur gedrückt wurde
        UsingGamepad = Gamepad.current != null;
    }

    // Jedes Bild: Tastatur/Maus gedrückt = kein Controller; Stick/Steuerkreuz/Taste am Controller = Controller
    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if ((kb != null && kb.anyKey.wasPressedThisFrame) ||
            (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)))
        {
            UsingGamepad = false;
            return;
        }

        var pad = Gamepad.current;
        if (pad == null) return;
        if (pad.leftStick.ReadValue().magnitude > 0.5f || pad.rightStick.ReadValue().magnitude > 0.5f ||
            pad.dpad.ReadValue().magnitude > 0.5f)
        {
            UsingGamepad = true;
            return;
        }
        foreach (var c in pad.allControls)
            if (c is ButtonControl b && b.wasPressedThisFrame) { UsingGamepad = true; return; }
    }
}