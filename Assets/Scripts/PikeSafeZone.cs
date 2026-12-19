using System.Collections.Generic;
using UnityEngine;

// PikeSafeZone: sicherer Bereich vor dem Hecht (z. B. unter dem Steg). Dort taucht er nicht auf.
// Aufbau: Box Collider 2D über den sicheren Bereich legen (wird automatisch zum Trigger), dieses Skript drauf.
[RequireComponent(typeof(Collider2D))]
public class PikeSafeZone : MonoBehaviour
{
    // =====================================================================
    // Interne Werte
    // =====================================================================

    static readonly List<PikeSafeZone> all = new List<PikeSafeZone>();
    Collider2D area;

    // =====================================================================
    // Unity
    // =====================================================================

    // Bereich holen und zum Trigger machen
    void Awake() { area = GetComponent<Collider2D>(); area.isTrigger = true; }

    // In die Liste aller sicheren Bereiche ein- bzw. austragen
    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Liegt dieser Punkt in einem sicheren Bereich?
    public static bool Contains(Vector2 p)
    {
        foreach (var z in all) if (z.area && z.area.OverlapPoint(p)) return true;
        return false;
    }
}