using UnityEngine;

// SaveLabel: Name dieses Levels für die Speicherstände (z. B. "Level 1" oder "Boss: Mr. Pike").
// So steht es dann im Laden-Menü, statt des Szenennamens.
// Aufbau: in jedem Level einmal auf ein beliebiges Objekt legen (z. B. LevelProgress) und den Namen eintragen.
public class SaveLabel : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Name des Levels, wie er im Laden-Menü steht")]
    public string levelName = "Level 1";
    [Tooltip("Zusatz für den Einstieg am Level-Anfang (z. B. \"Start\"). Leer = nur der Name")]
    public string startText = "Start";
}
