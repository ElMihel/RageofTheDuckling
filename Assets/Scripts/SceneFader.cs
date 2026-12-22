using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// SceneFader: Schwarzblende zwischen Szenen – Bild UND Ton werden aus- und wieder eingeblendet.
// Benutzen: SceneFader.LoadScene("Level1");
// Aufbau: nichts zu tun – legt sich beim ersten Benutzen selbst an.
public class SceneFader : MonoBehaviour
{
    // =====================================================================
    // Einstellungen (im Code)
    // =====================================================================

    public static float fadeOutTime = 0.6f; // zu Schwarz
    public static float fadeInTime = 1.0f;  // aus Schwarz ins Bild

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static SceneFader instance;
    Image black;
    bool busy;

    // Das unsichtbare Objekt mit dem schwarzen Bild über allem (wird beim ersten Aufruf angelegt)
    static SceneFader Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("SceneFader");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<SceneFader>();

                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 10000; // über allem
                var imgGo = new GameObject("Schwarz", typeof(RectTransform), typeof(Image));
                imgGo.transform.SetParent(go.transform, false);
                var rt = (RectTransform)imgGo.transform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                instance.black = imgGo.GetComponent<Image>();
                instance.black.color = new Color(0f, 0f, 0f, 0f);
                instance.black.raycastTarget = false;
            }
            return instance;
        }
    }

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Läuft gerade ein Szenenwechsel? (dann blendet der Fader selbst ein)
    public static bool Busy => instance != null && instance.busy;

    // Szene wechseln: ausblenden -> laden -> einblenden
    public static void LoadScene(string sceneName)
    {
        if (Instance.busy) return;
        Instance.StartCoroutine(Instance.FadeAndLoad(sceneName));
    }

    // Aktuelle Szene neu laden (Level-Reset)
    public static void ReloadCurrent() => LoadScene(SceneManager.GetActiveScene().name);

    // Nur aus Schwarz einblenden (z. B. beim Spielstart)
    public static void FadeInFromBlack(float time = -1f)
    {
        var self = Instance;
        self.black.color = Color.black;
        self.StartCoroutine(self.Fade(1f, 0f, time < 0f ? fadeInTime : time));
    }

    // =====================================================================
    // Blenden
    // =====================================================================

    // Bild und Ton ausblenden, Szene laden, Ton wieder an, Bild einblenden (keine Klicks währenddessen)
    IEnumerator FadeAndLoad(string sceneName)
    {
        busy = true;
        black.raycastTarget = true; // während der Blende keine Klicks
        // Bild UND Ton gleichzeitig ausblenden – außer die Musik läuft in die neue Szene weiter (z. B. Boss-Intro → Boss)
        bool keepSound = LevelMusic.ContinuesInto(sceneName);
        float startVol = AudioListener.volume;
        float t0 = 0f, a0 = black.color.a;
        while (t0 < fadeOutTime)
        {
            t0 += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t0 / fadeOutTime);
            black.color = new Color(0f, 0f, 0f, Mathf.Lerp(a0, 1f, k));
            if (!keepSound) AudioListener.volume = Mathf.Lerp(startVol, 0f, k);
            yield return null;
        }
        black.color = Color.black;
        if (!keepSound) AudioListener.volume = 0f;
        Time.timeScale = 1f;
        var op = SceneManager.LoadSceneAsync(sceneName);
        while (!op.isDone) yield return null;
        yield return null; // ein Frame warten, damit alles steht
        // Ton wieder an (die Musik der neuen Szene blendet sich selbst langsam ein)
        AudioListener.volume = 1f;
        yield return Fade(1f, 0f, fadeInTime);
        black.raycastTarget = false;
        busy = false;
    }

    // Schwarz von from nach to überblenden (echte Zeit)
    IEnumerator Fade(float from, float to, float time)
    {
        float t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            black.color = new Color(0f, 0f, 0f, Mathf.Lerp(from, to, t / time));
            yield return null;
        }
        black.color = new Color(0f, 0f, 0f, to);
    }
}