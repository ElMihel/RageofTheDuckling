using UnityEngine;

// IHittable und Co.: Schnittstellen, über die die Ente mit Gegnern redet (treffen, Schaden, betäuben, rammen, Panzer).
// Aufbau: nichts zu tun – die Gegner-Skripte benutzen sie.

// IHittable: alles, was vom Schnabel (oder Sturzflug) der Ente getroffen werden kann.
public interface IHittable
{
    // Treffer einstecken. Gibt true zurück, wenn der Treffer das Ziel besiegt hat.
    bool TakeHit(int damage, Vector2 direction, float force);
}

// IDamageSource: alles, was der Ente bei Berührung schadet.
public interface IDamageSource
{
    // Darf gerade Schaden machen? (z. B. nicht, wenn betäubt)
    bool CanDamagePlayer { get; }
    // So viele Herzen kostet eine Berührung
    int ContactDamage { get; }
}

// IStunnable: Gegner, die betäubt werden können (z. B. durch den Sturzflug von oben).
public interface IStunnable
{
    // Für duration Sekunden betäuben
    void Stun(float duration);
}

// IRammable: Gegner, die vom Stier-Dash der Ente gerammt werden können (z. B. wegschleudern, Krebs umwerfen).
public interface IRammable
{
    // Gerammt werden: direction = Flugrichtung, force = Wucht, damage = Schaden, stunTime = Betäubung
    void Ram(Vector2 direction, float force, int damage, float stunTime);
}

// IShielded: Gegner mit Panzer: Treffer aus dieser Richtung machen keinen Schaden (zählen nicht für Kette, Wut und Combo).
// Die Ente prallt ab (Schnabel) bzw. federt nur hoch (Sturzflug).
public interface IShielded
{
    // true = dieser Treffer prallt ab. hitDirection: Richtung des Treffers (z. B. (0,-1) = Sturzflug von oben)
    bool IsShielded(Vector2 hitDirection);
}