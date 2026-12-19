using UnityEngine;

// LevelMusic: Musik für EINE Szene (Level oder Hauptmenü) – mit mehreren Liedern (Playlist).
// - Lieder laufen nacheinander (oder zufällig) und gehen weich ineinander über.
// - Wut: Musik wird schneller, wenn die Wut ausläuft wieder normal.
// - Menü offen (z. B. Fortschritts-Tafel mit Tab): Musik klingt dumpf, wie durch Wasser gehört.
// - Lautstärke: pro Level im Inspector + eine Gesamt-Lautstärke für den Spieler (gespeichert, siehe MusicVolume).
// Eigene Menüs können die Musik auch dumpf machen: LevelMusic.Muffle(true) / LevelMusic.Muffle(false).
// Aufbau: leeres Objekt "Musik" in die Szene, dieses Skript drauf, Lieder bei "Songs" reinziehen.
public class LevelMusic : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Lieder")]
    [Tooltip("Alle Lieder für dieses Level")]
    public AudioClip[] songs;
    [Tooltip("Zufällige Reihenfolge (nie zweimal dasselbe direkt hintereinander)")]
    public bool shuffle = true;
    [Tooltip("Sekunden, in denen ein Lied ins nächste überblendet")]
    public float crossfadeTime = 2f;
    [Range(0f, 1f), Tooltip("Lautstärke dieses Levels")]
    public float volume = 0.6f;
    [Tooltip("Sekunden zum Einblenden beim Level-Start")]
    public float fadeInTime = 1.5f;

    [Header("Wut")]
    [Tooltip("So schnell läuft die Musik in der Wut (1 = normal, 1.15 = 15 % schneller)")]
    public float rageSpeed = 1.15f;
    [Tooltip("Wie schnell sie schneller wird (Sekunden)")]
    public float rageSpeedUpTime = 0.4f;
    [Tooltip("Wie langsam sie danach wieder normal wird (Sekunden)")]
    public float rageSlowDownTime = 1.2f;

    [Header("Menü (dumpf wie unter Wasser)")]
    [Tooltip("Wie dumpf: Frequenz in Hz, über der alles weggefiltert wird (klein = dumpfer). Normal = 22000")]
    public float muffledCutoff = 700f;
    [Range(0f, 1f), Tooltip("Lautstärke, solange es dumpf ist")]
    public float muffledVolume = 0.75f;
    [Tooltip("Wie schnell es dumpf wird bzw. wieder klar (Sekunden)")]
    public float muffleTime = 0.3f;

    [Header("Test")]
    [Tooltip("Im Play Mode: Musik dumpf machen")]
    public bool testMuffled;
    [Tooltip("Im Play Mode: so tun, als wäre Wut aktiv")]
    public bool testRage;
    [Tooltip("Zeigt, welches Lied gerade läuft")]
    public string nowPlaying = "-";

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static int muffleRequests;      // wie viele Menüs gerade "dumpf" wollen
    static float endFadeTime = -1f; // > 0: Musik wird ausgeblendet (Levelende)
    float endFade = 1f;

    // zwei Spuren zum Überblenden
    readonly AudioSource[] tracks = new AudioSource[2];
    readonly AudioLowPassFilter[] filters = new AudioLowPassFilter[2];
    readonly float[] trackFade = new float[2];
    int active, current = -1;
    DuckController duck;
    float startFade, speed = 1f, speedVel, muffle;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Musik dumpf machen (true) bzw. wieder klar (false). Mehrere Menüs gleichzeitig sind kein Problem
    public static void Muffle(bool on) => muffleRequests = Mathf.Max(0, muffleRequests + (on ? 1 : -1));

    // Musik langsam ausblenden (time Sekunden), z. B. am Levelende
    public static void FadeOutMusic(float time) => endFadeTime = Mathf.Max(0.01f, time);

    // =====================================================================
    // Unity
    // =====================================================================

    // Zwei Spuren mit Dumpf-Filter anlegen (zum Überblenden)
    void Awake()
    {
        endFadeTime = -1f;
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject("Spur " + (i + 1));
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 0f;
            s.ignoreListenerPause = true;
            tracks[i] = s;
            var f = go.AddComponent<AudioLowPassFilter>();
            f.cutoffFrequency = 22000f;
            f.lowpassResonanceQ = 1.2f;
            filters[i] = f;
        }
        muffleRequests = 0;
    }

    // Ente suchen (für die Wut), erstes Lied sofort starten
    void Start()
    {
        duck = FindFirstObjectByType<DuckController>();
        startFade = fadeInTime > 0f ? 0f : 1f;
        PlayNext(true);
    }

    // Jedes Bild (echte Zeit): Lieder wechseln und überblenden, Tempo für die Wut, dumpf im Menü, Lautstärke
    void Update()
    {
        float dt = Time.unscaledDeltaTime; // läuft auch bei Pause / Hit-Stop

        // Einblenden beim Start
        if (startFade < 1f) startFade = fadeInTime > 0f ? Mathf.MoveTowards(startFade, 1f, dt / fadeInTime) : 1f;

        // Lied fast zu Ende? Nächstes überblenden. (Zeit läuft mit dem Tempo, deshalb durch pitch teilen)
        var cur = tracks[active];
        if (cur.clip)
        {
            float left = (cur.clip.length - cur.time) / Mathf.Max(0.01f, cur.pitch);
            if (left <= crossfadeTime || !cur.isPlaying) PlayNext();
        }
        else if (songs != null && songs.Length > 0) PlayNext(true);

        // Überblenden: aktive Spur rein, alte raus
        float step = crossfadeTime > 0f ? dt / crossfadeTime : 1f;
        for (int i = 0; i < 2; i++)
        {
            trackFade[i] = Mathf.MoveTowards(trackFade[i], i == active ? 1f : 0f, step);
            if (i != active && trackFade[i] <= 0f && tracks[i].isPlaying) tracks[i].Stop();
        }

        // Wut: schneller werden / wieder langsamer
        bool rage = testRage || (duck && duck.IsRaging);
        float smooth = rage ? rageSpeedUpTime : rageSlowDownTime;
        speed = Mathf.SmoothDamp(speed, rage ? rageSpeed : 1f, ref speedVel, Mathf.Max(0.01f, smooth), Mathf.Infinity, dt);

        // Menü: dumpf (Frequenz logarithmisch überblenden, klingt natürlicher)
        bool muffled = testMuffled || muffleRequests > 0 || ProgressPanel.IsOpen;
        muffle = Mathf.MoveTowards(muffle, muffled ? 1f : 0f, dt / Mathf.Max(0.01f, muffleTime));
        float cutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(22000f), Mathf.Log(Mathf.Max(50f, muffledCutoff)), muffle));

        // Lautstärke: Level × Spieler-Einstellung × Einblenden × Ausblenden (Levelende) × dumpf
        if (endFadeTime > 0f) endFade = Mathf.MoveTowards(endFade, 0f, dt / endFadeTime);
        float baseVol = volume * MusicVolume.Value * startFade * endFade * Mathf.Lerp(1f, muffledVolume, muffle);
        for (int i = 0; i < 2; i++)
        {
            tracks[i].pitch = speed;
            filters[i].cutoffFrequency = cutoff;
            tracks[i].volume = baseVol * trackFade[i];
        }
    }

    // Beim Verlassen der Szene: Dumpf-Wünsche zurücksetzen
    void OnDestroy() => muffleRequests = 0;

    // Rechtsklick auf die Komponente im Play Mode: zum nächsten Lied springen
    [ContextMenu("Nächstes Lied (Test)")]
    void SkipSong()
    {
        if (Application.isPlaying) PlayNext();
    }

    // =====================================================================
    // Playlist
    // =====================================================================

    // Nächstes Lied wählen (der Reihe nach oder zufällig, nie zweimal dasselbe direkt hintereinander)
    int PickNext()
    {
        if (songs == null || songs.Length == 0) return -1;
        if (songs.Length == 1) return 0;
        if (!shuffle) return (current + 1) % songs.Length;
        int n;
        do n = Random.Range(0, songs.Length); while (n == current);
        return n;
    }

    // Nächstes Lied auf der freien Spur starten (instant = ohne Überblenden)
    void PlayNext(bool instant = false)
    {
        int next = PickNext();
        if (next < 0 || !songs[next]) return;
        current = next;
        active = 1 - active;
        var s = tracks[active];
        s.clip = songs[next];
        s.time = 0f;
        s.Play();
        trackFade[active] = instant ? 1f : 0f;
        nowPlaying = songs[next].name;
    }

}

// MusicVolume: Gesamt-Lautstärke der Musik für den Spieler (wird gespeichert, auch nach Neustart des Spiels).
// Im Code: MusicVolume.Value = 0.5f;  – oder einen UI-Slider mit "MusicVolumeSlider" verbinden.
public static class MusicVolume
{
    const string Key = "MusicVolume";
    static float? cached;

    public static float Value
    {
        get { if (cached == null) cached = PlayerPrefs.GetFloat(Key, 1f); return cached.Value; }
        set { cached = Mathf.Clamp01(value); PlayerPrefs.SetFloat(Key, cached.Value); PlayerPrefs.Save(); }
    }
}