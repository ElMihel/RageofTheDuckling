using System.Collections;
using UnityEngine;

// Sfx: ein Sound mit Varianten, Lautstärke und zufälliger Tonhöhe. Erscheint im Inspector als aufklappbarer Block.
[System.Serializable]
public class Sfx
{
    [Tooltip("Ein oder mehrere Clips. Bei mehreren wird jedes Mal zufällig einer gewählt.")]
    public AudioClip[] clips;
    [Range(0f, 1f), Tooltip("Lautstärke")] public float volume = 0.8f;
    [Tooltip("Tonhöhe: zufällig zwischen den beiden Werten (1 = normal, 1.2 = höher, 0.8 = tiefer).")]
    public Vector2 pitch = new Vector2(0.95f, 1.05f);
    [Tooltip("Erst ab dieser Stelle abspielen (Sekunden). 0 = von Anfang an.")]
    public float startAt = 0f;
    [Tooltip("Höchstens so lange abspielen (Sekunden). 0 = ganzer Sound.")]
    public float maxLength = 0f;
    [Tooltip("Am Ende so lange ausblenden (Sekunden), damit es nicht abrupt abbricht.")]
    public float fadeOut = 0.05f;

    // Ist mindestens ein Clip eingetragen?
    public bool HasClip => clips != null && clips.Length > 0;

    // Kurzform: sfx.Play() statt SoundFX.Play(sfx)
    public AudioSource Play() => SoundFX.Play(this, 1f);
    // Kurzform mit Tonhöhen-Faktor
    public AudioSource Play(float pitchMultiplier) => SoundFX.Play(this, pitchMultiplier);
}

// SoundFX: spielt Sounds ab – 16 Kanäle, die reihum benutzt werden. Lautstärke = Sound × Spieler-Einstellung × Boost.
// Aufbau: nichts zu tun – legt sich beim ersten Benutzen selbst an.
public class SoundFX : MonoBehaviour
{
    // =====================================================================
    // Interne Werte
    // =====================================================================

    const int SourceCount = 16;

    static SoundFX instance;
    AudioSource[] sources;
    Coroutine[] fades;
    int next;

    // Beim ersten Aufruf ein unsichtbares Objekt mit 16 Audio Sources anlegen (bleibt über Szenenwechsel)
    static SoundFX Instance
    {
        get
        {
            if (instance != null) return instance;
            var go = new GameObject("SoundFX");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SoundFX>();
            instance.sources = new AudioSource[SourceCount];
            instance.fades = new Coroutine[SourceCount];
            for (int i = 0; i < SourceCount; i++)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f; // 2D-Sound
                instance.sources[i] = s;
            }
            return instance;
        }
    }

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Sound abspielen und die Quelle zurückgeben (zum vorzeitigen Stoppen)
    public static AudioSource Play(Sfx sfx, float pitchMultiplier = 1f) => Play(sfx, pitchMultiplier, 1f, 0f);

    // Sound mit Lautstärke-Faktor (z. B. nach Entfernung) und Stereo-Position (-1 = links, 1 = rechts) abspielen
    public static AudioSource Play(Sfx sfx, float pitchMultiplier, float volumeMultiplier, float pan)
    {
        if (volumeMultiplier <= 0.001f) return null;
        if (sfx == null || !sfx.HasClip) return null;
        var clip = sfx.clips[Random.Range(0, sfx.clips.Length)];
        if (!clip) return null;

        var self = Instance;
        int index = self.next;
        self.next = (self.next + 1) % SourceCount;
        var src = self.sources[index];

        src.pitch = Random.Range(sfx.pitch.x, sfx.pitch.y) * pitchMultiplier;
        // Gesamt-Lautstärke aller Sounds (Spieler-Einstellung × Lautstärke aus "SoundSettings"); Musik ist davon getrennt
        src.volume = Mathf.Clamp01(sfx.volume * volumeMultiplier * SoundVolume.Value * SoundSettings.Boost);
        src.panStereo = Mathf.Clamp(pan, -1f, 1f);
        src.clip = clip;
        src.time = Mathf.Clamp(sfx.startAt, 0f, Mathf.Max(0f, clip.length - 0.01f));
        src.Play();

        // altes Ausblenden auf diesem Kanal abbrechen; gekürzte Sounds nach maxLength ausblenden
        if (self.fades[index] != null) self.StopCoroutine(self.fades[index]);
        self.fades[index] = sfx.maxLength > 0f ? self.StartCoroutine(self.StopAfter(src, sfx)) : null;
        return src;
    }

    // Einen laufenden Sound weich ausblenden und stoppen (nur, wenn noch derselbe Clip läuft)
    public static void FadeOut(AudioSource src, AudioClip expectedClip, float time = 0.08f)
    {
        if (src == null || !src.isPlaying || src.clip != expectedClip || instance == null) return;
        int index = System.Array.IndexOf(instance.sources, src);
        if (index < 0) return;
        if (instance.fades[index] != null) instance.StopCoroutine(instance.fades[index]);
        instance.fades[index] = instance.StartCoroutine(instance.FadeRoutine(src, time));
    }

    // =====================================================================
    // Ausblenden
    // =====================================================================

    // Nach maxLength ausblenden und stoppen (Echtzeit; Pitch verändert die Dauer mit)
    IEnumerator StopAfter(AudioSource src, Sfx sfx)
    {
        float length = sfx.maxLength / Mathf.Max(0.01f, Mathf.Abs(src.pitch));
        float fade = Mathf.Min(sfx.fadeOut, length);
        yield return new WaitForSecondsRealtime(length - fade);
        yield return FadeRoutine(src, fade);
    }

    // Lautstärke über time Sekunden auf 0 ziehen, dann stoppen
    IEnumerator FadeRoutine(AudioSource src, float time)
    {
        float startVolume = src.volume, t = 0f;
        while (t < time)
        {
            t += Time.unscaledDeltaTime;
            src.volume = Mathf.Lerp(startVolume, 0f, t / time);
            yield return null;
        }
        src.Stop();
    }
}

// SoundVolume: Gesamt-Lautstärke aller Sounds für den Spieler (0–1, wird gespeichert). Musik ist getrennt (MusicVolume).
// Eingestellt wird sie im Einstellungs-Menü (SettingsMenu).
public static class SoundVolume
{
    const string Key = "SoundVolume";
    static float? cached;

    // Lautstärke lesen (einmal aus dem Speicher) bzw. setzen und speichern
    public static float Value
    {
        get { if (cached == null) cached = PlayerPrefs.GetFloat(Key, 1f); return cached.Value; }
        set { cached = Mathf.Clamp01(value); PlayerPrefs.SetFloat(Key, cached.Value); PlayerPrefs.Save(); }
    }
}