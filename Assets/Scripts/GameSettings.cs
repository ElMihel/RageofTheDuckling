using System.Collections.Generic;
using UnityEngine;

// GameSettings: gespeicherte Einstellungen (Auflösung, Vollbild) und der Spielstand (zuletzt gespieltes Level).
// Aufbau: nichts zu tun – wird beim Spielstart automatisch angewendet. Die Einstellungen ändert das SettingsMenu.
public static class GameSettings
{
    // =====================================================================
    // Auflösung und Vollbild
    // =====================================================================

    // Vollbild an/aus (gespeichert, wird sofort angewendet)
    public static bool Fullscreen
    {
        get => PlayerPrefs.GetInt("Fullscreen", 1) == 1;
        set { PlayerPrefs.SetInt("Fullscreen", value ? 1 : 0); PlayerPrefs.Save(); Apply(); }
    }

    // Alle Auflösungen des Bildschirms (ohne doppelte), kleinste zuerst
    public static List<Vector2Int> Resolutions()
    {
        var list = new List<Vector2Int>();
        foreach (var r in Screen.resolutions)
        {
            var v = new Vector2Int(r.width, r.height);
            if (!list.Contains(v)) list.Add(v);
        }
        if (list.Count == 0) list.Add(new Vector2Int(Screen.width, Screen.height));
        return list;
    }

    // Gewählte Auflösung (gespeichert, wird sofort angewendet). Noch nichts gewählt = aktuelle Bildschirm-Auflösung
    public static Vector2Int Resolution
    {
        get
        {
            int w = PlayerPrefs.GetInt("ResW", 0), h = PlayerPrefs.GetInt("ResH", 0);
            if (w <= 0 || h <= 0) return new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            return new Vector2Int(w, h);
        }
        set { PlayerPrefs.SetInt("ResW", value.x); PlayerPrefs.SetInt("ResH", value.y); PlayerPrefs.Save(); Apply(); }
    }

    // Auflösung und Vollbild anwenden (nur im fertigen Spiel – im Editor bestimmt der Game View die Größe)
    public static void Apply()
    {
#if !UNITY_EDITOR
        var r = Resolution;
        Screen.SetResolution(r.x, r.y, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
#endif
    }

    // Beim Spielstart einmal anwenden (ruft Unity selbst auf)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplyOnStart()
    {
        if (PlayerPrefs.HasKey("ResW") || PlayerPrefs.HasKey("Fullscreen")) Apply();
    }

    // =====================================================================
    // Spielstand
    // =====================================================================

    const string SaveKey = "SaveScene";

    // Gibt es einen Spielstand? Und welches Level ist es?
    public static bool HasSave => !string.IsNullOrEmpty(PlayerPrefs.GetString(SaveKey, ""));
    public static string SavedScene => PlayerPrefs.GetString(SaveKey, "");

    // Merkt sich das Level, in dem man gerade ist (macht das Pause-Menü automatisch beim Levelstart)
    public static void SaveLevel(string sceneName)
    {
        PlayerPrefs.SetString(SaveKey, sceneName);
        PlayerPrefs.Save();
    }

    // Spielstand löschen (Neues Spiel)
    public static void DeleteSave()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
    }
}