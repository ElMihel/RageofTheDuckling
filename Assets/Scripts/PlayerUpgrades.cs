using System;
using System.Collections.Generic;
using UnityEngine;

// PlayerUpgrades: merkt sich, welche Upgrades die Ente schon gelernt hat. Bleibt über alle Level erhalten.
// Aufbau: nichts zu tun. Später ruft der Upgrade-Raum PlayerUpgrades.Learn(upgrade) auf.
public static class PlayerUpgrades
{
    // =====================================================================
    // Interne Werte
    // =====================================================================

    static readonly List<UpgradeData> learned = new List<UpgradeData>();

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Alle gelernten Upgrades, und ein Ereignis, wenn sich etwas ändert (für die Anzeigen)
    public static IReadOnlyList<UpgradeData> Learned => learned;
    public static event Action Changed;

    // Ein Upgrade lernen
    public static void Learn(UpgradeData upgrade)
    {
        if (!upgrade) return;
        learned.Add(upgrade);
        Changed?.Invoke();
    }

    // Hat die Ente dieses Upgrade schon?
    public static bool Has(UpgradeData upgrade) => learned.Contains(upgrade);

    // Neues Spiel: alles vergessen
    public static void Clear()
    {
        learned.Clear();
        Changed?.Invoke();
    }

    // =====================================================================
    // Unity
    // =====================================================================

    // Beim Drücken von Play im Editor: Liste leeren (sonst bleibt sie vom letzten Test übrig)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => learned.Clear();
}