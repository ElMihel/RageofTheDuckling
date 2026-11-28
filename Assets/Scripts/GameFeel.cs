using UnityEngine;

// Hit-Stop: friert das Spiel für einen winzigen Moment ein, damit Treffer "knallen".
// Muss nicht in die Szene gezogen werden, erstellt sich selbst.
public class GameFeel : MonoBehaviour
{
    static GameFeel instance;
    float stopUntil;
    bool stopping;

    // Beim ersten Aufruf ein unsichtbares Objekt anlegen (bleibt über Szenenwechsel)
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

    // Spiel für duration Sekunden einfrieren (längerer Stop gewinnt)
    public static void HitStop(float duration)
    {
        var gf = Instance;
        gf.stopUntil = Mathf.Max(gf.stopUntil, Time.unscaledTime + duration);
        gf.stopping = true;
        Time.timeScale = 0f;
    }

    // Zeit wieder laufen lassen, sobald der Stop vorbei ist
    void Update()
    {
        if (!stopping || Time.unscaledTime < stopUntil) return;
        stopping = false;
        Time.timeScale = 1f;
    }
}