using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// BossIntro: "DUCKLING VS MR. PIKE"-Bildschirm vor einem Bosskampf (wie bei Binding of Isaac).
// Ablauf: aus Schwarz einblenden -> Ente steht auf dem Steg, "DUCKLING" knallt rein -> "VS" knallt rein
// -> Blasen, der Hecht schießt mit Spritzern aus dem Wasser, "MR. PIKE" knallt rein -> kurz stehen -> nächste Szene.
// Aufbau: eigene Szene (z. B. "BossIntro_Pike") mit Main Camera und einem leeren Objekt mit diesem Skript.
// Bilder eintragen. Im LevelEnd von Level 1 diese Szene als "Next Scene Name" eintragen. Baut sich selbst auf.
// Testen: Szene starten. Ist "Next Scene Name" leer, läuft das Intro in Schleife (R = sofort von vorne).
// Alle Werte wirken live im Play Mode. Mit "Preview Time" hältst du einen Moment an, um Positionen einzustellen.
public class BossIntro : MonoBehaviour
{
    // Ein Bild im Intro: Sprite, Position, Größe
    [System.Serializable]
    public class Part
    {
        [Tooltip("Bild")]
        public Sprite sprite;
        [Tooltip("Position (Pixel bei 1920x1080, 0/0 = Bildschirmmitte). Steg und Hecht: Bildmitte. Ente und Spritzer: Unterkante Mitte")]
        public Vector2 position;
        [Tooltip("Höhe in Pixeln (die Breite ergibt sich aus dem Bild)")]
        public float height = 400f;
        [Tooltip("Spiegeln (andere Blickrichtung)")]
        public bool flipX;

        // Leerer Konstruktor für Unity, zweiter mit Startwerten
        public Part() { }
        public Part(Vector2 pos, float h) { position = pos; height = h; }
    }

    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Ablauf")]
    [Tooltip("Szene nach dem Intro (die Boss-Arena). Leer = Test: Das Intro läuft in Schleife")]
    public string nextSceneName = "";
    [Tooltip("Mit Sprung / Start / Enter / Leertaste überspringen")]
    public bool canSkip = true;

    [Header("Bilder")]
    [Tooltip("Hintergrund (1920x1080), füllt immer den ganzen Bildschirm")]
    public Sprite background;
    public Part bridge = new Part(new Vector2(-598f, -160f), 760f);
    [Tooltip("Ente. Position = Unterkante Mitte (da, wo die Füße stehen)")]
    public Part duck = new Part(new Vector2(-384f, -313f), 480f);
    public Part pike = new Part(new Vector2(480f, 160f), 620f);
    [Tooltip("Spritzer beim Rausschießen. Position = Unterkante Mitte")]
    public Part splash = new Part(new Vector2(420f, -150f), 270f);
    [Tooltip("Höhe der Wasserlinie im Hintergrund (Pixel, 0 = Mitte). Hier entstehen Blasen und Tropfen")]
    public float waterLineY = -75f;
    [Tooltip("Unterhalb dieser Höhe ist der Hecht unsichtbar (er steckt noch im Wasser).\n" +
             "Weiter runter = mehr vom Hecht zu sehen. Hast du den Hecht tiefer gesetzt, diesen Wert mit runterziehen")]
    public float pikeHideBelowY = -75f;

    [Header("Zoom")]
    [Range(1f, 2f), Tooltip("Wie nah die Szene ist (1 = ganzer Hintergrund). Texte bleiben gleich groß")]
    public float zoom = 1f;
    [Tooltip("Auf diesen Punkt wird gezoomt (Pixel, 0/0 = Mitte)")]
    public Vector2 zoomFocus = Vector2.zero;
    [Range(0f, 0.3f), Tooltip("Ranzoomen bis der Hecht kommt (0.05 = 5 % näher, 0 = aus)")]
    public float zoomIn = 0.05f;
    [Tooltip("Wann das Ranzoomen anfängt (Sekunden ab Start, 0.9 = zusammen mit \"DUCKLING\")")]
    public float zoomInAt = 0.9f;
    [Tooltip("Ranzoomen: in so vielen Sekunden ist der Großteil geschafft (klein = zackiger), der Rest gleitet aus")]
    public float zoomInTime = 0.3f;
    [Range(0f, 0.1f), Tooltip("Danach kriecht der Zoom bis zum Hecht noch langsam weiter ran (0 = aus)")]
    public float zoomInCreep = 0.02f;
    [Tooltip("Kommt der Hecht, zoomt es zurück: so lange dauert der zackige Teil (klein = zackiger)")]
    public float zoomBackTime = 0.15f;
    [Range(0f, 1f), Tooltip("So viel vom Rauszoomen passiert zackig (0.6 = 60 %). Der Rest gleitet langsam bis ins Schwarze")]
    public float zoomBackSnap = 0.6f;
    [Range(0f, 0.3f), Tooltip("Wohin zurückgezoomt wird (0 = ganz zurück auf Zoom, 0.02 = bleibt 2 % näher)")]
    public float zoomAfterPike = 0f;

    [Header("Texte")]
    [Tooltip("Schrift der Namen. Leer = Standard-Schrift von TextMeshPro")]
    public TMP_FontAsset font;
    [Tooltip("Schrift für \"VS\". Leer = wie die Namen")]
    public TMP_FontAsset vsFont;
    public string duckName = "DUCKLING";
    public Vector2 duckNamePosition = new Vector2(-460f, -430f);
    public string pikeName = "MR. PIKE";
    public Vector2 pikeNamePosition = new Vector2(480f, -430f);
    public string vsText = "VS";
    public Vector2 vsPosition = new Vector2(0f, 40f);
    [Tooltip("Schriftgröße der Namen und von \"VS\"")]
    public float nameSize = 110f;
    public float vsSize = 220f;
    [Tooltip("Farben der Namen und von \"VS\"")]
    public Color nameColor = Color.white;
    public Color vsColor = new Color(1f, 0.85f, 0.2f);
    [Tooltip("Umriss der Texte (nur bei normalen TextMeshPro-Schriften). Breite 0 = aus")]
    public Color outlineColor = Color.black;
    [Range(0f, 0.5f)] public float outlineWidth = 0.25f;

    [Header("Zeiten (Sekunden ab Start)")]
    [Tooltip("So lange dauert das Einblenden aus Schwarz")]
    public float fadeInTime = 0.6f;
    [Tooltip("Wann \"DUCKLING\" reinknallt")]
    public float duckNameAt = 0.9f;
    [Tooltip("Wann \"VS\" reinknallt")]
    public float vsAt = 1.7f;
    [Tooltip("Wann der Hecht aus dem Wasser schießt (kurz davor blubbert es)")]
    public float pikeAt = 2.6f;
    [Tooltip("So lange braucht er (zackig) bis zu seiner Position, danach gleitet er immer langsamer weiter")]
    public float pikeRiseTime = 0.35f;
    [Tooltip("So weit gleitet er danach noch weiter, immer langsamer (Pixel, 0 = bleibt stehen)")]
    public float pikeDriftDistance = 120f;
    [Tooltip("Von hier kommt der Hecht, gemessen von seiner End-Position (Pixel).\n" +
             "0/-600 = gerade von unten, 250/-600 = schräg von rechts unten, -250/-600 = schräg von links unten")]
    public Vector2 pikeComeFrom = new Vector2(250f, -600f);
    [Range(-90f, 90f), Tooltip("Drehung beim Rausschießen (Grad). Negativ = Nase mehr nach oben")]
    public float pikeStartTilt = -35f;
    [Range(-90f, 90f), Tooltip("Drehung, wenn er an seiner Position angekommen ist (Grad, 0 = wie im Bild)")]
    public float pikeEndTilt = 0f;
    [Tooltip("So weit dreht er sich danach noch weiter, immer langsamer (Grad, + = gegen den Uhrzeigersinn, 0 = keine Drehung)")]
    public float pikeDriftRotation = 12f;
    [Tooltip("So viel später als der Hecht knallt \"MR. PIKE\" rein")]
    public float pikeNameDelay = 0.2f;
    [Tooltip("Wann es weitergeht (zur nächsten Szene)")]
    public float endAt = 5f;

    [Header("Wucht")]
    [Tooltip("So groß starten die Texte, bevor sie reinknallen")]
    public float slamScale = 2.5f;
    [Tooltip("So lange dauert das Reinknallen")]
    public float slamTime = 0.15f;
    [Tooltip("Bildschirm-Wackeln beim Reinknallen (Pixel) und wie lange es dauert")]
    public float shakeStrength = 18f;
    public float shakeTime = 0.3f;
    [Range(0f, 1f), Tooltip("Weißer Blitz beim Reinknallen (0 = aus)")]
    public float flashStrength = 0.5f;

    [Header("Zeitlupe beim Hecht")]
    [Tooltip("Wie lange der zackige Teil dauert, bevor es in die Zeitlupe gleitet (Sekunden). Klein = kurzer harter Platsch")]
    public float slowMoAfter = 0.15f;
    [Range(0.02f, 1f), Tooltip("Tempo der Zeitlupe für Spritzer und Tropfen (0.1 = zehnmal langsamer, 1 = keine Zeitlupe)")]
    public float slowMoSpeed = 0.12f;
    [Tooltip("Wie lange alles nachgleitet (Hecht, Drehung, Spritzer, Tropfen), Sekunden.\n" +
             "Groß = gleitet gleichmäßig bis ins Schwarze, klein = kommt früher fast zur Ruhe")]
    public float driftTime = 3f;

    [Header("Spritzer")]
    [Tooltip("Form des Spritzers: Breite und Höhe (Y kleiner = flacher, X größer = breiter)")]
    public Vector2 splashShape = new Vector2(1.1f, 0.7f);
    [Tooltip("Größe am Anfang des Platschs (0.4 / 0.1 = schmal und ganz flach)")]
    public Vector2 splashStartSize = new Vector2(0.4f, 0.1f);
    [Tooltip("So lange dauert der Platsch bis zur vollen Größe (in Zeitlupen-Zeit, kleiner = schneller)")]
    public float splashPopTime = 0.15f;
    [Tooltip("Danach wächst er weiter: Breite und Höhe (in Zeitlupe, wird nie ganz langsam null)")]
    public Vector2 splashKeepGrowing = new Vector2(1.2f, 0.5f);

    [Header("Tropfen")]
    [Tooltip("Anzahl Wassertropfen beim Rausschießen (wirkt beim nächsten Start)")]
    public int dropletCount = 18;
    [Tooltip("Wo Tropfen und Blasen herkommen: verschoben von der Wasserlinie unter dem Spritzer (Pixel)")]
    public Vector2 dropletOffset = Vector2.zero;
    [Tooltip("Farben der Tropfen und Blasen")]
    public Color[] dropletColors = { new Color(0.48f, 0.75f, 0.84f), new Color(0.05f, 0.58f, 0.75f) };
    [Tooltip("Controller-Vibration beim Reinknallen (links, rechts, Sekunden)")]
    public Vector3 rumbleSlam = new Vector3(0.4f, 0.2f, 0.15f);
    public Vector3 rumblePike = new Vector3(1f, 0.6f, 0.4f);

    [Header("Sounds")]
    [Tooltip("Am Anfang (z. B. Trommelwirbel oder Musik-Stich)")]
    public Sfx introSound;
    public Sfx duckNameSound;
    public Sfx vsSound;
    [Tooltip("Blubbern kurz vor dem Hecht")]
    public Sfx bubbleSound;
    public Sfx splashSound;
    public Sfx pikeNameSound;

    [Header("Test")]
    [Tooltip("Zeit anhalten bei dieser Sekunde, um Positionen einzustellen (z. B. 4 = alles ist zu sehen). -1 = normal ablaufen")]
    public float previewTime = -1f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    const float BubbleLead = 0.5f;   // so lange vor dem Hecht blubbert es
    const int BubbleCount = 7;
    const float Gravity = 2200f;     // für die Tropfen (Pixel/s²)
    const float TestFadeTime = 0.5f; // im Test: am Ende kurz schwarz, dann von vorne

    // Ein Tropfen oder eine Blase (Werte werden beim Aufbau einmal ausgewürfelt)
    struct Drop { public Image img; public Vector2 offset, velocity; public float size, life, delay; }

    RectTransform canvasRect, root, world, pikeMask;
    Image bgImg, bridgeImg, duckImg, pikeImg, splashImg, flashImg, blackImg;
    TextMeshProUGUI duckLabel, vsLabel, pikeLabel;
    readonly List<Drop> droplets = new List<Drop>();
    readonly List<Drop> bubbles = new List<Drop>();
    Sprite circleSprite;

    float time;              // Sekunden seit Start
    float lastTime;          // für die Sound-Zeitpunkte
    bool loading;            // nächste Szene wird schon geladen
    float loadingSince;      // wann das Laden angefordert wurde (für den Notfall-Wechsel)
    bool lookDirty = true;   // Schrift, Farben, Bilder neu übernehmen

    // =====================================================================
    // Unity
    // =====================================================================

    // Alles aufbauen und loslegen
    void Awake()
    {
        Build();
        Restart();
    }

    // Im Play Mode im Inspector geändert: Aussehen neu übernehmen
    void OnValidate() => lookDirty = true;

    // Jedes Bild (echte Zeit): Zeit weiterzählen, Sounds auslösen, alles an die Zeit anpassen
    void Update()
    {
        if (lookDirty) ApplyLook();

        bool preview = previewTime >= 0f;
        if (preview) time = previewTime;
        else
        {
            time += Time.unscaledDeltaTime;
            FireEvents(lastTime, time);
            HandleInput();
            HandleEnd();
        }
        lastTime = time;

        Animate(time);
    }

    // Rechtsklick auf die Komponente im Play Mode: Intro von vorne abspielen
    [ContextMenu("Von vorne abspielen")]
    void Restart()
    {
        time = 0f;
        lastTime = -0.01f;
        loading = false;
    }

    // =====================================================================
    // Ablauf
    // =====================================================================

    // Sounds und Vibration zu den eingestellten Zeitpunkten
    void FireEvents(float from, float to)
    {
        if (Crossed(0f, from, to)) SoundFX.Play(introSound);
        if (Crossed(duckNameAt, from, to)) { SoundFX.Play(duckNameSound); Rumble.Play(rumbleSlam); }
        if (Crossed(vsAt, from, to)) { SoundFX.Play(vsSound); Rumble.Play(rumbleSlam); }
        if (Crossed(pikeAt - BubbleLead, from, to)) SoundFX.Play(bubbleSound);
        if (Crossed(pikeAt, from, to)) { SoundFX.Play(splashSound); Rumble.Play(rumblePike); }
        if (Crossed(pikeAt + pikeNameDelay, from, to)) { SoundFX.Play(pikeNameSound); Rumble.Play(rumbleSlam); }
    }

    // Überspringen (Sprung / Start / Enter / Leertaste) und im Test R = von vorne
    void HandleInput()
    {
        var kb = Keyboard.current;
        var pad = Gamepad.current;
        if (Testing && kb != null && kb.rKey.wasPressedThisFrame) { Restart(); return; }
        if (!canSkip || loading || time < 0.3f || time >= endAt) return;

        bool skip = (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                 || (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame));
        if (skip) time = Mathf.Max(time, endAt);
    }

    // Am Ende: nächste Szene laden (Blende macht der SceneFader). Im Test: kurz schwarz, dann von vorne
    void HandleEnd()
    {
        if (time < endAt) return;
        if (!Testing)
        {
            if (!loading)
            {
                loading = true;
                loadingSince = time;
                if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
                    Debug.LogError("BossIntro: Szene \"" + nextSceneName + "\" gibt es nicht oder sie fehlt in File → Build Profiles → Scene List.");
                SceneFader.LoadScene(nextSceneName);
            }
            // Notfall: hat der Fader nach 3 s nicht gewechselt (z. B. noch beschäftigt), direkt laden
            else if (time - loadingSince > 3f && Application.CanStreamedLevelBeLoaded(nextSceneName))
            {
                loadingSince = float.MaxValue;
                Debug.LogWarning("BossIntro: Szenenwechsel hing – lade \"" + nextSceneName + "\" direkt.");
                Time.timeScale = 1f;
                AudioListener.volume = 1f;
                SceneManager.LoadScene(nextSceneName);
            }
            return;
        }
        if (time >= endAt + TestFadeTime + 0.3f) Restart();
    }

    // =====================================================================
    // Animation
    // =====================================================================

    // Alles so stellen, wie es zum Zeitpunkt t aussehen soll (darum klappt auch "Preview Time")
    void Animate(float t)
    {
        // Hintergrund füllt immer den ganzen Bildschirm (Seitenverhältnis bleibt)
        Vector2 cs = canvasRect.rect.size;
        float cover = Mathf.Max(cs.x / 1920f, cs.y / 1080f);
        bgImg.rectTransform.sizeDelta = new Vector2(1920f, 1080f) * cover;

        // Schwarz: am Anfang ausblenden, im Test am Ende wieder einblenden
        float black = 1f - Mathf.Clamp01(t / Mathf.Max(fadeInTime, 0.01f));
        if (Testing && previewTime < 0f) black = Mathf.Max(black, Mathf.Clamp01((t - endAt) / TestFadeTime));
        blackImg.color = new Color(0f, 0f, 0f, black);

        // Bildschirm wackeln und weiß blitzen bei jedem Reinknallen; vor dem Hecht leicht grummeln
        float pikeNameAt = pikeAt + pikeNameDelay;
        float hit = Mathf.Max(Mathf.Max(Decay(t - duckNameAt, shakeTime), Decay(t - vsAt, shakeTime)),
                              Mathf.Max(Decay(t - pikeAt, shakeTime * 1.5f), Decay(t - pikeNameAt, shakeTime)));
        float rumble = t > pikeAt - BubbleLead && t < pikeAt ? 0.25f : 0f;
        float shake = shakeStrength * Mathf.Max(hit, rumble);
        root.anchoredPosition = new Vector2(Noise(t, 0f), Noise(t, 50f)) * shake;
        float flash = Mathf.Max(Mathf.Max(Decay(t - duckNameAt, 0.15f), Decay(t - vsAt, 0.15f)), Decay(t - pikeNameAt, 0.15f));
        flashImg.color = new Color(1f, 1f, 1f, flashStrength * flash);

        // Zoom: alles außer den Texten um den Zoom-Punkt vergrößern (optional langsam näher)
        // bis zum Hecht ranzoomen, dann wieder raus – beides schnell und dann ausgleiten
        float zt = Mathf.Max(t - zoomInAt, 0f);
        float zin = zoomIn * (1f - Mathf.Exp(-3f * zt / Mathf.Max(zoomInTime, 0.01f)))
                  + zoomInCreep * Mathf.Clamp01(zt / Mathf.Max(pikeAt - zoomInAt, 0.01f));
        if (t > pikeAt)
        {
            // zackiger Teil + langsamer Teil, der erst ganz im Schwarzen fertig ist
            float kb = t - pikeAt;
            float fadeEnd = endAt + (Testing ? TestFadeTime : SceneFader.fadeOutTime) - pikeAt;
            float slow = Mathf.Clamp01(kb / Mathf.Max(fadeEnd, 0.01f));
            float done = zoomBackSnap * (1f - Mathf.Exp(-3f * kb / Mathf.Max(zoomBackTime, 0.01f)))
                       + (1f - zoomBackSnap) * (1f - (1f - slow) * (1f - slow));
            zin = Mathf.Lerp(zin, zoomAfterPike, done);
        }
        float z = zoom * (1f + zin);
        world.localScale = new Vector3(z, z, 1f);
        world.anchoredPosition = zoomFocus * (1f - z);

        // Steg steht still
        Place(bridgeImg, bridge, bridge.position, 0f, Vector2.one);

        // Ente: leichtes Atmen, beim "DUCKLING" ein kleiner Hüpfer (Squash & Stretch)
        float k = t - duckNameAt;
        float squash = k >= 0f ? 0.18f * Mathf.Exp(-k * 9f) * Mathf.Cos(k * 22f) : 0f;
        float breathe = Mathf.Sin(t * 2.4f) * 0.015f;
        Place(duckImg, duck, duck.position, 0f, new Vector2(1f + squash - breathe, 1f - squash + breathe));

        // Hecht: unter Wasser versteckt -> schießt (gerade oder schräg) raus -> gleitet in Zeitlupe immer weiter
        pikeMask.offsetMin = new Vector2(0f, pikeHideBelowY + cs.y * 0.5f);
        float p = t - pikeAt;
        float dist = pikeComeFrom.magnitude;
        float pc = Mathf.Max(p, 0f);
        float travelled = Glide(pc, dist, pikeDriftDistance);
        Vector2 dir = dist > 0.01f ? -pikeComeFrom / dist : Vector2.up;
        Vector2 pp = pike.position + pikeComeFrom + dir * travelled;
        float tilt = pikeStartTilt + Glide(pc, pikeEndTilt - pikeStartTilt, pikeDriftRotation);
        pikeImg.enabled = p >= 0f && pike.sprite;
        Place(pikeImg, pike, new Vector2(pp.x, pp.y - pikeHideBelowY), tilt, Vector2.one); // in der Maske: 0 = Unterkante

        // Spritzer: platscht schnell auf und gleitet in die Zeitlupe – wächst danach immer weiter (auch beim Ausblenden)
        float sp = SlowMo(p);
        float pop = Mathf.Clamp01(sp / Mathf.Max(splashPopTime, 0.01f));
        float pe = 1f - (1f - pop) * (1f - pop);
        float after = Mathf.Max(sp - splashPopTime, 0f);
        Vector2 size = new Vector2(Mathf.Lerp(splashStartSize.x, 1f, pe), Mathf.Lerp(splashStartSize.y, 1f, pe)) + splashKeepGrowing * after;
        splashImg.enabled = p >= 0f && splash.sprite;
        Place(splashImg, splash, splash.position, 0f, Vector2.Scale(size, splashShape));

        AnimateDrops(t);

        // Texte knallen rein
        Slam(duckLabel, duckNamePosition, t - duckNameAt);
        Slam(vsLabel, vsPosition, t - vsAt);
        Slam(pikeLabel, pikeNamePosition, t - pikeNameAt);
    }

    // Tropfen fliegen im Bogen aus dem Wasser, Blasen ploppen vorher an der Oberfläche
    void AnimateDrops(float t)
    {
        Vector2 origin = new Vector2(splash.position.x, waterLineY) + dropletOffset;
        foreach (var d in droplets)
        {
            // fliegen in Zeitlupe immer weiter, bis sie wieder ins Wasser fallen
            float a = SlowMo(t - pikeAt) - d.delay;
            Vector2 pos = origin + d.offset + d.velocity * a + 0.5f * Gravity * a * a * Vector2.down;
            bool falling = d.velocity.y - Gravity * a < 0f;
            bool on = a >= 0f && !(falling && pos.y < waterLineY);
            d.img.enabled = on;
            if (!on) continue;
            d.img.rectTransform.anchoredPosition = pos;
            d.img.rectTransform.sizeDelta = Vector2.one * d.size;
        }
        foreach (var b in bubbles)
        {
            float a = t - (pikeAt - BubbleLead) - b.delay;
            bool on = a >= 0f && a < b.life;
            b.img.enabled = on;
            if (!on) continue;
            float q = a / b.life;
            b.img.rectTransform.anchoredPosition = origin + b.offset + Vector2.up * (q * 14f);
            b.img.rectTransform.sizeDelta = Vector2.one * (b.size * Mathf.Lerp(0.4f, 1f, q));
            SetAlpha(b.img, q < 0.85f ? 0.8f : 0f); // am Ende ploppt sie weg
        }
    }

    // Text reinknallen lassen: groß und durchsichtig -> knallt auf normale Größe -> federt kurz nach
    void Slam(TextMeshProUGUI label, Vector2 pos, float k)
    {
        label.enabled = k >= 0f;
        if (k < 0f) return;
        float st = Mathf.Max(slamTime, 0.01f);
        float s = k < st
            ? Mathf.Lerp(slamScale, 1f, (k / st) * (k / st))
            : 1f + 0.08f * Mathf.Exp(-(k - st) * 12f) * Mathf.Cos((k - st) * 30f);
        label.rectTransform.anchoredPosition = pos;
        label.rectTransform.localScale = Vector3.one * s;
        label.alpha = Mathf.Clamp01(k / (st * 0.5f));
    }

    // =====================================================================
    // Aufbau
    // =====================================================================

    // Eigenen Canvas mit allen Bildern, Texten, Tropfen, Blitz und Schwarz anlegen
    void Build()
    {
        var canvasGo = new GameObject("BossIntroCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 800; // unter dem SceneFader
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasRect = (RectTransform)canvasGo.transform;

        var bgBlack = NewImage("Grund", canvasRect, null, Color.black);
        Stretch(bgBlack.rectTransform);

        root = NewRect("Wackeln", canvasRect);
        Stretch(root);
        world = NewRect("Welt (Zoom)", root);
        Stretch(world);
        bgImg = NewImage("Hintergrund", world, null, Color.white);

        // Hecht in einer Maske, die unten an der Versteck-Linie aufhört
        pikeMask = NewRect("Über Wasser", world);
        Stretch(pikeMask);
        pikeMask.gameObject.AddComponent<RectMask2D>();
        pikeImg = NewImage("Hecht", pikeMask, null, Color.white);
        pikeImg.rectTransform.anchorMin = pikeImg.rectTransform.anchorMax = new Vector2(0.5f, 0f); // ab der Wasserlinie

        bridgeImg = NewImage("Steg", world, null, Color.white);
        duckImg = NewImage("Ente", world, null, Color.white);
        duckImg.rectTransform.pivot = new Vector2(0.5f, 0f); // Squash an den Füßen
        splashImg = NewImage("Spritzer", world, null, Color.white);
        splashImg.rectTransform.pivot = new Vector2(0.5f, 0f);

        circleSprite = MakeCircle();
        BuildDrops();

        duckLabel = NewText("Name Ente", root);
        vsLabel = NewText("VS", root);
        pikeLabel = NewText("Name Hecht", root);

        flashImg = NewImage("Blitz", canvasRect, null, Color.clear);
        Stretch(flashImg.rectTransform);
        blackImg = NewImage("Schwarz", canvasRect, null, Color.black);
        Stretch(blackImg.rectTransform);

        ApplyLook();
    }

    // Tropfen und Blasen einmal auswürfeln (fester Zufall, damit "Preview Time" immer gleich aussieht)
    void BuildDrops()
    {
        var rnd = new System.Random(7);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        for (int i = 0; i < dropletCount; i++)
        {
            float side = i % 2 == 0 ? -1f : 1f;
            droplets.Add(new Drop
            {
                img = NewImage("Tropfen", world, circleSprite, Color.white),
                offset = new Vector2(R(-120f, 120f), R(-10f, 10f)),
                velocity = new Vector2(side * R(80f, 650f), R(550f, 1150f)),
                size = R(10f, 26f),
                delay = R(0f, 0.12f),
            });
        }
        for (int i = 0; i < BubbleCount; i++)
        {
            bubbles.Add(new Drop
            {
                img = NewImage("Blase", world, circleSprite, Color.white),
                offset = new Vector2(R(-110f, 110f), R(-6f, 4f)),
                size = R(12f, 26f),
                life = R(0.18f, 0.3f),
                delay = R(0f, BubbleLead - 0.15f),
            });
        }
    }

    // Bilder, Schrift und Farben übernehmen (beim Aufbau und nach Änderungen im Inspector)
    void ApplyLook()
    {
        lookDirty = false;
        if (!bgImg) return;
        bgImg.sprite = background;
        bgImg.color = background ? Color.white : new Color(0.55f, 0.85f, 0.95f);
        bridgeImg.sprite = bridge.sprite;
        bridgeImg.enabled = bridge.sprite;
        duckImg.sprite = duck.sprite;
        duckImg.enabled = duck.sprite;
        pikeImg.sprite = pike.sprite;
        splashImg.sprite = splash.sprite;

        StyleText(duckLabel, duckName, font, nameSize, nameColor);
        StyleText(pikeLabel, pikeName, font, nameSize, nameColor);
        StyleText(vsLabel, vsText, vsFont ? vsFont : font, vsSize, vsColor);

        for (int i = 0; i < droplets.Count; i++)
            if (dropletColors != null && dropletColors.Length > 0)
                droplets[i].img.color = dropletColors[i % dropletColors.Length];
        foreach (var b in bubbles)
            b.img.color = dropletColors != null && dropletColors.Length > 0 ? Color.Lerp(dropletColors[0], Color.white, 0.6f) : Color.white;
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Testlauf? (keine nächste Szene eingetragen)
    bool Testing => string.IsNullOrEmpty(nextSceneName);

    // Weg des Hechts (Strecke oder Drehung) nach p Sekunden: zackig fast ganz bis total (in "Pike Rise Time"),
    // dabei schon sanft das Nachgleiten (drift), das immer langsamer wird, aber bis zum Schluss weiterläuft
    float Glide(float p, float total, float drift)
    {
        float T = Mathf.Max(pikeRiseTime, 0.01f);
        return total * (1f - Mathf.Exp(-3f * p / T)) + drift * (1f - Mathf.Exp(-p / Mathf.Max(driftTime, 0.01f)));
    }

    // Zeit seit dem Hecht für Spritzer und Tropfen: erst normal schnell, gleitet weich in die Zeitlupe,
    // die selbst noch ganz langsam weiter ausgleitet
    float SlowMo(float p)
    {
        if (p <= 0f) return p;
        float tau = Mathf.Max(slowMoAfter, 0.01f), drift = Mathf.Max(driftTime, 0.01f);
        return tau * (1f - Mathf.Exp(-p / tau)) + slowMoSpeed * drift * (1f - Mathf.Exp(-p / drift));
    }

    // Ist der Zeitpunkt at in diesem Bild überschritten worden?
    static bool Crossed(float at, float from, float to) => from < at && to >= at;

    // 1 direkt nach dem Zeitpunkt, fällt in length Sekunden auf 0 (vorher 0)
    static float Decay(float k, float length) => k < 0f || k > length ? 0f : 1f - k / Mathf.Max(length, 0.01f);

    // Weiches Zufallswackeln -1..1 (immer gleich für dieselbe Zeit)
    static float Noise(float t, float seed) => Mathf.PerlinNoise(t * 40f, seed) * 2f - 1f;

    // Bild an Position setzen, Größe aus der Höhe und dem Seitenverhältnis des Sprites
    static void Place(Image img, Part part, Vector2 pos, float angle, Vector2 scale)
    {
        var rt = img.rectTransform;
        float aspect = part.sprite ? part.sprite.rect.width / part.sprite.rect.height : 1f;
        rt.sizeDelta = new Vector2(part.height * aspect, part.height);
        rt.anchoredPosition = pos;
        rt.localEulerAngles = new Vector3(0f, 0f, angle);
        rt.localScale = new Vector3(scale.x * (part.flipX ? -1f : 1f), scale.y, 1f);
    }

    // Text einstellen (Schrift, Größe, Farbe, Umriss)
    void StyleText(TextMeshProUGUI label, string text, TMP_FontAsset f, float size, Color color)
    {
        if (f) label.font = f;
        label.text = text;
        label.fontSize = size;
        label.color = color;
        label.outlineWidth = outlineWidth;
        label.outlineColor = outlineColor;
    }

    // Durchsichtigkeit eines Bilds setzen
    static void SetAlpha(Image img, float a)
    {
        var c = img.color;
        c.a = a;
        img.color = c;
    }

    // Weißer Kreis als Sprite (für Tropfen und Blasen)
    static Sprite MakeCircle()
    {
        const int n = 32;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(n * 0.5f - d)));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    // Leeres UI-Objekt (mittig verankert)
    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // Neues UI-Bild (mittig verankert, fängt keine Klicks ab)
    static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var img = NewRect(name, parent).gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // Neuer Text, mittig und ohne Zeilenumbruch
    static TextMeshProUGUI NewText(string name, Transform parent)
    {
        var label = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.sizeDelta = new Vector2(1200f, 300f);
        label.raycastTarget = false;
        return label;
    }

    // Über den ganzen Eltern-Bereich ziehen
    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}