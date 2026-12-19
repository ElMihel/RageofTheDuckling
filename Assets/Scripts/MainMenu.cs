using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// MainMenu: Hauptmenü – Neues Spiel, Spiel laden, Einstellungen, Spiel beenden.
// Aufbau: auf den Canvas der Hauptmenü-Szene legen und die eigenen Buttons reinziehen (kein OnClick im Inspector nötig).
public class MainMenu : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Panels")]
    [Tooltip("Das Panel mit den Hauptmenü-Buttons")]
    public GameObject mainPanel;
    [Tooltip("Das Einstellungs-Panel (mit SettingsMenu-Skript), dasselbe wie im Pause-Menü")]
    public SettingsMenu settings;

    [Header("Deine Buttons")]
    public Button newGameButton;
    public Button loadGameButton;
    public Button settingsButton;
    public Button quitButton;

    [Header("Ablauf")]
    [Tooltip("Mit dieser Szene startet ein neues Spiel (z. B. Intro oder Level 1). Muss in den Build Profiles stehen!")]
    public string firstScene = "Level1";
    [Tooltip("Neues Spiel löscht den alten Spielstand (das zuletzt gespielte Level)")]
    public bool newGameDeletesSave = true;
    [Tooltip("Spiel laden ausgrauen, wenn es noch keinen Spielstand gibt")]
    public bool disableLoadWithoutSave = true;
    [Tooltip("Das wird beim Start ausgewählt (für Controller). Leer = Spiel laden (wenn möglich), sonst Neues Spiel")]
    public Selectable firstSelected;

    [Header("Sound und Einblenden")]
    [Tooltip("Ton beim Klicken (optional)")]
    public Sfx clickSound;
    [Tooltip("Beim Start aus Schwarz einblenden")]
    public bool fadeInOnStart = true;

    // =====================================================================
    // Unity
    // =====================================================================

    // Zeit normal laufen lassen, Panels einstellen, Buttons verbinden
    void Awake()
    {
        Time.timeScale = 1f;
        if (settings) settings.gameObject.SetActive(false);
        if (mainPanel) mainPanel.SetActive(true);

        Hook(newGameButton, NewGame);
        Hook(loadGameButton, LoadGame);
        Hook(settingsButton, () => { if (settings) settings.Open(mainPanel, settingsButton); });
        Hook(quitButton, Quit);
    }

    // Einblenden, "Spiel laden" ohne Spielstand ausgrauen, ersten Button für den Controller auswählen
    void Start()
    {
        if (fadeInOnStart && !SceneFader.Busy) SceneFader.FadeInFromBlack();
        bool hasSave = GameSettings.HasSave;
        if (loadGameButton && disableLoadWithoutSave) loadGameButton.interactable = hasSave;

        Selectable first = firstSelected;
        if (!first) first = hasSave && loadGameButton ? loadGameButton : newGameButton;
        SettingsMenu.Select(first);
    }

    // Wenn der Controller-Fokus verloren geht (z. B. Mausklick ins Leere): wieder etwas auswählen
    void Update()
    {
        var es = EventSystem.current;
        var gp = Gamepad.current;
        if (!es || es.currentSelectedGameObject != null || gp == null || gp.leftStick.ReadValue().sqrMagnitude <= 0.2f) return;
        if (mainPanel && mainPanel.activeSelf) SettingsMenu.Select(newGameButton ? newGameButton : quitButton);
    }

    // =====================================================================
    // Buttons
    // =====================================================================

    // Button verbinden: erst Klick-Ton, dann die Aktion
    void Hook(Button b, UnityEngine.Events.UnityAction a)
    {
        if (!b) return;
        b.onClick.AddListener(() => { SoundFX.Play(clickSound); a(); });
    }

    // Neues Spiel: alten Spielstand löschen (falls eingestellt), erste Szene laden
    public void NewGame()
    {
        if (newGameDeletesSave) GameSettings.DeleteSave();
        SceneFader.LoadScene(firstScene);
    }

    // Spiel laden: das zuletzt gespielte Level laden
    public void LoadGame()
    {
        if (!GameSettings.HasSave) return;
        SceneFader.LoadScene(GameSettings.SavedScene);
    }

    // Spiel beenden (im Editor: Play Mode beenden)
    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}