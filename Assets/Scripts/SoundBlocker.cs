using System.Collections.Generic;
using UnityEngine;

// SoundBlocker: Höhle/Gang schluckt Geräusche. Ist die Ente draußen und der Gegner drinnen (oder umgekehrt),
// hört man ihn viel leiser – so verraten z. B. Krebs-Schritte die geheime Höhle nicht.
// Aufbau: leeres Objekt über die ganze Höhle, Box Collider 2D (wird automatisch zum Trigger), dieses Skript drauf.
[RequireComponent(typeof(Collider2D))]
public class SoundBlocker : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Range(0f, 1f), Tooltip("So laut sind Geräusche durch die geschlossene Wand (0 = gar nicht, 1 = normal)")]
    public float closedVolume = 0f;
    [Range(0f, 1f), Tooltip("So laut, wenn die Wand aufgebrochen ist (Gang offen)")]
    public float openVolume = 0.6f;
    [Tooltip("Optional: die rissigen Wände der Höhle. Ist eine davon kaputt, gilt Open Volume")]
    public BreakableWall[] walls;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static readonly List<SoundBlocker> all = new List<SoundBlocker>();
    Collider2D area;

    // =====================================================================
    // Unity
    // =====================================================================

    // Bereich holen, zum Trigger machen und eingeschaltet lassen (sonst kann nicht geprüft werden, wer drin ist)
    void Awake()
    {
        area = GetComponent<Collider2D>();
        area.isTrigger = true;
        area.enabled = true;
    }

    // In die Liste aller Bereiche ein- bzw. austragen
    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Lautstärke-Faktor für ein Geräusch an soundPos, gehört an listenerPos (meist die Ente)
    public static float Factor(Vector2 soundPos, Vector2 listenerPos)
    {
        float f = 1f;
        foreach (var b in all)
        {
            if (!b.area) continue;
            bool soundInside = b.Contains(soundPos);
            bool listenerInside = b.Contains(listenerPos);
            if (soundInside != listenerInside) f *= b.IsOpen() ? b.openVolume : b.closedVolume;
        }
        return f;
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Ist eine der Wände kaputt?
    bool IsOpen()
    {
        if (walls == null) return false;
        foreach (var w in walls) if (w && w.IsBroken) return true;
        return false;
    }

    // Liegt der Punkt im Bereich? Füße liegen oft genau auf der Unterkante – deshalb auch ein Stück darüber prüfen
    bool Contains(Vector2 p) => area.OverlapPoint(p) || area.OverlapPoint(p + Vector2.up * 0.4f);

    // =====================================================================
    // Editor-Hilfen
    // =====================================================================

    // Im Scene View: Bereich blau anzeigen
    void OnDrawGizmos()
    {
        var c = GetComponent<Collider2D>();
        if (!c) return;
        Gizmos.color = new Color(0.4f, 0.6f, 1f, 0.15f);
        Gizmos.DrawCube(c.bounds.center, c.bounds.size);
        Gizmos.color = new Color(0.4f, 0.6f, 1f, 0.8f);
        Gizmos.DrawWireCube(c.bounds.center, c.bounds.size);
    }
}