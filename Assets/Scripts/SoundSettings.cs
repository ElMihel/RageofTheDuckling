using UnityEngine;

// SoundSettings: macht ALLE Sounds (außer der Musik) gleichzeitig lauter oder leiser – zum Abmischen beim Entwickeln.
// Ein Sound kann nicht lauter als 100 % werden: Ist einer schon voll laut, bringt mehr Boost bei ihm nichts –
// dann lieber die Musik etwas leiser stellen.
// Aufbau: auf irgendein Objekt in der Szene legen (z. B. das "Musik"-Objekt) und den Regler schieben. Wirkt live.
public class SoundSettings : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Range(0f, 3f), Tooltip("Lautstärke aller Sounds außer Musik (1 = wie eingestellt, 1.5 = 50 % lauter, 0.5 = halb so laut)")]
    public float soundBoost = 1f;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Der aktuelle Faktor (benutzt SoundFX bei jedem Sound)
    public static float Boost { get; private set; } = 1f;

    // =====================================================================
    // Unity
    // =====================================================================

    // Beim Einschalten und bei jeder Änderung im Inspector übernehmen; ausgeschaltet = normal
    void OnEnable() => Boost = soundBoost;
    void OnValidate() { if (isActiveAndEnabled) Boost = soundBoost; }
    void OnDisable() => Boost = 1f;
}