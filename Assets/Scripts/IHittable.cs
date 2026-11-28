using UnityEngine;

// Alles, was vom Schnabel der Ente getroffen werden kann.
public interface IHittable
{
    // Treffer einstecken. Gibt true zurück, wenn der Treffer das Ziel besiegt hat.
    bool TakeHit(int damage, Vector2 direction, float force);
}

// Alles, was der Ente bei Berührung schadet.
public interface IDamageSource
{
    // Darf gerade Schaden machen? (z. B. nicht, wenn betäubt)
    bool CanDamagePlayer { get; }
    // So viele Herzen kostet eine Berührung
    int ContactDamage { get; }
}

// Gegner, die betäubt werden können (z. B. durch den Sturzflug von oben).
public interface IStunnable
{
    // Für duration Sekunden betäuben
    void Stun(float duration);
}