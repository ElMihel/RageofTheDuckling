using UnityEngine;

// PikeHitZone: größere Trefferzone für Mr. Pike, damit Schnabel-Hiebe leichter treffen.
// Aufbau: nichts zu tun – MrPike legt sie selbst an. Sie macht der Ente keinen Schaden,
// Treffer landen über "Get Component In Parent" beim Hecht.
public class PikeHitZone : MonoBehaviour, IDamageSource
{
    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Berührung tut der Ente nie weh (nur der echte Körper des Hechts)
    public bool CanDamagePlayer => false;
    public int ContactDamage => 0;
}
