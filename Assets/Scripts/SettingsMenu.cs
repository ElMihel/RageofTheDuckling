using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// SettingsMenu: Einstellungs-Panel – Musik, Sounds, Auflösung, Vollbild, Minikarte, Vibration.
// Alles wird sofort angewendet und gespeichert. Für Pause-Menü UND Hauptmenü dasselbe Prefab benutzen.
// Aufbau: auf das Panel-Objekt legen und die eigenen UI-Elemente reinziehen. Leere Felder werden einfach ignoriert.
public class SettingsMenu : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Deine UI-Elemente")]
    [Tooltip("Slider für die Musik- und die Sound-Lautstärke")]
    public Slider musicSlider;
    public Slider soundSlider;
    [Tooltip("Dropdown (TextMeshPro) für die Bildschirmauflösung")]
    public TMP_Dropdown resolutionDropdown;
    [Tooltip("Schalter für Vollbild, Minikarte und Controller-Vibration")]
    public Toggle fullscreenToggle;
    public Toggle minimapToggle;
    public Toggle vibrationToggle;
    [Tooltip("Zurück-Button (kein OnClick im Inspector nötig)")]
    public Button backButton;

    [Header("Controller")]
    [Tooltip("Das wird beim Öffnen ausgewählt (für Controller). Leer = Musik-Slider")]
    public Selectable firstSelected;

    [Header("Sounds (optional)")]
    [Tooltip("Ton beim Klicken und Umschalten")]
    public Sfx clickSound;
    [Tooltip("Kurzer Ton beim Verschieben der Sound-Lautstärke (zum Hören, wie laut es ist)")]
    public Sfx soundPreview;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Ist das Panel gerade offen?
    public bool IsOpen => gameObject.activeSelf;

    // In welchem Bild zuletzt geschlossen wurde (damit dasselbe Esc nicht auch noch das Pause-Menü schließt)
    public static int LastClosedFrame = -1;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    GameObject returnPanel;      // dieses Panel beim Zurück wieder zeigen
    Selectable returnSelect;     // und das hier auswählen
    List<Vector2Int> resolutions;
    float previewCooldown;       // Sound-Vorschau nicht zu oft

    // =====================================================================
    // Unity
    // =====================================================================

    // Alle UI-Elemente verbinden: jede Änderung wird sofort angewendet und gespeichert
    void Awake()
    {
        if (musicSlider) { musicSlider.minValue = 0f; musicSlider.maxValue = 1f; musicSlider.onValueChanged.AddListener(v => MusicVolume.Value = v); }
        if (soundSlider)
        {
            soundSlider.minValue = 0f; soundSlider.maxValue = 1f;
            soundSlider.onValueChanged.AddListener(v =>
            {
                SoundVolume.Value = v;
                if (previewCooldown <= 0f) { SoundFX.Play(soundPreview); previewCooldown = 0.15f; }
            });
        }
        if (fullscreenToggle) fullscreenToggle.onValueChanged.AddListener(v => { GameSettings.Fullscreen = v; Click(); });
        if (minimapToggle) minimapToggle.onValueChanged.AddListener(v => { Minimap.Enabled = v; Click(); });
        if (vibrationToggle) vibrationToggle.onValueChanged.AddListener(v =>
        {
            Rumble.Strength = v ? 1f : 0f;
            if (v) Rumble.Play(0.4f, 0.4f, 0.15f); // kurz zeigen, dass es an ist
            Click();
        });
        if (resolutionDropdown)
        {
            resolutions = GameSettings.Resolutions();
            resolutionDropdown.ClearOptions();
            var names = new List<string>();
            foreach (var r in resolutions) names.Add($"{r.x} x {r.y}");
            resolutionDropdown.AddOptions(names);
            resolutionDropdown.onValueChanged.AddListener(i =>
            {
                if (i >= 0 && i < resolutions.Count) GameSettings.Resolution = resolutions[i];
                Click();
            });
        }
        if (backButton) backButton.onClick.AddListener(() => { Click(); Close(); });
    }

    // Beim Öffnen die gespeicherten Werte anzeigen
    void OnEnable() => Refresh();

    // Zurück mit Esc oder B (aber nicht, solange die Auflösungs-Liste aufgeklappt ist)
    void Update()
    {
        previewCooldown -= Time.unscaledDeltaTime;
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                 || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (back && !(resolutionDropdown && resolutionDropdown.IsExpanded)) { Click(); Close(); }
    }

    // =====================================================================
    // Öffnen und Schließen
    // =====================================================================

    // Gespeicherte Werte anzeigen (ohne Klick-Ton und ohne etwas zu ändern)
    void Refresh()
    {
        if (musicSlider) musicSlider.SetValueWithoutNotify(MusicVolume.Value);
        if (soundSlider) soundSlider.SetValueWithoutNotify(SoundVolume.Value);
        if (fullscreenToggle) fullscreenToggle.SetIsOnWithoutNotify(GameSettings.Fullscreen);
        if (minimapToggle) minimapToggle.SetIsOnWithoutNotify(Minimap.Enabled);
        if (vibrationToggle) vibrationToggle.SetIsOnWithoutNotify(Rumble.Strength > 0f);
        if (resolutionDropdown && resolutions != null)
        {
            int idx = resolutions.IndexOf(GameSettings.Resolution);
            if (idx < 0) idx = resolutions.Count - 1;
            resolutionDropdown.SetValueWithoutNotify(idx);
        }
    }

    // Öffnen: das vorige Panel wird versteckt und beim Zurück wieder gezeigt
    public void Open(GameObject from, Selectable selectOnReturn)
    {
        returnPanel = from;
        returnSelect = selectOnReturn;
        if (from) from.SetActive(false);
        gameObject.SetActive(true);
        Select(firstSelected ? firstSelected : musicSlider);
    }

    // Schließen: vorheriges Panel wieder zeigen und dort weiter auswählen
    public void Close()
    {
        LastClosedFrame = Time.frameCount;
        gameObject.SetActive(false);
        if (returnPanel) returnPanel.SetActive(true);
        Select(returnSelect);
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Klick-Ton
    void Click() => SoundFX.Play(clickSound);

    // Ein UI-Element für Controller/Tastatur auswählen (null = nichts). Benutzen auch Pause- und Hauptmenü
    public static void Select(Selectable s)
    {
        if (!EventSystem.current) return;
        EventSystem.current.SetSelectedGameObject(null);
        if (s) EventSystem.current.SetSelectedGameObject(s.gameObject);
    }
}