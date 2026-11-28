using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Schwarzblende zwischen Szenen. Legt sich beim ersten Benutzen selbst an (nichts einrichten nötig).
// Benutzen: SceneFader.LoadScene("Level1");
public class SceneFader : MonoBehaviour
{
    public static float fadeOutTime = 0.6f; // zu Schwarz
    public static float fadeInTime = 1.0f;  // aus Schwarz ins Bild

    // Läuft gerade ein Szenenwechsel? (dann blendet der Fader selbst ein)
    public static bool Busy => instance != null && instance.busy;

    static SceneFader instance;
    Image black;
    bool busy;

    // Beim ersten Aufruf ein Overlay-Canvas mit schwarzem Bild anlegen (bleibt über Szenenwechsel)
    static SceneFader Instance
    {
        get
        {
            if (instance != null) return instance;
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
            return instance;
        }
    }

    // Szene wechseln: ausblenden -> laden -> einblenden
    public static void LoadScene(string sceneName)
    {
        if (Instance.busy) return;
        Instance.StartCoroutine(Instance.FadeAndLoad(sceneName));
    }

    // Aktuelle Szene neu laden (Level-Reset)
    public static void ReloadCurrent() => LoadScene(SceneManager.GetActiveScene().name);

    // Nur aus Schwarz einblenden (z. B. beim Spielstart); time < 0 = Standardzeit
    public static void FadeInFromBlack(float time = -1f)
    {
        var self = Instance;
        self.black.color = Color.black;
        self.StartCoroutine(self.Fade(1f, 0f, time < 0f ? fadeInTime : time));
    }

    // Ablauf eines Szenenwechsels; währenddessen sind Klicks gesperrt
    IEnumerator FadeAndLoad(string sceneName)
    {
        busy = true;
        black.raycastTarget = true;
        yield return Fade(black.color.a, 1f, fadeOutTime);
        Time.timeScale = 1f;
        var op = SceneManager.LoadSceneAsync(sceneName);
        while (!op.isDone) yield return null;
        yield return null; // ein Frame warten, damit alles steht
        yield return Fade(1f, 0f, fadeInTime);
        black.raycastTarget = false;
        busy = false;
    }

    // Schwarz von from nach to überblenden (Echtzeit)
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