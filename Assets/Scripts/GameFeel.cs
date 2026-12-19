using UnityEngine;

// GameFeel: Hit-Stop – friert das Spiel für einen winzigen Moment ein, damit Treffer "knallen".
// Aufbau: nichts zu tun. Legt sich beim ersten Aufruf selbst an und bleibt über Szenenwechsel bestehen.
// Benutzen: GameFeel.HitStop(0.08f);
public class GameFeel : MonoBehaviour
{
    // =====================================================================
    // Interne Werte
    // =====================================================================

    static GameFeel instance;
    float stopUntil;   // bis zu dieser (echten) Zeit steht das Spiel
    bool stopping;     // läuft gerade ein Hit-Stop?

    // Das unsichtbare Objekt, das den Hit-Stop wieder beendet (wird beim ersten Aufruf angelegt)
    static GameFeel Instance
    {
        get
        {
            if (instance != null) return instance;
            var go = new GameObject("GameFeel");
            instance = go.AddComponent<GameFeel>();
            DontDestroyOnLoad(go);
            return instance;
        }
    }

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Spiel für duration Sekunden einfrieren (ein längerer Stop gewinnt gegen einen kürzeren)
    public static void HitStop(float duration)
    {
        var gf = Instance;
        gf.stopUntil = Mathf.Max(gf.stopUntil, Time.unscaledTime + duration);
        gf.stopping = true;
        Time.timeScale = 0f;
    }

    // =====================================================================
    // Unity
    // =====================================================================

    // Zeit wieder laufen lassen, sobald der Stop vorbei ist (nicht, wenn gerade das Pause-Menü offen ist)
    void Update()
    {
        if (!stopping || Time.unscaledTime < stopUntil) return;
        stopping = false;
        if (!PauseMenu.IsPaused) Time.timeScale = 1f;
    }
}