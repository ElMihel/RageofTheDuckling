using UnityEngine;

// GameMenu: blendet das Level beim Start aus Schwarz ein (z. B. wenn man im Editor direkt im Level startet).
// Neustarten und Hauptmenü macht jetzt das Pause-Menü (PauseMenu).
// Aufbau: auf ein Objekt im Level legen (z. B. den Canvas).
public class GameMenu : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Beim Levelstart aus Schwarz einblenden (passiert nicht doppelt, wenn schon ein Szenenwechsel einblendet)")]
    public bool fadeInOnStart = true;

    // =====================================================================
    // Unity
    // =====================================================================

    // Einblenden, falls nicht schon ein Szenenwechsel selbst einblendet
    void Start()
    {
        if (fadeInOnStart && !SceneFader.Busy) SceneFader.FadeInFromBlack();
    }
}