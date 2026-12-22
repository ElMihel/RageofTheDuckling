using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

// IntroPlayer: spielt das Intro-Video mittig auf schwarzem Hintergrund, mit Skip-Knopf. Danach Schwarzblende ins Spiel.
// Aufbau: auf ein Objekt in der Intro-Szene legen (z. B. den Canvas), RawImage als "Screen" eintragen.
public class IntroPlayer : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Das Intro-Video (MP4 in Unity importiert).")]
    public VideoClip video;
    [Tooltip("RawImage, in dem das Video angezeigt wird.")]
    public RawImage screen;
    [Tooltip("Optional: Skip-Knopf. Wird automatisch mit 'Überspringen' verbunden.")]
    public Button skipButton;
    [Tooltip("Name der Spielszene (genau wie in den Build Settings).")]
    public string gameSceneName = "Level1";
    [Tooltip("Auch mit Leertaste / Enter / Escape / Controller-A überspringen.")]
    public bool skipWithKeys = true;
    [Tooltip("Empfohlen: die Musik als eigene Audiodatei (WAV). Dann läuft das Video stumm und der Ton kommt von hier. Leer = Ton aus dem Video.")]
    public AudioClip introAudio;
    [Range(0f, 1f), Tooltip("Lautstärke des Intros (wird noch mit dem Musik-Regler aus den Einstellungen verrechnet)")] public float volume = 1f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    VideoPlayer player;
    AudioSource audioSource;
    bool leaving;

    // =====================================================================
    // Unity
    // =====================================================================

    // Video und Ton einrichten, vorbereiten und gleichzeitig starten
    void Start()
    {
        Time.timeScale = 1f;
        SceneFader.FadeInFromBlack(0.5f);

        if (skipButton) skipButton.onClick.AddListener(Skip);
        if (!video || !screen)
        {
            Debug.LogWarning("IntroPlayer: Video oder Screen fehlt – gehe direkt ins Spiel.");
            Skip();
            return;
        }

        // Bild für das Video in passender Größe, Pixel bleiben scharf
        var rt = new RenderTexture((int)video.width, (int)video.height, 0) { filterMode = FilterMode.Point };
        screen.texture = rt;
        screen.color = Color.white;

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.volume = volume * MusicVolume.Value;       // Musik-Regler aus den Einstellungen gilt auch hier
        bool separateAudio = introAudio != null;
        if (separateAudio) audioSource.clip = introAudio;

        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.clip = video;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.targetTexture = rt;
        player.isLooping = false;
        player.waitForFirstFrame = true;
        player.skipOnDrop = false;                                     // keine Bilder überspringen
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;  // unabhängig von Zeitlupe/Pausen
        player.errorReceived += (vp, msg) => Debug.LogError("Intro-Video Fehler: " + msg);

        if (separateAudio)
        {
            player.audioOutputMode = VideoAudioOutputMode.None; // Video stumm, Ton aus der eigenen Datei
        }
        else
        {
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, audioSource);
        }
        player.loopPointReached += _ => Skip();

        // erst komplett vorbereiten, dann Bild und Ton gleichzeitig starten
        player.prepareCompleted += p =>
        {
            if (leaving) return;
            p.Play();
            if (separateAudio) audioSource.Play();
        };
        player.Prepare();
    }

    // Tasten zum Überspringen abfragen
    void Update()
    {
        if (!skipWithKeys || leaving) return;
        var kb = Keyboard.current;
        var gp = Gamepad.current;
        bool pressed = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                       || (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame));
        if (pressed) Skip();
    }

    // =====================================================================
    // Intro beenden
    // =====================================================================

    // Intro beenden (Knopf, Taste oder Video zu Ende): Ton ausblenden, ins Spiel wechseln
    public void Skip()
    {
        if (leaving) return;
        leaving = true;
        if (player) player.Pause();
        if (audioSource) StartCoroutine(FadeOutAudio(audioSource, 0.5f));
        SceneFader.LoadScene(gameSceneName);
    }

    // Ton weich ausblenden (Echtzeit)
    IEnumerator FadeOutAudio(AudioSource src, float time)
    {
        float start = src.volume, t = 0f;
        while (t < time && src)
        {
            t += Time.unscaledDeltaTime;
            src.volume = Mathf.Lerp(start, 0f, t / time);
            yield return null;
        }
    }
}