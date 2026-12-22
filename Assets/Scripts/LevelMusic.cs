using UnityEngine;
using UnityEngine.SceneManagement;

// LevelMusic: Musik für EINE Szene (Level oder Hauptmenü) – mit mehreren Liedern (Playlist).
// - Lieder laufen nacheinander (oder zufällig) und gehen weich ineinander über.
// - Wut: Musik wird schneller, wenn die Wut ausläuft wieder normal.
// - Menü offen (z. B. Fortschritts-Tafel mit Tab): Musik klingt dumpf, wie durch Wasser gehört.
// - Lautstärke: pro Level im Inspector + eine Gesamt-Lautstärke für den Spieler (gespeichert, siehe MusicVolume).
// Eigene Menüs können die Musik auch dumpf machen: LevelMusic.Muffle(true) / LevelMusic.Muffle(false).
// Aufbau: leeres Objekt "Musik" in die Szene, dieses Skript drauf, Lieder bei "Songs" reinziehen.
// Weiterlaufen: bei "Continue Into Scene" eine Szene eintragen (z. B. im Boss-Intro "Boss_Pike") – dann läuft die Musik
// beim Wechsel dorthin ohne Unterbrechung weiter, und die Musik der neuen Szene startet gar nicht erst.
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
    [Tooltip("Beim Wechsel in diese Szene läuft die Musik einfach weiter (z. B. Boss-Intro → \"Boss_Pike\"). Leer = endet mit der Szene")]
    public string continueIntoScene = "";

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
    static LevelMusic carried;      // Musik, die aus der vorigen Szene weiterläuft
    static LevelMusic playing;      // die Musik, die gerade spielt (für MusicPulse)
    bool skipped;                   // diese Szene hat schon Musik von vorher: nichts tun
    bool justAdopted;               // gerade von der neuen Szene übernommen (deren Laden-Meldung kommt erst danach)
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

    // Die Spur, die gerade hörbar spielt (null = keine Musik), z. B. für MusicPulse
    public static AudioSource CurrentTrack
    {
        get
        {
            if (!playing) return null;
            var s = playing.tracks[playing.active];
            return s && s.isPlaying && s.volume > 0.01f ? s : null;
        }
    }

    // Läuft die Musik in die Szene sceneName weiter? (dann soll der Szenenwechsel den Ton nicht ausblenden)
    public static bool ContinuesInto(string sceneName) => carried && carried.continueIntoScene == sceneName;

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
        // Musik aus der vorigen Szene läuft hier weiter? Dann diese gar nicht erst starten
        if (carried && carried != this && carried.continueIntoScene == gameObject.scene.name)
        {
            skipped = true;
            muffleRequests = 0;
            carried.AdoptScene();
            Destroy(gameObject);
            return;
        }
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
        if (skipped) return;
        if (!string.IsNullOrEmpty(continueIntoScene))
        {
            // über den Szenenwechsel retten
            DontDestroyOnLoad(gameObject);
            carried = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        playing = this;
        duck = FindFirstObjectByType<DuckController>();
        startFade = fadeInTime > 0f ? 0f : 1f;
        PlayNext(true);
    }

    // Jedes Bild (echte Zeit): Lieder wechseln und überblenden, Tempo für die Wut, dumpf im Menü, Lautstärke
    void Update()
    {
        if (skipped) return;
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
    void OnDestroy()
    {
        if (skipped) return;
        muffleRequests = 0;
        if (carried == this) carried = null;
        if (playing == this) playing = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // Neue Szene geladen: ist es die, in die die Musik weiterlaufen soll? Sonst aufhören
    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        if (justAdopted) { justAdopted = false; return; }
        if (scene.name != continueIntoScene) Destroy(gameObject);
    }

    // Wir laufen in der neuen Szene weiter: dort die Ente suchen, beim nächsten Szenenwechsel dann aufhören
    void AdoptScene()
    {
        continueIntoScene = "";
        justAdopted = true;
        endFadeTime = -1f;
        endFade = 1f;
        duck = null;
        Invoke(nameof(FindDuck), 0f);
    }

    // Ente der neuen Szene suchen (für die Wut)
    void FindDuck() => duck = FindFirstObjectByType<DuckController>();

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