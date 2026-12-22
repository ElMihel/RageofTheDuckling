using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// PauseMenu: Pause-Menü. Esc (Tastatur) oder die Menü-Taste (≡) am Controller = auf/zu, B = zurück.
// Spiel hält an, Musik wird dumpf, die Ente reagiert nicht. Merkt sich außerdem das Level für "Spiel laden".
// Aufbau: auf den Canvas vom Pause-Menü legen und die eigenen Buttons reinziehen (kein OnClick im Inspector nötig).
public class PauseMenu : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Panels")]
    [Tooltip("Das Panel mit den Pause-Buttons (wird ein-/ausgeschaltet)")]
    public GameObject pausePanel;
    [Tooltip("Das Einstellungs-Panel (mit SettingsMenu-Skript)")]
    public SettingsMenu settings;
    [Tooltip("Optional: dunkler Hintergrund hinter dem Menü")]
    public GameObject dimBackground;

    [Header("Deine Buttons")]
    public Button resumeButton;
    public Button restartButton;
    public Button settingsButton;
    public Button mainMenuButton;

    [Header("Ablauf")]
    [Tooltip("Name der Hauptmenü-Szene (muss in den Build Profiles stehen)")]
    public string mainMenuScene = "MainMenu";
    [Tooltip("Das wird beim Öffnen ausgewählt (für Controller). Leer = erster Button")]
    public Selectable firstSelected;

    [Header("Sounds (optional)")]
    [Tooltip("Ton beim Öffnen / Schließen / Klicken")]
    public Sfx openSound;
    public Sfx closeSound;
    public Sfx clickSound;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Ist das Pause-Menü gerade offen?
    public static bool IsPaused { get; private set; }

    // =====================================================================
    // Interne Werte
    // =====================================================================

    DuckController duck;
    bool wasLocked;        // war die Ente schon vorher gesperrt (z. B. vom Level-Titel)? Dann nicht freigeben
    int unlockFrame = -1;  // in diesem Bild wird die Ente wieder freigegeben

    // =====================================================================
    // Unity
    // =====================================================================

    // Alles zu, Buttons verbinden
    void Awake()
    {
        IsPaused = false;
        if (pausePanel) pausePanel.SetActive(false);
        if (dimBackground) dimBackground.SetActive(false);
        if (settings) settings.gameObject.SetActive(false);

        Hook(resumeButton, Resume);
        Hook(restartButton, () => { Leave(); SceneFader.ReloadCurrent(); });
        Hook(settingsButton, () => { if (settings) settings.Open(pausePanel, settingsButton); });
        Hook(mainMenuButton, () => { Leave(); SceneFader.LoadScene(mainMenuScene); });
    }

    // Ente holen, dieses Level als Spielstand merken (für "Spiel laden"), beim Boss den Neustart-Knopf umbenennen
    void Start()
    {
        duck = FindAnyObjectByType<DuckController>();
        GameSettings.SaveLevel(SceneManager.GetActiveScene().name); // für "Spiel laden"

        // Im Boss-Level heißt der Knopf "Boss neustarten"
        if (restartButton && FindAnyObjectByType<MrPike>())
        {
            var label = restartButton.GetComponentInChildren<TMPro.TMP_Text>(true);
            if (label) label.text = "Boss neustarten";
        }
    }

    // Jedes Bild: Ente verzögert freigeben, Esc/≡/B abfragen, Pause gegen Hit-Stops verteidigen
    void Update()
    {
        if (unlockFrame > 0 && Time.frameCount >= unlockFrame && !IsPaused)
        {
            unlockFrame = -1;
            if (duck && !wasLocked) duck.SetInputLocked(false);
        }

        bool menuKey = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                    || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
        bool backKey = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

        if (Time.frameCount == SettingsMenu.LastClosedFrame) { menuKey = false; backKey = false; }
        if (settings && settings.IsOpen) { menuKey = false; backKey = false; } // Einstellungen regeln Zurück selbst

        if (!IsPaused)
        {
            if (menuKey && CanPause()) Pause();
        }
        else
        {
            if (menuKey || backKey) Resume();
            if (IsPaused && Time.timeScale != 0f) Time.timeScale = 0f; // Hit-Stops o. Ä. dürfen die Pause nicht aufheben
        }
    }

    // Beim Verlassen der Szene: Zeit und Musik sicher zurücksetzen
    void OnDestroy()
    {
        if (IsPaused) { Time.timeScale = 1f; LevelMusic.Muffle(false); }
        IsPaused = false;
    }

    // =====================================================================
    // Pause
    // =====================================================================

    // Darf jetzt pausiert werden? (nicht während eines Szenenwechsels oder bei offener Fortschritts-Tafel)
    bool CanPause()
    {
        if (GameOverScreen.IsShown) return false;            // bei Game Over kein Pausenmenü
        if (FindAnyObjectByType<BossIntro>()) return false;  // im Boss-Intro keine Pause
        if (SceneFader.Busy) return false;
        if (ProgressPanel.IsOpen) return false;
        return true;
    }

    // Pausieren: Zeit anhalten, Musik dumpf, Vibration aus, Ente sperren, Menü zeigen
    public void Pause()
    {
        IsPaused = true;
        Time.timeScale = 0f;
        LevelMusic.Muffle(true);
        Rumble.Stop();
        wasLocked = duck && duck.IsInputLocked;
        if (duck) duck.SetInputLocked(true);
        if (dimBackground) dimBackground.SetActive(true);
        if (pausePanel) pausePanel.SetActive(true);
        SoundFX.Play(openSound);
        SettingsMenu.Select(firstSelected ? firstSelected : FirstButton());
    }

    // Weiterspielen (Button "Weiter", Esc, ≡ oder B)
    public void Resume()
    {
        if (!IsPaused) return;
        if (settings && settings.IsOpen) settings.gameObject.SetActive(false);
        SoundFX.Play(closeSound);
        Leave();
    }

    // Menü zu, Spiel läuft weiter (auch vor einem Szenenwechsel)
    void Leave()
    {
        if (!IsPaused) return;
        IsPaused = false;
        Time.timeScale = 1f;
        LevelMusic.Muffle(false);
        unlockFrame = Time.frameCount + 1; // erst im nächsten Bild freigeben (sonst springt die Ente beim Klick mit A)
        if (pausePanel) pausePanel.SetActive(false);
        if (dimBackground) dimBackground.SetActive(false);
        SettingsMenu.Select(null);
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Button verbinden: erst Klick-Ton, dann die Aktion
    void Hook(Button b, UnityEngine.Events.UnityAction a)
    {
        if (!b) return;
        b.onClick.AddListener(() => { SoundFX.Play(clickSound); a(); });
    }

    // Der erste vorhandene Button (wird beim Öffnen für den Controller ausgewählt)
    Selectable FirstButton()
    {
        if (resumeButton) return resumeButton;
        if (restartButton) return restartButton;
        if (settingsButton) return settingsButton;
        return mainMenuButton;
    }
}