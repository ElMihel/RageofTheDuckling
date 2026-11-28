using UnityEngine;
using UnityEngine.InputSystem;

// Reset-Knöpfe im Spiel.
// Reset: Level neu starten (Ente, Gegner, Seerosen ... alles wie am Anfang).
// Full Reset: zurück zum Intro-Video.
// Auf ein Objekt im Canvas legen und die Buttons mit ResetLevel() bzw. FullReset() verbinden.
public class GameMenu : MonoBehaviour
{
    [Tooltip("Name der Intro-Szene (genau wie in den Build Settings).")]
    public string introSceneName = "Intro";
    [Tooltip("Beim Spielstart aus Schwarz einblenden (falls man nicht übers Intro kommt, z. B. beim Testen im Editor).")]
    public bool fadeInOnStart = true;

    [Header("Tasten (optional)")]
    public bool useKeys = true;
    [Tooltip("R = Level neu starten")]
    public Key resetKey = Key.R;
    [Tooltip("F5 = alles neu mit Intro")]
    public Key fullResetKey = Key.F5;

    // Einblenden, falls nicht schon ein Szenenwechsel selbst einblendet
    void Start()
    {
        if (fadeInOnStart && !SceneFader.Busy) SceneFader.FadeInFromBlack();
    }

    // Reset-Tasten abfragen
    void Update()
    {
        if (!useKeys || Keyboard.current == null) return;
        if (Keyboard.current[resetKey].wasPressedThisFrame) ResetLevel();
        if (Keyboard.current[fullResetKey].wasPressedThisFrame) FullReset();
    }

    // Level neu laden
    public void ResetLevel() => SceneFader.ReloadCurrent();

    // Zurück zum Intro
    public void FullReset() => SceneFader.LoadScene(introSceneName);
}