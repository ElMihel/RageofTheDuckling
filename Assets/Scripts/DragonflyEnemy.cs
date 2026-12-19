using System.Collections;
using UnityEngine;

// DragonflyEnemy: Libellen-Gegner. Schwebt an ihrem Platz hin und her (oder auf und ab).
// Kommt die Ente in Reichweite: erschrickt ("!"), lädt auf (Flügel angelegt) und stürzt sich
// auf die Stelle, wo die Ente gerade war. Danach fliegt sie zurück an ihren Platz.
// Schaden macht sie (standardmäßig) nur im Sturzflug. Ein Treffer (Schlag oder Sturzflug der Ente) besiegt sie.
//
// Aufbau: Dieses Skript auf das Eltern-Objekt (z. B. "Dragonfly"), dazu Rigidbody 2D und einen Collider.
// Darunter die Teile: Body (Sprite Renderer + Animator) und die Flügel (je Sprite Renderer + Animator).
// Clips am Body: Idle, Alert, Charge, Dive, Hit, Death (fehlende werden durch Idle ersetzt).
[RequireComponent(typeof(Rigidbody2D))]
public class DragonflyEnemy : MonoBehaviour, IHittable, IDamageSource, IStunnable, IRammable
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    public enum HoverMode { Still, Horizontal, Vertical }

    [System.Serializable]
    public class Wing
    {
        [Tooltip("Animator des Flügels (für das Flattern).")]
        public Animator animator;
        [Tooltip("Sprite Renderer des Flügels.")]
        public SpriteRenderer renderer;
        [Tooltip("Dieses Bild zeigt der Flügel, wenn er beim Aufladen und Sturzflug angelegt ist (eins deiner Flügelbilder).")]
        public Sprite foldedSprite;
        [Tooltip("So weit wird der Flügel dabei gedreht (Grad, + = gegen den Uhrzeigersinn).")]
        public float foldedAngle = -30f;
        [HideInInspector] public Quaternion startRotation;
    }

    [Header("Leben")]
    [Tooltip("TEST: verliert kein Leben.")]
    public bool immortal = false;
    public int maxHealth = 3;
    [Tooltip("So viele Herzen verliert die Ente bei Berührung.")]
    public int contactDamage = 1;
    [Tooltip("An: Berührung kostet die Ente immer ein Herz (man kann aber durch die Libelle durchspringen). Aus: nur ihr Sturzflug macht Schaden.")]
    public bool hurtOnTouch = true;
    [Tooltip("Rückstoß für die Ente, wenn sie getroffen wird (1 = normal wie bei der Kröte, 0.5 = halb so stark).")]
    public float playerKnockbackScale = 0.5f;

    [Header("Schweben")]
    public HoverMode hoverMode = HoverMode.Horizontal;
    [Tooltip("So weit fliegt sie von ihrem Platz hin und her (Einheiten).")]
    public float hoverDistance = 2f;
    [Tooltip("Wie schnell sie hin und her fliegt.")]
    public float hoverSpeed = 1.2f;
    [Tooltip("Leichtes Auf und Ab beim Schweben (Einheiten).")]
    public float bobHeight = 0.12f;
    public float bobSpeed = 3f;
    [Tooltip("Leichtes Kippen beim Schweben (Grad).")]
    public float bobTilt = 4f;

    [Header("Angriff")]
    public bool attackEnabled = true;
    [Tooltip("So nah muss die Ente sein, damit die Libelle angreift.")]
    public float sightRange = 5f;
    [Tooltip("An: Sie bemerkt die Ente nur, wenn sie in ihre Richtung schaut (Ente vor ihr) – oder wenn sie angegriffen wird.\n" +
             "Ist die Ente hinter ihr, reagiert sie nicht, bis sie sich beim Hin-und-her-Fliegen von selbst umdreht.")]
    public bool onlyNoticeInFront = true;
    [Tooltip("So lange bleibt sie aufmerksam, nachdem sie die Ente aus den Augen verloren hat (Sekunden)")]
    public float forgetTime = 3f;
    [Tooltip("Nur angreifen, wenn die Ente tiefer ist als die Libelle (sie stürzt sich ja nach unten).")]
    public bool onlyAttackDownwards = true;
    [Tooltip("Erschrecken + Anlauf: so lange (Body 'Alert', Flügel flattern etwas langsamer, '!' erscheint, sie fliegt ein Stück zurück).")]
    public float alertTime = 0.5f;
    [Tooltip("Flügel-Tempo beim Erschrecken (1 = normal, 0.8 = etwas langsamer).")]
    public float alertWingSpeed = 0.8f;
    [Tooltip("So weit fliegt sie beim Anlauf zurück (Einheiten).")]
    public float chargePullBack = 0.6f;
    [Tooltip("Aufladen: so lange (Body 'Charge', Flügel angelegt, zittern). Hier kann der Spieler noch ausweichen.")]
    public float chargeTime = 1f;
    [Tooltip("An: Die Richtung steht fest, sobald das Aufladen beginnt. Aus: Sie zielt beim Losfliegen dahin, wo die Ente gerade ist.")]
    public bool lockAimAtChargeStart = false;
    [Tooltip("Richtung beim Anlauf: X = nach hinten (weg von der Ente), Y = nach oben. (1, 0.5) = vor allem nach hinten, etwas hoch.")]
    public Vector2 pullBackDirection = new Vector2(1f, 0.5f);
    [Tooltip("Beim Aufladen (Flügel angelegt) noch so viel weiter zurück (Einheiten). 0 = bleibt stehen.")]
    public float chargeExtraPullBack = 0.2f;
    [Tooltip("Beim Aufladen zittern (Einheiten).")]
    public float chargeShake = 0.03f;
    [Tooltip("Zielhöhe an der Ente: so viel über ihrer Körpermitte (Einheiten). 0 = Mitte, 0.3 = etwa Kopf.")]
    public float aimHeight = 0.3f;
    [Tooltip("Geschwindigkeit im Sturzflug.")]
    public float diveSpeed = 14f;
    [Tooltip("So weit fliegt sie höchstens im Sturzflug.")]
    public float diveMaxDistance = 9f;
    [Tooltip("So weit fliegt sie noch über die Stelle der Ente hinaus.")]
    public float diveOvershoot = 1.5f;
    [Tooltip("Hier stoppt der Sturzflug (Boden-Layer). Leer = alles Feste außer Ente und Gegnern.")]
    public LayerMask groundLayer;
    [Tooltip("So viel Luft lässt sie zum Boden, wenn sie vor ihm stoppt (Einheiten).")]
    public float groundGap = 0.1f;
    [Header("Sturzflug: gerade")]
    [Tooltip("An: Sie fliegt im Sturzflug schnurgerade auf die Stelle, wo die Ente beim Losfliegen war – kein Nachlenken, kein Bogen.\n" +
             "Weicht die Ente aus, verfehlt sie. Danach bremst sie geradeaus ab und fliegt direkt zurück.\n" +
             "Aus: der alte, organische Sturzflug (lenkt nach, zieht im Bogen hoch).")]
    public bool straightDive = true;
    [Tooltip("Gerader Sturzflug: so schnell bremst sie nach dem Ziel ab (Sekunden bis fast Stillstand)")]
    public float brakeTime = 0.18f;

    [Header("Sturzflug: organisch (nur wenn 'Straight Dive' aus ist)")]
    [Tooltip("So lange braucht sie, um vom Start auf volle Geschwindigkeit zu kommen (Sekunden)")]
    public float diveAccelTime = 0.12f;
    [Range(0f, 1f), Tooltip("Tempo am Anfang des Sturzflugs im Verhältnis zum vollen Tempo")]
    public float diveStartSpeed = 0.35f;
    [Tooltip("Nach dem Ziel zieht sie in einem Bogen hoch: so schnell dreht sie dabei (Grad pro Sekunde)")]
    public float pullUpTurnRate = 420f;
    [Tooltip("So lange dauert das Hochziehen, danach verschnauft sie (Sekunden)")]
    public float pullUpTime = 0.35f;
    [Tooltip("So stark bremst sie beim Hochziehen ab")]
    public float pullUpDrag = 3f;
    [Tooltip("Sieht sie den Boden so weit vor sich, zieht sie schon früher hoch (Einheiten)")]
    public float groundLookAhead = 1.2f;
    [Tooltip("Wie schnell sich ihre Neigung der Flugrichtung anpasst (größer = direkter)")]
    public float rotationFollow = 14f;
    [Range(0f, 1f), Tooltip("So viel Schwung nimmt sie nach dem Hochziehen noch mit (0 = steht sofort, 1 = treibt weit weiter)")]
    public float recoverDrift = 0.3f;
    [Tooltip("Im Sturzflug lenkt sie noch etwas zur Ente nach, wenn diese sich bewegt (Grad pro Sekunde, 0 = gar nicht)")]
    public float diveHoming = 90f;
    [Range(-1f, 1f), Tooltip("So steil darf sie höchstens nach OBEN stoßen (0 = nur waagerecht oder nach unten, 0.3 = leicht schräg nach oben)")]
    public float maxUpward = 0.2f;

    [Tooltip("An: Nach dem Sturzflug (oder Treffer) bleibt sie da, wo sie gelandet ist, und schwebt dort weiter – kein Zurückfliegen zum Startplatz.\n" +
             "Aus: fliegt zurück an ihren ursprünglichen Platz.")]
    public bool stayAfterDive = true;
    [Tooltip("Nach dem Sturzflug kurz verschnaufen (Sekunden).")]
    public float recoverTime = 0.5f;
    [Tooltip("So schnell fliegt sie zurück an ihren Platz.")]
    public float returnSpeed = 4f;
    [Tooltip("Pause, bevor sie wieder angreifen darf (Sekunden).")]
    public float attackCooldown = 2f;
    [Tooltip("Körper beim Aufladen und im Sturzflug in Flugrichtung kippen. Aus = bleibt waagerecht.")]
    public bool rotateWhenDiving = false;

    [Header("Warnung")]
    [Tooltip("An: Das '!' erscheint erst beim Aufladen (Zittern) und bleibt bis zum Losfliegen (so lange wie Charge Time). Aus: schon beim Erschrecken.")]
    public bool warningOnCharge = true;
    [Tooltip("Das '!' (gleiches Prefab wie bei der Kröte).")]
    public GameObject warningSign;
    [Tooltip("Position des '!' relativ zur Libelle. X = nach vorne (in Blickrichtung), wird beim Umdrehen automatisch gespiegelt.")]
    public Vector2 warningOffset = new Vector2(0.3f, 0.9f);
    public float warningPopScale = 1.4f;
    [Tooltip("So lange vor dem Sturzflug blinkt das '!' schnell.")]
    public float warningBlinkTime = 0.2f;

    [Header("Treffer")]
    [Tooltip("Bildschirmwackeln, wenn die Libelle getroffen wird (Stärke, Dauer).")]
    public Vector2 hitShake = new Vector2(0.12f, 0.12f);
    [Tooltip("Bildschirmwackeln, wenn sie besiegt wird.")]
    public Vector2 deathShake = new Vector2(0.22f, 0.18f);
    [Tooltip("Bildschirmwackeln, wenn ihr Sturzflug die Ente trifft.")]
    public Vector2 diveHitShake = new Vector2(0.2f, 0.15f);
    [Tooltip("Nur bei mehr als 1 Leben: so lange zappelt sie nach einem Treffer (Animation 'Hit').")]
    public float hitTime = 0.35f;
    [Tooltip("Wie stark sie vom Schnabelhieb weggestoßen wird.")]
    public float knockback = 9f;
    [Tooltip("Wie schnell sie danach abbremst (größer = kürzerer Rückstoß).")]
    public float knockbackDrag = 22f;
    public float flashIntensity = 0.85f;
    public int flashCount = 2;
    public float flashPulse = 0.07f;
    [Tooltip("Optional: Sterne beim Betäuben (StunStars-Prefab).")]
    public GameObject stunEffect;
    public Vector2 stunEffectOffset = new Vector2(0f, 0.6f);

    [Header("Tod")]
    [Tooltip("Optional: Effekt beim Besiegen.")]
    public GameObject deathEffect;
    [Tooltip("Wie schnell sie runterfällt.")]
    public float deathGravity = 3f;
    [Tooltip("Wie hoch sie beim Besiegen weggeschleudert wird (zufällig zwischen den Werten), wie bei der Kröte.")]
    public Vector2 deathLaunchRange = new Vector2(5f, 8f);
    [Tooltip("Wie schnell zur Seite.")]
    public Vector2 deathSideSpeedRange = new Vector2(2f, 4f);
    [Tooltip("Wie schnell sie sich dabei dreht (Grad pro Sekunde).")]
    public Vector2 deathSpinRange = new Vector2(150f, 350f);
    [Tooltip("Nach so vielen Sekunden wird sie gelöscht.")]
    public float deathRemoveTime = 1.5f;

    [Header("Sounds")]
    [Tooltip("Flügelsummen in Dauerschleife. Wird leiser, je weiter die Ente weg ist; verstummt, wenn die Flügel angelegt sind.")]
    public AudioClip flySound;
    [Range(0f, 1f)] public float flyVolume = 0.5f;
    [Tooltip("Tonhöhe des Summens (zufällig zwischen den Werten, damit nicht alle Libellen gleich klingen).")]
    public Vector2 flyPitch = new Vector2(0.95f, 1.05f);
    [Tooltip("Schleife beginnt bei dieser Stelle im Clip (Sekunden). 0 = von Anfang an.")]
    public float flyStartAt = 0f;
    [Tooltip("Schleife endet bei dieser Stelle und springt zurück zu Fly Start At (Sekunden). 0 = Ende des Clips.")]
    public float flyEndAt = 0f;
    [Tooltip("Optional: Mixer-Gruppe für das Summen (z. B. 'SFX').")]
    public UnityEngine.Audio.AudioMixerGroup flyMixerGroup;
    [Tooltip("Sturzflug. Tipp: hat der Clip am Anfang Stille, bei 'Start At' überspringen.")]
    public Sfx diveSound;
    [Tooltip("Sturzflug-Sound so viele Sekunden VOR dem Losfliegen starten (gleicht Stille am Anfang des Clips aus).")]
    public float diveSoundLead = 0.05f;
    [Tooltip("Getroffen, aber noch nicht besiegt.")]
    public Sfx hitSound = new Sfx { pitch = new Vector2(1.3f, 1.6f) };
    [Tooltip("Besiegt.")]
    public Sfx deathSound = new Sfx { pitch = new Vector2(1.1f, 1.3f) };
    [Tooltip("Optional (leer lassen = kein Sound): beim Erschrecken.")]
    public Sfx alertSound;
    [Tooltip("Optional (leer lassen = kein Sound): beim Aufladen.")]
    public Sfx chargeSound;
    [Tooltip("Bis zu dieser Entfernung zur Ente: volle Lautstärke.")]
    public float fullVolumeDistance = 3f;
    [Tooltip("Ab dieser Entfernung zur Ente ist nichts mehr zu hören.")]
    public float hearingDistance = 12f;
    [Range(0f, 1f), Tooltip("Wie stark der Sound nach links/rechts wandert, je nachdem wo die Libelle ist.")]
    public float stereoAmount = 0.6f;

    [Header("Grafik")]
    [Tooltip("Animator des Körpers.")]
    public Animator bodyAnimator;
    [Tooltip("Alle Flügel. Rechtsklick auf die Komponente -> 'Teile automatisch suchen' füllt das aus.")]
    public Wing[] wings = new Wing[0];
    [Tooltip("Schaut die Libelle in deinen Bildern nach rechts? (Aus = nach links)")]
    public bool spriteFacesRight = false;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    enum State { Hover, Alert, Charge, Dive, Recover, Return, Hit, Stunned, Dead }

    // Den Schaden an der Ente macht die Libelle selbst (CheckTouchDamage), damit der Rückstoß schwächer sein kann
    public bool CanDamagePlayer => false;
    bool HurtsNow => state != State.Dead && state != State.Hit && state != State.Stunned
                     && (hurtOnTouch || state == State.Dive);
    public int ContactDamage => contactDamage;

    Rigidbody2D rb;
    Transform player;
    State state = State.Hover;
    float stateTimer, cooldownTimer, patrolTime, bobTime;
    int hp, facing = 1;
    Vector2 diveVel, returnVel;
    float diveTime, pullTimer;
    bool pullingUp;
    Vector2 home, pos, diveStart, diveDir, chargeOrigin, diveTarget;
    float diveTravelled;
    Vector2 chargeHold;   // Stelle, an der sie beim Aufladen zittert
    Vector2 alertDir;     // Angriffsrichtung beim Erschrecken
    Vector2 backDir;      // Richtung für den Anlauf (nach hinten/oben)
    bool hurtPlayerThisDive;
    Vector2 hitVelocity;
    int lastHitFrame = -1, lastRamFrame = -1;
    Collider2D[] myColliders;
    Collider2D playerCollider;
    Collider2D[] playerColliders;
    Vector2 bodyExtents;   // halbe Größe der Hitbox (zum Stoppen vor dem Boden)
    DuckController duck;
    float angle;          // Drehung um Z (wird in FixedUpdate an die Physik gegeben)
    GameObject activeWarning, activeStun;
    Vector3 warningBaseScale;
    float warningShownAt;
    SpriteRenderer[] renderers;
    MaterialPropertyBlock flashBlock;
    Vector3 baseScale;
    string currentAnim;
    AudioSource flySource;
    bool diveSoundPlayed;
    float noticedUntil = -999f; // bis wann sie die Ente bemerkt hat
    static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    // =====================================================================
    // Unity
    // =====================================================================

    // Startplatz merken, Ente suchen, Flügel vorbereiten
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        home = pos = rb.position;
        hp = maxHealth;
        baseScale = transform.localScale;
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        if (!bodyAnimator || wings == null || wings.Length == 0) AutoFindParts();
        foreach (var w in wings)
            if (w.renderer) w.startRotation = w.renderer.transform.localRotation;

        var p = GameObject.FindWithTag("Player");
        if (p)
        {
            player = p.transform;
            duck = p.GetComponent<DuckController>();
            playerCollider = p.GetComponent<Collider2D>();
            playerColliders = p.GetComponentsInChildren<Collider2D>();
        }
        myColliders = GetComponentsInChildren<Collider2D>();
        StartFlySound();
        // die Ente soll nicht auf ihr stehen können, sondern durchfliegen (Schaden kommt trotzdem, siehe CheckTouchDamage)
        if (playerColliders != null)
            foreach (var a in myColliders)
                foreach (var b in playerColliders)
                    if (a && b) Physics2D.IgnoreCollision(a, b, true);
        ComputeBodyExtents();
        PlayBody("Idle");
    }

    // Zustände abarbeiten
    void Update()
    {
        float dt = Time.deltaTime;
        if (cooldownTimer > 0f) cooldownTimer -= dt;
        bobTime += dt;

        switch (state)
        {
            case State.Hover: UpdateHover(dt); break;
            case State.Alert: UpdateAlert(dt); break;
            case State.Charge: UpdateCharge(dt); break;
            case State.Dive: UpdateDive(dt); break;
            case State.Recover: UpdateRecover(dt); break;
            case State.Return: UpdateReturn(dt); break;
            case State.Hit: UpdateHit(dt); break;
            case State.Stunned: UpdateStunned(dt); break;
            case State.Dead: return;
        }
        CheckTouchDamage();
        UpdateFlySound(dt);
        UpdateWarning();
        if (activeStun) activeStun.transform.position = (Vector3)pos + Mirrored(stunEffectOffset);
    }

    // Position an die Physik geben (kinematisch: kein Schwerkraft-Einfluss)
    void FixedUpdate()
    {
        if (state == State.Dead) return;
        rb.MovePosition(pos);
        rb.MoveRotation(angle);
    }

    // Beim Löschen auch "!" und Sterne entfernen
    void OnDestroy()
    {
        if (activeWarning) Destroy(activeWarning);
        if (activeStun) Destroy(activeStun);
    }

    // =====================================================================
    // Schweben
    // =====================================================================

    // Hin und her (oder auf und ab) fliegen, leicht wippen; Ente in Reichweite -> erschrecken
    void UpdateHover(float dt)
    {
        patrolTime += dt;
        pos = PatrolPoint() + Vector2.up * Bob();
        SetRotation(Mathf.Sin(bobTime * bobSpeed + 1f) * bobTilt);

        // Ente vor ihr und in Reichweite? Dann bemerkt
        if (player && Vector2.Distance(player.position, pos) < sightRange && InFront(player.position)) Notice();

        // Blickrichtung: zur Ente, wenn sie nah ist UND bemerkt wurde, sonst in Flugrichtung
        if (player && Noticed && Vector2.Distance(player.position, pos) < sightRange * 1.3f) Face(player.position.x - pos.x);
        else if (hoverMode == HoverMode.Horizontal) Face(Mathf.Cos(patrolTime * PatrolFrequency()));

        PlayBody("Idle");
        if (CanSeePlayer()) StartAlert();
    }

    // Punkt auf der Schwebe-Strecke
    Vector2 PatrolPoint()
    {
        float s = Mathf.Sin(patrolTime * PatrolFrequency()) * hoverDistance;
        switch (hoverMode)
        {
            case HoverMode.Horizontal: return home + new Vector2(s, 0f);
            case HoverMode.Vertical: return home + new Vector2(0f, s);
            default: return home;
        }
    }

    // Wie schnell sie hin und her schwebt (aus Tempo und Strecke)
    float PatrolFrequency() => hoverSpeed / Mathf.Max(hoverDistance, 0.01f);
    // Leichtes Auf und Ab beim Schweben
    float Bob() => Mathf.Sin(bobTime * bobSpeed) * bobHeight;

    // Ist die Ente nah genug (und unter ihr)?
    bool CanSeePlayer()
    {
        if (!attackEnabled || !player || cooldownTimer > 0f) return false;
        if (!Noticed) return false; // hinter ihr und noch nicht bemerkt
        Vector2 d = (Vector2)player.position - pos;
        if (d.magnitude > sightRange) return false;
        if (onlyAttackDownwards && d.y > -0.3f) return false;
        return true;
    }

    // Aufmerksamkeit: bemerkt (vorne gesehen oder angegriffen) bleibt sie eine Weile, dann vergisst sie die Ente wieder
    void Notice() => noticedUntil = Time.time + forgetTime;
    bool Noticed => !onlyNoticeInFront || Time.time < noticedUntil;
    // Ist dieser Punkt vor ihr (in Blickrichtung)?
    bool InFront(Vector2 target) => Mathf.Abs(target.x - pos.x) < 0.3f || Mathf.Sign(target.x - pos.x) == facing;

    // =====================================================================
    // Angriff
    // =====================================================================

    // Erschrecken: '!' zeigen, Flügel etwas langsamer, Anlauf nehmen (ein Stück zurückfliegen)
    void StartAlert()
    {
        state = State.Alert;
        stateTimer = 0f;
        chargeOrigin = pos - Vector2.up * Bob(); // ohne das Wippen, das kommt in UpdateAlert wieder dazu
        if (player) { diveTarget = PlayerAimPoint(); Face(player.position.x - pos.x); } // einmal zur Ente schauen
        alertDir = AimDirection();
        // Anlauf-Richtung: von der Ente weg nach hinten und etwas nach oben
        backDir = new Vector2(-facing * pullBackDirection.x, pullBackDirection.y).normalized;
        if (!warningOnCharge) ShowWarning();
        SetWingsFlapping(alertWingSpeed);
        PlayBody("Alert");
        Play(alertSound);
    }

    // Erschrecken: weich ein Stück zurückfliegen (Anlauf), dann aufladen
    void UpdateAlert(float dt)
    {
        stateTimer += dt;
        Vector2 dir = alertDir; // Richtung steht fest: keine Drehung mehr zur Ente
        SetRotation(Mathf.LerpAngle(CurrentAngle(), 0f, dt * 8f));

        // Anlauf: weich ein Stück entgegen der Angriffsrichtung zurück
        float k = Mathf.SmoothStep(0f, 1f, stateTimer / Mathf.Max(alertTime, 0.01f));
        pos = chargeOrigin + backDir * chargePullBack * k + Vector2.up * Bob();

        if (stateTimer >= alertTime) StartCharge();
    }

    // Richtung zum Ziel (zur Ente), von der Startstelle aus
    Vector2 AimDirection()
    {
        Vector2 dir = (diveTarget - chargeOrigin).normalized;
        return dir == Vector2.zero ? Vector2.down : dir;
    }

    // Aufladen: Flügel anlegen, Charge-Körper, zittern, in Angriffsrichtung kippen
    void StartCharge()
    {
        state = State.Charge;
        stateTimer = 0f;
        chargeHold = pos;
        diveSoundPlayed = false;
        if (player) diveTarget = PlayerAimPoint(); // hier wird gezielt
        Face(diveTarget.x - pos.x);                // gleich in Angriffsrichtung schauen
        if (warningOnCharge) ShowWarning();
        SetWingsFolded();
        PlayBody("Charge");
        Play(chargeSound);
    }

    // Aufladen: zittern, weiter zurückspannen, zielen; kurz vorher Sturzflug-Sound, dann losstürzen
    void UpdateCharge(float dt)
    {
        stateTimer += dt;
        // Ziel nachführen (unsichtbar, sie dreht sich nicht); beim Losfliegen zielt sie dahin, wo die Ente gerade ist
        if (player && !lockAimAtChargeStart) diveTarget = PlayerAimPoint();
        Vector2 dir = (diveTarget - chargeHold).normalized;
        if (dir == Vector2.zero) dir = Vector2.down;
        Face(dir.x); // immer dorthin schauen, wohin sie gleich stößt
        if (rotateWhenDiving) SetRotation(DiveAngle(dir) * Mathf.Clamp01(stateTimer / Mathf.Max(chargeTime, 0.01f)));

        // beim Zittern noch ein kleines Stück weiter zurück (wie eine gespannte Feder)
        float k = Mathf.SmoothStep(0f, 1f, stateTimer / Mathf.Max(chargeTime, 0.01f));
        pos = chargeHold + backDir * chargeExtraPullBack * k + Random.insideUnitCircle * chargeShake;
        if (!diveSoundPlayed && stateTimer >= chargeTime - diveSoundLead)
        {
            diveSoundPlayed = true;
            Play(diveSound);
        }
        if (stateTimer >= chargeTime) StartDive(dir);
    }

    // Sturzflug starten
    void StartDive(Vector2 dir)
    {
        dir = ClampUpward(dir);
        state = State.Dive;
        diveStart = pos;
        diveDir = dir;
        Face(dir.x); // Blick in Flugrichtung
        if (rotateWhenDiving) SetRotation(DiveAngle(dir));
        diveTravelled = 0f;
        diveTime = 0f;
        diveVel = dir * diveSpeed * diveStartSpeed;
        pullingUp = false;
        pullTimer = 0f;
        hurtPlayerThisDive = false;
        HideWarning();
        PlayBody("Dive");
        if (!diveSoundPlayed) Play(diveSound);
    }

    // Sturzflug wie ein echtes Insekt: beschleunigt auf das Ziel zu, schießt etwas darüber hinaus
    // und zieht dann in einem Bogen wieder hoch (statt abrupt zu stoppen). Boden/Wasser: früher hochziehen.
    void UpdateDive(float dt)
    {
        diveTime += dt;
        float speed = diveVel.magnitude;
        Vector2 dir = speed > 0.001f ? diveVel / speed : diveDir;

        if (!pullingUp)
        {
            // beschleunigen (am Anfang langsamer, dann schnell)
            float k = Mathf.Clamp01(diveTime / Mathf.Max(0.01f, diveAccelTime));
            speed = Mathf.Lerp(diveSpeed * diveStartSpeed, diveSpeed, k * k);

            // leicht nachlenken, solange die Ente noch vor ihr ist (nur beim organischen Sturzflug)
            bool beforeTarget = Vector2.Dot(diveTarget - pos, diveDir) > 0f;
            if (!straightDive && diveHoming > 0f && player && beforeTarget)
            {
                Vector2 want = PlayerAimPoint() - pos;
                if (want.sqrMagnitude > 0.01f && Vector2.Dot(want.normalized, diveDir) > 0.3f) // nur, wenn sie noch vorne ist
                {
                    diveDir = ClampUpward(Vector3.RotateTowards(diveDir, want.normalized, diveHoming * Mathf.Deg2Rad * dt, 0f));
                    diveTarget = PlayerAimPoint();
                }
            }
            dir = diveDir;

            // am Ziel vorbei (plus Overshoot) oder zu weit: hochziehen
            float toTarget = Vector2.Distance(diveStart, diveTarget) + diveOvershoot;
            if (diveTravelled >= Mathf.Min(diveMaxDistance, toTarget)) StartPullUp();

            // Boden oder Wasser voraus: erst NACH dem Ziel früher hochziehen
            // (vorher steht die Ente ja auf dem Boden, sonst würde sie immer zu früh abdrehen)
            if (!beforeTarget && GroundAhead(dir, speed * dt + groundLookAhead)) StartPullUp();
        }
        else if (straightDive)
        {
            // geradeaus abbremsen, keine Kurve
            dir = diveDir;
            speed *= Mathf.Exp(-dt * 4f / Mathf.Max(0.02f, brakeTime));
            pullTimer += dt;
        }
        else
        {
            // im Bogen nach oben drehen (vorwärts weiter), dabei abbremsen
            float side = Mathf.Abs(dir.x) > 0.05f ? Mathf.Sign(dir.x) : facing;
            Vector2 up = new Vector2(side * 0.6f, 1f).normalized;
            dir = Vector3.RotateTowards(dir, up, pullUpTurnRate * Mathf.Deg2Rad * dt, 0f);
            speed *= Mathf.Exp(-pullUpDrag * dt);
            pullTimer += dt;
        }

        // Bewegung, nie in den Boden
        float step = speed * dt;
        float margin = Mathf.Abs(dir.x) * bodyExtents.x + Mathf.Abs(dir.y) * bodyExtents.y + groundGap;
        if (GroundHit(dir, step + margin, out float hitDist))
        {
            step = Mathf.Max(0f, hitDist - margin);
            if (!pullingUp) StartPullUp();
        }
        pos += dir * step;
        diveTravelled += step;
        diveVel = dir * speed;
        KeepAboveWater();

        // Blick und Neigung folgen weich der Flugrichtung
        if (Mathf.Abs(dir.x) > 0.15f) Face(dir.x);
        if (rotateWhenDiving) SetRotation(Mathf.LerpAngle(CurrentAngle(), DiveAngle(dir), 1f - Mathf.Exp(-rotationFollow * dt)));

        if (pullingUp && straightDive && (speed < diveSpeed * 0.08f || pullTimer >= brakeTime * 2f)) StartRecover();
        else if (pullingUp && !straightDive && (pullTimer >= pullUpTime || speed < diveSpeed * 0.15f)) StartRecover();
    }

    // Nicht steil nach oben stoßen (sieht aus, als würde sie wegfliegen)
    Vector2 ClampUpward(Vector2 dir)
    {
        if (dir.y <= maxUpward) return dir;
        float x = Mathf.Abs(dir.x) > 0.05f ? Mathf.Sign(dir.x) : facing;
        float y = maxUpward;
        return new Vector2(x * Mathf.Sqrt(Mathf.Max(0f, 1f - y * y)), y).normalized;
    }

    // Sturzflug beenden: abbremsen bzw. hochziehen, Flügel wieder auf
    void StartPullUp()
    {
        if (pullingUp) return;
        pullingUp = true;
        pullTimer = 0f;
        SetWingsFlapping(1.6f); // Flügel wieder auf, kräftig schlagen
        PlayBody("Idle");
    }

    // Liegt Boden (oder Wasser) in dieser Richtung näher als distance?
    bool GroundAhead(Vector2 dir, float distance)
    {
        if (GroundHit(dir, distance + bodyExtents.y, out _)) return true;
        Vector2 ahead = pos + dir * distance;
        foreach (var w in WaterZone.All)
            if (w.ContainsX(ahead.x) && ahead.y < w.SurfaceY + bodyExtents.y + groundGap && pos.y > w.SurfaceY - 3f) return true;
        return false;
    }

    // Echten Boden in dieser Richtung suchen (nicht Ente, nicht sie selbst, keine Gegner). hitDist = Abstand
    bool GroundHit(Vector2 dir, float distance, out float hitDist)
    {
        hitDist = 0f;
        int mask = groundLayer.value != 0 ? groundLayer.value : Physics2D.DefaultRaycastLayers;
        foreach (var hit in Physics2D.RaycastAll(pos, dir, distance, mask))
        {
            // nur echter Boden zählt: nicht die Ente, nicht sie selbst, keine Trigger, keine anderen Gegner
            if (hit.collider.isTrigger || IsPlayer(hit.collider) || hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.GetComponentInParent<IHittable>() != null) continue;
            hitDist = hit.distance;
            return true;
        }
        return false;
    }

    // Nie ins Wasser tauchen: an der Oberfläche halten und den Sturzflug beenden
    void KeepAboveWater()
    {
        foreach (var w in WaterZone.All)
            if (w.ContainsX(pos.x) && pos.y < w.SurfaceY + bodyExtents.y + groundGap && pos.y > w.SurfaceY - 3f)
            {
                pos.y = w.SurfaceY + bodyExtents.y + groundGap;
                StartPullUp();
            }
    }

    // Berührt sie die Ente? Dann Schaden (Blitz, Rückstoß und Unverwundbarkeit macht die Ente selbst)
    void CheckTouchDamage()
    {
        if (!HurtsNow || !duck || playerColliders == null || myColliders == null) return;
        if (duck.IsDownDashing || duck.IsDashing) return; // Sturzflug/Dash der Ente gewinnt
        // schlägt die Ente gerade nach vorne in Richtung Libelle, schützt der Schlag (wie bei der Kröte)
        if (duck.AttackProtectsFront && duck.IsAttacking && Mathf.Sign(pos.x - player.position.x) == duck.Facing) return;
        if (state == State.Dive && hurtPlayerThisDive) return;
        foreach (var c in myColliders)
        {
            if (!c || !c.enabled || c.isTrigger) continue;
            foreach (var pc in playerColliders)
            {
                if (!pc || !pc.enabled || pc.isTrigger) continue;
                var d = c.Distance(pc);
                if (!d.isValid || d.distance > 0.05f) continue;
                if (state == State.Dive)
                {
                    hurtPlayerThisDive = true;
                    CameraFollow.Shake(diveHitShake.x, diveHitShake.y);
                }
                duck.TakeDamage(contactDamage, pos, playerKnockbackScale);
                return;
            }
        }
    }

    // Gehört dieser Collider zur Ente?
    bool IsPlayer(Collider2D c) => player && c.transform.IsChildOf(player);

    // Halbe Größe aller Hitboxen (ohne Drehung), damit sie mit der Kante vor dem Boden stoppt
    void ComputeBodyExtents()
    {
        bool any = false;
        Bounds b = new Bounds(transform.position, Vector3.zero);
        foreach (var c in myColliders)
        {
            if (!c || c.isTrigger) continue;
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        bodyExtents = any ? (Vector2)b.extents : new Vector2(0.3f, 0.3f);
    }

    // Zielpunkt an der Ente: etwas über der Mitte (Kopfhöhe), nicht an den Füßen
    Vector2 PlayerAimPoint()
    {
        if (!player) return pos;
        Vector2 center = playerCollider ? (Vector2)playerCollider.bounds.center : (Vector2)player.position;
        return center + Vector2.up * aimHeight;
    }

    // Kurz verschnaufen
    void StartRecover()
    {
        diveVel *= straightDive ? 0f : recoverDrift; // gerade: steht, kein Wegtreiben
        state = State.Recover;
        stateTimer = 0f;
        SetWingsFlapping(1f);
        PlayBody("Idle");
    }

    // Verschnaufen: Restschwung ausgleiten, Neigung zurück, dann wieder schweben
    void UpdateRecover(float dt)
    {
        stateTimer += dt;
        // mit dem restlichen Schwung weitertreiben und ausschweben
        diveVel *= Mathf.Exp(-6f * dt);
        pos += diveVel * dt;
        KeepAboveWaterNoPull();
        SetRotation(Mathf.LerpAngle(CurrentAngle(), 0f, 1f - Mathf.Exp(-6f * dt)));
        if (stateTimer >= recoverTime) BackToHover();
    }

    // Nach Angriff/Treffer: zurück zum Startplatz – oder einfach hier bleiben und von hier aus weiter schweben
    void BackToHover()
    {
        if (!stayAfterDive) { state = State.Return; return; }
        home = pos - Vector2.up * Bob(); // neuer Platz = genau hier (ohne Sprung durchs Wippen)
        patrolTime = 0f;                  // Schwebe-Strecke startet in der Mitte = genau hier
        returnVel = Vector2.zero;
        state = State.Hover;
        cooldownTimer = attackCooldown;
        if (player && Noticed) Face(player.position.x - pos.x); // zur Ente umdrehen (nur, wenn sie sie bemerkt hat)
    }

    // Nie ins Wasser tauchen (ohne den Sturzflug zu beenden)
    void KeepAboveWaterNoPull()
    {
        foreach (var w in WaterZone.All)
            if (w.ContainsX(pos.x) && pos.y < w.SurfaceY + bodyExtents.y + groundGap && pos.y > w.SurfaceY - 3f)
                pos.y = w.SurfaceY + bodyExtents.y + groundGap;
    }

    // Zurück an den Platz auf der Schwebe-Strecke
    void UpdateReturn(float dt)
    {
        Vector2 goal = PatrolPoint();
        Face(goal.x - pos.x);
        SetRotation(Mathf.LerpAngle(CurrentAngle(), 0f, dt * 8f));
        // weich zurückfliegen: anfahren, gleiten, sanft ankommen
        pos = Vector2.SmoothDamp(pos, goal, ref returnVel, 0.35f, returnSpeed, dt);
        PlayBody("Idle");
        if (Vector2.Distance(pos, goal) < 0.05f)
        {
            returnVel = Vector2.zero;
            state = State.Hover;
            cooldownTimer = attackCooldown;
        }
    }

    // Winkel für die Drehung in Flugrichtung (die Nase zeigt nach dem Spiegeln immer in Blickrichtung)
    float DiveAngle(Vector2 dir)
    {
        return facing * Mathf.Atan2(dir.y, Mathf.Abs(dir.x)) * Mathf.Rad2Deg;
    }

    // Angriff abbrechen (z. B. Treffer)
    void CancelAttack()
    {
        HideWarning();
        SetWingsFlapping(1f);
    }

    // =====================================================================
    // Treffer, Betäubung, Tod
    // =====================================================================

    // Vom Schnabel oder Sturzflug der Ente getroffen
    public bool TakeHit(int damage, Vector2 direction, float force)
    {
        if (state == State.Dead) return false;
        // mehrere Hitboxen: ein Schlag trifft sonst jede einzeln -> pro Bild nur einmal zählen
        if (lastHitFrame == Time.frameCount) return false;
        lastHitFrame = Time.frameCount;
        Notice(); // angegriffen = bemerkt
        if (!immortal) hp -= damage;
        StopCoroutine(nameof(Flash));
        StartCoroutine(nameof(Flash));
        if (hp <= 0)
        {
            Die(direction);
            return true;
        }
        Play(hitSound);
        CameraFollow.Shake(hitShake.x, hitShake.y);
        CancelAttack();
        state = State.Hit;
        stateTimer = hitTime;
        // vor allem zur Seite wegstoßen (der Schlag der Ente kommt von vorne)
        Vector2 kdir = new Vector2(direction.x, Mathf.Clamp(direction.y, -0.3f, 0.3f));
        if (kdir.sqrMagnitude < 0.01f) kdir = Vector2.down;
        hitVelocity = kdir.normalized * knockback * Mathf.Clamp(force, 0.7f, 1.5f);
        // von oben getroffen (Sturzflug): nur kurz nach unten gedrückt, nicht weggeschossen,
        // damit man beim schnellen Wiederholen wieder auf ihr landet
        if (direction.y < -0.5f) hitVelocity *= 0.3f;
        if (Mathf.Abs(direction.x) > 0.1f) Face(-direction.x); // schaut zur Ente
        SetRotation(0f);
        currentAnim = null;
        PlayBody("Hit");
        return false;
    }

    // Getroffen: weggestoßen werden und abbremsen, danach weiter schweben
    void UpdateHit(float dt)
    {
        // weggestoßen werden und schnell abbremsen
        pos += hitVelocity * dt;
        hitVelocity = Vector2.MoveTowards(hitVelocity, Vector2.zero, knockbackDrag * dt);
        stateTimer -= dt;
        if (stateTimer <= 0f) BackToHover();
    }

    // Betäubt: in der Luft taumeln, nicht angreifen
    public void Stun(float duration)
    {
        if (state == State.Dead || duration <= 0f) return;
        CancelAttack();
        state = State.Stunned;
        stateTimer = Mathf.Max(stateTimer, duration);
        PlayBody("Hit");
        if (stunEffect && !activeStun) activeStun = Instantiate(stunEffect, (Vector3)pos + Mirrored(stunEffectOffset), Quaternion.identity);
    }

    // Betäubt: taumeln, bis die Zeit um ist
    void UpdateStunned(float dt)
    {
        stateTimer -= dt;
        SetRotation(Mathf.Sin(Time.time * 10f) * 12f);
        if (stateTimer > 0f) return;
        if (activeStun) Destroy(activeStun);
        BackToHover();
    }

    // Vom Stier-Dash gerammt
    public void Ram(Vector2 direction, float force, int damage, float stunTime)
    {
        if (state == State.Dead) return;
        if (lastRamFrame == Time.frameCount) return;
        lastRamFrame = Time.frameCount;
        Notice();
        if (!immortal) hp -= damage;
        if (damage > 0) { StopCoroutine(nameof(Flash)); StartCoroutine(nameof(Flash)); } // Blitz nur bei echtem Schaden
        if (hp <= 0) { Die(direction); return; }
        Play(hitSound);
        CameraFollow.Shake(hitShake.x, hitShake.y);
        pos += direction.normalized * Mathf.Min(force * 0.1f, 1.5f);
        Stun(stunTime);
    }

    // Besiegt: Flügel stehen still, kleiner Hüpfer, dann trudelnd runterfallen
    void Die(Vector2 direction)
    {
        LevelProgress.EnemyDefeated();   // für die Fortschritts-Ansicht und die 2. Ente
        state = State.Dead;
        HideWarning();
        if (activeStun) Destroy(activeStun);
        Play(deathSound.HasClip ? deathSound : hitSound);
        if (flySource) flySource.Stop(); // Flügel stehen still
        currentAnim = null;
        PlayBody("Death", "Dead");
        foreach (var w in wings)
            if (w.animator) w.animator.speed = 0f;

        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = deathGravity;
        rb.constraints = RigidbodyConstraints2D.None;
        // wie die Kröte: drehend in hohem Bogen aus dem Bild
        float side = Mathf.Abs(direction.x) > 0.1f ? Mathf.Sign(direction.x) : (Random.value > 0.5f ? 1f : -1f);
        float up = Random.Range(deathLaunchRange.x, deathLaunchRange.y);
        float sideSpeed = Random.Range(deathSideSpeedRange.x, deathSideSpeedRange.y);
        rb.linearVelocity = new Vector2(side * sideSpeed, up);
        rb.angularVelocity = -side * Random.Range(deathSpinRange.x, deathSpinRange.y);
        CameraFollow.Shake(deathShake.x, deathShake.y);

        if (deathEffect) Instantiate(deathEffect, transform.position, Quaternion.identity);
        Destroy(gameObject, deathRemoveTime);
    }

    // Weiße Blitze auf allen Teilen (braucht den SpriteFlash-Shader)
    IEnumerator Flash()
    {
        for (int i = 0; i < flashCount; i++)
        {
            float t = 0f;
            while (t < flashPulse)
            {
                SetFlash(flashIntensity * Mathf.Sin(Mathf.PI * t / flashPulse));
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            SetFlash(0f);
        }
    }

    // Helligkeit des weißen Blitzes im Shader setzen (0 = aus, 1 = ganz weiß)
    void SetFlash(float amount)
    {
        if (renderers == null) return;
        if (flashBlock == null) flashBlock = new MaterialPropertyBlock();
        foreach (var r in renderers)
        {
            if (!r || !r.sharedMaterial || !r.sharedMaterial.HasProperty(FlashAmountId)) continue;
            r.GetPropertyBlock(flashBlock);
            flashBlock.SetFloat(FlashAmountId, Mathf.Clamp01(amount));
            r.SetPropertyBlock(flashBlock);
        }
    }

    // =====================================================================
    // Warnung
    // =====================================================================

    // '!' über der Libelle (nicht als Kind, damit es beim Spiegeln nicht verkehrt herum ist)
    void ShowWarning()
    {
        HideWarning();
        if (!warningSign) return;
        activeWarning = Instantiate(warningSign, (Vector3)pos + Mirrored(warningOffset), Quaternion.identity);
        warningShownAt = Time.time;
        warningBaseScale = activeWarning.transform.localScale;
    }

    // Aufploppen, mitwandern, kurz vor dem Sturzflug blinken
    void UpdateWarning()
    {
        if (!activeWarning) return;
        activeWarning.transform.position = (Vector3)pos + Mirrored(warningOffset);
        float t = Time.time - warningShownAt;
        float pop = t < 0.08f ? Mathf.Lerp(0.2f, warningPopScale, t / 0.08f)
                              : Mathf.Lerp(warningPopScale, 1f, Mathf.Clamp01((t - 0.08f) / 0.1f));
        activeWarning.transform.localScale = warningBaseScale * pop;

        bool blink = state == State.Charge && warningBlinkTime > 0f && stateTimer > chargeTime - warningBlinkTime;
        bool visible = !blink || Mathf.Repeat(stateTimer, 0.08f) < 0.05f;
        foreach (var r in activeWarning.GetComponentsInChildren<Renderer>()) r.enabled = visible;
    }

    // "!" entfernen
    void HideWarning()
    {
        if (activeWarning) Destroy(activeWarning);
        activeWarning = null;
    }

    // =====================================================================
    // Grafik
    // =====================================================================

    // Versatz in Blickrichtung spiegeln (X = nach vorne), das Zeichen selbst bleibt lesbar
    Vector3 Mirrored(Vector2 offset) => new Vector3(offset.x * facing, offset.y, 0f);

    // In Richtung dx schauen (ganzes Objekt spiegeln)
    void Face(float dx)
    {
        if (Mathf.Abs(dx) < 0.05f) return;
        facing = dx > 0f ? 1 : -1;
        float sx = Mathf.Abs(baseScale.x) * facing * (spriteFacesRight ? 1f : -1f);
        transform.localScale = new Vector3(sx, baseScale.y, baseScale.z);
    }

    // Drehung um Z setzen
    void SetRotation(float a) => angle = a;
    float CurrentAngle() => angle;

    // Flügel flattern lassen (speed: 1 = normal)
    void SetWingsFlapping(float speed)
    {
        foreach (var w in wings)
        {
            if (w.animator)
            {
                w.animator.enabled = true;
                w.animator.speed = speed;
            }
            if (w.renderer) w.renderer.transform.localRotation = w.startRotation;
        }
    }

    // Flügel anlegen: Flattern aus, festes Bild, zum Körper drehen
    void SetWingsFolded()
    {
        foreach (var w in wings)
        {
            if (w.animator) w.animator.enabled = false;
            if (!w.renderer) continue;
            if (w.foldedSprite) w.renderer.sprite = w.foldedSprite;
            w.renderer.transform.localRotation = w.startRotation * Quaternion.Euler(0f, 0f, w.foldedAngle);
        }
    }

    // Körper-Animation abspielen: erster vorhandener Name, sonst Idle
    void PlayBody(params string[] names)
    {
        if (!bodyAnimator || names.Length == 0 || currentAnim == names[0]) return;
        foreach (var n in names)
        {
            int h = Animator.StringToHash(n);
            if (!bodyAnimator.HasState(0, h)) continue;
            bodyAnimator.Play(h, 0, 0f);
            currentAnim = names[0];
            return;
        }
        int idle = Animator.StringToHash("Idle");
        if (names[0] != "Idle" && bodyAnimator.HasState(0, idle)) bodyAnimator.Play(idle, 0, 0f);
        currentAnim = names[0];
    }

    // Sound abspielen, leiser je weiter die Ente weg ist
    void Play(Sfx sfx)
    {
        SoundFX.Play(sfx, 1f, DistanceVolume(), Pan());
    }

    // 1 = nah, 0 = zu weit weg (klingt mit Quadrat natürlicher)
    float DistanceVolume()
    {
        if (!player) return 1f;
        float d = Vector2.Distance(player.position, transform.position);
        float v = 1f - Mathf.InverseLerp(fullVolumeDistance, hearingDistance, d);
        return v * v * SoundBlocker.Factor(transform.position, player.position); // Höhlen dämpfen
    }

    // -1 = links von der Ente, 1 = rechts
    float Pan()
    {
        if (!player) return 0f;
        return Mathf.Clamp((transform.position.x - player.position.x) / Mathf.Max(hearingDistance, 0.01f), -1f, 1f) * stereoAmount;
    }

    // Summen anlegen und starten (eigene Audioquelle, weil es dauerhaft läuft)
    void StartFlySound()
    {
        if (!flySound) return;
        flySource = gameObject.AddComponent<AudioSource>();
        flySource.clip = flySound;
        flySource.loop = true;
        flySource.playOnAwake = false;
        flySource.spatialBlend = 0f;
        flySource.volume = 0f;
        flySource.pitch = Random.Range(flyPitch.x, flyPitch.y);
        if (flyMixerGroup) flySource.outputAudioMixerGroup = flyMixerGroup;
        flySource.time = Random.Range(FlyLoopStart(), FlyLoopEnd() - 0.05f); // nicht alle Libellen im Gleichtakt
        flySource.Play();
    }

    // Lautstärke nach Entfernung; bei angelegten Flügeln (Aufladen, Sturzflug) kurz still
    void UpdateFlySound(float dt)
    {
        if (!flySource) return;
        bool wingsStill = state == State.Charge || state == State.Dive;
        float target = wingsStill ? 0f : flyVolume * DistanceVolume();
        if (state == State.Alert) target *= Mathf.Lerp(1f, 0.7f, 1f - alertWingSpeed); // langsamere Flügel = etwas leiser
        flySource.volume = Mathf.MoveTowards(flySource.volume, target, dt * (wingsStill ? 6f : 3f));
        flySource.panStereo = Pan();

        // eigener Schleifen-Bereich: am Ende zurück an den Anfang
        if (flySource.isPlaying && flySource.time >= FlyLoopEnd()) flySource.time = FlyLoopStart();
    }

    // Anfang und Ende des Summ-Schleifenbereichs im Clip (Sekunden)
    float FlyLoopStart() => flySound ? Mathf.Clamp(flyStartAt, 0f, flySound.length - 0.1f) : 0f;
    float FlyLoopEnd() => flySound ? (flyEndAt > 0f ? Mathf.Clamp(flyEndAt, FlyLoopStart() + 0.05f, flySound.length) : flySound.length) : 0f;

    // Rechtsklick auf die Komponente: Body und Flügel unter dem Objekt automatisch eintragen
    [ContextMenu("Teile automatisch suchen")]
    void AutoFindParts()
    {
        var list = new System.Collections.Generic.List<Wing>();
        foreach (var anim in GetComponentsInChildren<Animator>(true))
        {
            if (anim.gameObject == gameObject) continue;
            string n = anim.gameObject.name.ToLower();
            if (n.Contains("wing") || n.Contains("flügel"))
            {
                Wing old = null;
                foreach (var w in wings) if (w.animator == anim) old = w;
                list.Add(old ?? new Wing { animator = anim, renderer = anim.GetComponent<SpriteRenderer>() });
            }
            else if (n.Contains("body") || n.Contains("körper")) bodyAnimator = anim;
        }
        wings = list.ToArray();
    }

    // Reichweite in der Scene anzeigen
    void OnDrawGizmosSelected()
    {
        Vector3 c = Application.isPlaying ? (Vector3)home : transform.position;
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
        Gizmos.DrawWireSphere(c, sightRange);
        Gizmos.color = Color.cyan;
        if (hoverMode == HoverMode.Horizontal) Gizmos.DrawLine(c + Vector3.left * hoverDistance, c + Vector3.right * hoverDistance);
        if (hoverMode == HoverMode.Vertical) Gizmos.DrawLine(c + Vector3.down * hoverDistance, c + Vector3.up * hoverDistance);
    }
}