using System.Collections.Generic;
using UnityEngine;

// SecretArea: geheime Stelle. Solange die Ente draußen ist, verdecken "Covers" (z. B. Erde, Felsen, Schilf davor) den Raum.
// Geht die Ente rein, werden sie durchsichtig, und beim ersten Mal kommt ein kleiner "Geheimnis gefunden"-Sound.
// Von unten oder aus einer angrenzenden Höhle kann man auch kurz reinschauen.
// Aufbau: leeres Objekt über dem ganzen geheimen Raum, Box Collider 2D (wird automatisch zum Trigger), dieses Skript drauf.
[RequireComponent(typeof(Collider2D))]
public class SecretArea : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Sprites, die den Raum von außen verdecken (vor der Ente, höhere Order in Layer)")]
    public SpriteRenderer[] covers;
    [Tooltip("Rissige Wände, die diese Höhle verschließen. Leer = die vom SoundBlocker auf diesem Objekt.\n" +
             "Sobald eine davon kaputt ist ODER die Ente einmal drin war, ist die Höhle für immer offen.")]
    public BreakableWall[] walls;
    [Range(0f, 1f), Tooltip("So durchsichtig werden die Covers, wenn die Höhle offen ist (0 = ganz weg)")]
    public float revealAlpha = 0f;
    [Tooltip("Wie schnell die Covers ein-/ausblenden")]
    public float fadeSpeed = 4f;

    [Header("Reinspähen (von unten / aus einer anderen Höhle)")]
    [Tooltip("So nah (Einheiten) muss eine andere Höhle bzw. die Ente von unten dran sein, damit man durchschaut.")]
    public float peekDistance = 3f;
    [Tooltip("So viel tiefer als der Höhlenboden muss die Ente sein, damit 'von unten' zählt (daneben stehen deckt nichts auf)")]
    public float belowMargin = 0.5f;
    [Range(0f, 1f), Tooltip("Ente ist direkt unter der Höhle: so durchsichtig wird das Cover (1 = ganz offen)")]
    public float fromBelowAmount = 1f;
    [Range(0f, 1f), Tooltip("Ist die Ente in einer ANDEREN Höhle direkt daneben/darunter: so weit wird dieses Cover durchsichtig (1 = ganz)")]
    public float fromOtherCave = 1f;
    [Tooltip("Sound beim ersten Betreten")]
    public Sfx foundSound;

    // =====================================================================
    // Für andere Skripte (Minikarte)
    // =====================================================================

    // Ist die Höhle schon offen (aufgebrochen oder betreten)? Wo ist sie? Was verdeckt sie?
    public bool IsOpen => inside;
    public Bounds AreaBounds => (area ? area : GetComponent<Collider2D>()).bounds;
    public static List<SecretArea> All => all;
    public SpriteRenderer[] Covers => covers;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static readonly List<SecretArea> all = new List<SecretArea>();
    Collider2D area;
    Transform duck;
    float[] baseAlpha;              // Start-Durchsichtigkeit der Covers
    bool inside, found;             // offen? schon mal entdeckt (Sound)?
    bool duckInsideNow;             // gerade in diesem Bild drin (für das Reinspähen der anderen Höhlen)
    float reveal;                   // 0 = verdeckt, 1 = ganz offen
    bool peekingBelow;              // schaut gerade von unten rein?
    float peekSwitchTimer;
    float otherCaveHold;            // Nachlauf: Ente war eben noch in einer angrenzenden Höhle

    // =====================================================================
    // Unity
    // =====================================================================

    // Bereich als Trigger, Start-Durchsichtigkeit merken, Wände ggf. vom SoundBlocker übernehmen
    void Awake()
    {
        area = GetComponent<Collider2D>();
        area.isTrigger = true;
        area.enabled = true;
        baseAlpha = new float[covers.Length];
        for (int i = 0; i < covers.Length; i++) if (covers[i]) baseAlpha[i] = covers[i].color.a;
        if (walls == null || walls.Length == 0)
        {
            var sb = GetComponent<SoundBlocker>();
            if (sb) walls = sb.walls;
        }
    }

    // In die Liste aller Höhlen ein- bzw. austragen
    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    // Covers weich ein-/ausblenden (offen, Reinspähen oder verdeckt)
    void Update()
    {
        reveal = Mathf.MoveTowards(reveal, inside ? 1f : PeekTarget(), Time.deltaTime * fadeSpeed);
        for (int i = 0; i < covers.Length; i++)
        {
            if (!covers[i]) continue;
            Color c = covers[i].color;
            c.a = Mathf.Lerp(baseAlpha[i], revealAlpha, reveal);
            covers[i].color = c;
            covers[i].enabled = c.a > 0.001f; // ganz durchsichtig = aus, beim Wegschauen wieder an
        }
    }

    // Ente drin? Jedes Frame direkt prüfen (zuverlässiger als Enter/Exit, die Ente hat mehrere Collider)
    void LateUpdate()
    {
        if (!duck) { var d = FindFirstObjectByType<DuckController>(); if (d) duck = d.transform; }
        if (!duck) return;
        Vector2 p = duck.position;
        duckInsideNow = area.OverlapPoint(p) || area.OverlapPoint(p + Vector2.up * 0.4f);
        if (!inside && (WallBroken() || duckInsideNow))
        {
            inside = true; // einmal offen = bleibt offen (auch beim Hochspringen oder Rausgehen)
            if (!found) { found = true; SoundFX.Play(foundSound); }
        }
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Ist eine der Wände kaputt?
    bool WallBroken()
    {
        if (walls == null) return false;
        foreach (var w in walls) if (w && w.IsBroken) return true;
        return false;
    }

    // Ente nah dran, aber noch draußen: kommt sie von unten oder steckt in einer anderen Höhle? Dann dezent reinschauen
    // (von oben über die Wiese laufen verrät nichts)
    float PeekTarget()
    {
        if (!duck) return 0f;
        Vector2 p = duck.position;

        // Ente in einer anderen Höhle, die an diese angrenzt (z. B. Gang darunter): ganz durchschauen, egal wie lang der Gang ist
        foreach (var a in all)
        {
            if (a == this || !a.duckInsideNow) continue;
            var gap = area.Distance(a.area);
            if (!gap.isValid || gap.distance <= peekDistance) { otherCaveHold = 0.8f; return fromOtherCave; }
        }
        // kurz nachhalten: rutscht die Ente beim Springen kurz aus der anderen Höhle raus, blinkt das Cover sonst
        if (otherCaveHold > 0f) { otherCaveHold -= Time.deltaTime; return fromOtherCave; }

        // von draußen WIRKLICH unter der Höhle (nicht daneben!) und nah dran.
        // Mit Spielraum: einmal am Reinschauen, hört es erst auf, wenn die Ente klar weggeht
        // (sonst blendet das Cover an der Grenze dauernd ein und aus)
        var b = area.bounds;
        // (großzügig, damit Hochspringen im Schacht darunter das Cover nicht dauernd an- und ausmacht)
        float extra = peekingBelow ? 0.6f : 0f;
        bool belowX = p.x > b.min.x + 0.2f - extra && p.x < b.max.x - 0.2f + extra; // waagerecht unter der Höhle
        bool belowY = p.y < b.min.y - belowMargin + extra;                            // deutlich tiefer als ihr Boden
        bool near = b.min.y - p.y <= peekDistance + (peekingBelow ? 2.5f : 0f);       // offen bleibt es auch etwas tiefer
        bool want = belowX && belowY && near;
        if (want != peekingBelow)
        {
            peekSwitchTimer += Time.deltaTime;
            float wait = want ? 0.2f : 0.8f;   // aufmachen schnell, zumachen erst, wenn die Ente klar weg ist
            if (peekSwitchTimer >= wait) { peekingBelow = want; peekSwitchTimer = 0f; }
        }
        else peekSwitchTimer = 0f;
        return peekingBelow ? fromBelowAmount : 0f;
    }
}