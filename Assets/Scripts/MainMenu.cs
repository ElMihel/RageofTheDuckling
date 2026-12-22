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
    [Tooltip("Die Speicherstände (SaveMenu-Skript): Neues Spiel und Spiel laden laufen darüber")]
    public SaveMenu saveMenu;

    [Header("Deine Buttons")]
    public Button newGameButton;
    public Button loadGameButton;
    public Button settingsButton;
    public Button quitButton;

    [Header("Ablauf")]
    [Tooltip("Spiel laden ausgrauen, wenn es noch keinen Speicherstand gibt")]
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
        bool hasSave = false;                                 // irgendein Speicherstand belegt?
        for (int i = 0; i < SaveSystem.SlotCount; i++) hasSave |= SaveSystem.SlotUsed(i);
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
        // (Speicherstand-Menü wählt selbst aus)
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

    // Neues Spiel: freien Speicherstand nehmen (sind alle voll, fragt das Speicherstand-Menü, welcher überschrieben wird)
    public void NewGame()
    {
        if (saveMenu) saveMenu.NewGame(mainPanel, newGameButton);
        else Debug.LogWarning("MainMenu: bei \"Save Menu\" das SaveMenu eintragen.");
    }

    // Spiel laden: Speicherstände zeigen, dann Checkpoint wählen
    public void LoadGame()
    {
        if (saveMenu) saveMenu.OpenLoad(mainPanel, loadGameButton);
        else Debug.LogWarning("MainMenu: bei \"Save Menu\" das SaveMenu eintragen.");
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