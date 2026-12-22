using UnityEngine;

// MusicPulse: lässt den Hintergrund im Takt der Musik pulsieren (feste BPM, passend zum Lied).
// Bei jedem Schlag zoomt das Bild weich von der Bildschirmmitte aus und federt sanft zurück.
// Der Takt läuft mit dem Lied mit (fängt mit dem Lied an). Hört die Musik auf (ausgeblendet, Musik-Regler auf 0,
// Boss besiegt), wird es weich ruhig. Alle Objekte mit Music Pulse bewegen sich immer gleich.
// Aufbau: Music Pulse auf EIN Eltern-Objekt über allen Hintergrund-Teilen legen. Die Musik muss über Level Music laufen.
[DefaultExecutionOrder(100)] // nach Parallax, damit dessen Position nicht überschrieben wird
public class MusicPulse : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Takt")]
    [Tooltip("Schläge pro Minute – so wie das Lied (z. B. 120). Doppelt so viele = auf jedes Achtel, halb so viele = jeden zweiten Schlag")]
    public float bpm = 120f;
    [Tooltip("Verschiebt den Takt, damit er genau auf den Schlag im Lied fällt (Sekunden)")]
    public float offset = 0f;

    [Header("Wie stark")]
    [Tooltip("So viel zoomt es bei jedem Schlag von der Bildschirmmitte aus (0.015 = 1,5 %)")]
    public float zoomAmount = 0.015f;
    [Tooltip("So weit hüpft es bei jedem Schlag zusätzlich nach oben (Einheiten, 0 = aus)")]
    public float bounceAmount = 0f;

    [Header("Wie weich")]
    [Tooltip("So lange braucht ein Schlag bis ganz groß (Sekunden). Größer = weicher, kleiner = knackiger")]
    public float riseTime = 0.06f;
    [Tooltip("So schnell klingt ein Schlag wieder ab (kleiner = länger und weicher)")]
    public float decay = 6f;
    [Tooltip("So lange wird es weich stärker/schwächer, wenn die Musik anfängt oder aufhört (Sekunden)")]
    public float fadeTime = 0.5f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // gemeinsam für alle Music Pulse (einmal pro Bild berechnet, damit alle gleich wippen)
    static int calcFrame = -1;
    static float sharedPulse, strength, lastEnv;

    Vector3 baseScale, lastOffset;
    bool hasParallax;

    // =====================================================================
    // Unity
    // =====================================================================

    // Größe merken, schauen ob Parallax das Objekt bewegt
    void Start()
    {
        baseScale = transform.localScale;
        hasParallax = GetComponent<Parallax>();
    }

    // Vor allen anderen Bewegungen: Puls vom letzten Bild zurücknehmen, damit Parallax (auch auf Kindern) mit der
    // echten Größe und Position rechnet – sonst rutschen Kinder-Ebenen beim Pulsieren hin und her
    void Update()
    {
        if (baseScale != Vector3.zero) transform.localScale = baseScale;
        if (!hasParallax) transform.position -= lastOffset;
        lastOffset = Vector3.zero;
    }

    // Nach allen Bewegungen: im Takt der Musik zoomen (echte Zeit, läuft auch in der Pause weiter wie die Musik)
    void LateUpdate()
    {
        Calc(this);
        float pulse = sharedPulse;

        // von der Bildschirmmitte aus zoomen: größer werden und von der Mitte weg rücken (wirkt wie ein Zoom aufs ganze Bild)
        float zoom = pulse * zoomAmount;
        transform.localScale = baseScale * (1f + zoom);
        Vector3 basePos = transform.position;   // ohne Puls (in Update zurückgenommen)
        var cam = Camera.main;
        Vector3 center = cam ? cam.transform.position : basePos;
        Vector3 fromCenter = basePos - center;
        fromCenter.z = 0f;
        Vector3 off = fromCenter * zoom + Vector3.up * pulse * bounceAmount;
        transform.position += off;
        lastOffset = off;
    }

    // Beim Ausschalten: wieder normale Größe und Position
    void OnDisable()
    {
        if (baseScale != Vector3.zero) transform.localScale = baseScale;
        if (!hasParallax) transform.position -= lastOffset;
        lastOffset = Vector3.zero;
    }

    // =====================================================================
    // Takt
    // =====================================================================

    // Einmal pro Bild: wo im Takt ist das Lied gerade? Daraus ein weicher Schlag (schnell hoch, sanft runter)
    static void Calc(MusicPulse settings)
    {
        if (calcFrame == Time.frameCount) return;
        calcFrame = Time.frameCount;

        var track = LevelMusic.CurrentTrack;
        float fade = Mathf.Max(settings.fadeTime, 0.01f);
        strength = Mathf.MoveTowards(strength, track ? 1f : 0f, Time.unscaledDeltaTime / fade);
        if (!track) { sharedPulse = lastEnv * strength; return; }   // Musik aus: letzten Stand weich auslaufen lassen

        float beatLength = 60f / Mathf.Max(settings.bpm, 1f);
        float songTime = track.time - settings.offset;
        float since = songTime - Mathf.Floor(songTime / beatLength) * beatLength;   // Sekunden seit dem letzten Schlag
        float rise = Mathf.Max(settings.riseTime, 0.001f);
        float tail = Mathf.Exp(-settings.decay * Mathf.Max(beatLength - rise, 0.001f));   // Rest kurz vor dem nächsten Schlag
        float env = since < rise
            ? Mathf.SmoothStep(0f, 1f, since / rise)
            : (Mathf.Exp(-settings.decay * (since - rise)) - tail) / Mathf.Max(1f - tail, 0.001f); // endet genau bei 0: kein Ruckeln
        lastEnv = Mathf.Clamp01(env);
        sharedPulse = lastEnv * strength;
    }
}