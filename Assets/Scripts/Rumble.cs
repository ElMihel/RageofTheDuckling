using UnityEngine;
using UnityEngine.InputSystem;

// Rumble: Controller-Vibration. Von überall aufrufbar: Rumble.Play(stärke links, stärke rechts, dauer)
//  - links  = tiefer, schwerer Motor (dumpfes Wummern)
//  - rechts = hoher, leichter Motor (feines Surren)
// Läuft in echter Zeit (auch im Hit-Stop), klingt zum Ende hin aus, stärkere Vibration ersetzt schwächere.
// Aufbau: nichts zu tun – legt sich beim ersten Aufruf selbst an.
public class Rumble : MonoBehaviour
{
    // =====================================================================
    // Interne Werte
    // =====================================================================

    static Rumble runner;
    float low, high, timeLeft, duration;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Gesamtstärke 0..1 (Einstellungen: Vibration an/aus), wird gespeichert
    public static float Strength
    {
        get => PlayerPrefs.GetFloat("RumbleStrength", 1f);
        set { PlayerPrefs.SetFloat("RumbleStrength", Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }

    // Vibration abspielen. Vector3 aus dem Inspector: x = links (tief), y = rechts (hoch), z = Dauer in Sekunden
    public static void Play(Vector3 r) => Play(r.x, r.y, r.z);

    // Vibration abspielen (Stärke links, Stärke rechts, Dauer in Sekunden)
    public static void Play(float lowMotor, float highMotor, float seconds)
    {
        if (seconds <= 0f || Strength <= 0f || Gamepad.current == null) return;
        if (!runner)
        {
            var go = new GameObject("Rumble");
            DontDestroyOnLoad(go);
            runner = go.AddComponent<Rumble>();
        }
        runner.Begin(lowMotor, highMotor, seconds);
    }

    // Sofort aus (z. B. Pause-Menü)
    public static void Stop()
    {
        if (runner) runner.timeLeft = 0f;
        Gamepad.current?.SetMotorSpeeds(0f, 0f);
    }

    // =====================================================================
    // Unity
    // =====================================================================

    // Jedes Bild: Motoren setzen, zum Ende hin leiser werden
    void Update()
    {
        var gp = Gamepad.current;
        if (gp == null) return;
        if (timeLeft <= 0f) { gp.SetMotorSpeeds(0f, 0f); return; }
        timeLeft -= Time.unscaledDeltaTime;
        float k = Mathf.Sqrt(Mathf.Clamp01(timeLeft / Mathf.Max(0.01f, duration)));
        float s = Strength;
        gp.SetMotorSpeeds(low * k * s, high * k * s);
    }

    // Nie weitervibrieren, wenn das Spiel den Fokus verliert, pausiert oder beendet wird
    void OnApplicationFocus(bool focus) { if (!focus) Stop(); }
    void OnApplicationPause(bool pause) { if (pause) Stop(); }
    void OnDisable() => Gamepad.current?.SetMotorSpeeds(0f, 0f);
    void OnApplicationQuit() => Gamepad.current?.SetMotorSpeeds(0f, 0f);

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Neue Vibration starten – außer sie ist schwächer als das, was gerade noch läuft
    void Begin(float l, float h, float seconds)
    {
        float k = duration > 0f ? timeLeft / duration : 0f;
        if (timeLeft > 0f && Mathf.Max(l, h) < Mathf.Max(low, high) * k) return;
        low = Mathf.Clamp01(l);
        high = Mathf.Clamp01(h);
        duration = timeLeft = seconds;
    }
}