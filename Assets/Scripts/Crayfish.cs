using System.Collections;
using UnityEngine;

// Crayfish: Flusskrebs, der Panzer-Gegner.
// - Läuft hin und her, verfolgt die Ente, wenn sie nah ist, und zwickt mit der Schere (vorher "!").
// - Panzer: Schnabelhiebe prallen ab ("Klong", Ente wird zurückgestoßen), der Sturzflug macht keinen Schaden,
//   aber die Ente federt hoch (er ist ein Sprungpunkt).
// - Schwachstelle: Der Stier-Dash wirft ihn auf den Rücken. Dann ist er kurz hilflos und verwundbar.
//   Danach dreht er sich mit einem Hüpfer wieder um.
// Aufbau: dieses Objekt (Rigidbody 2D, Collider, Layer wie die Kröte), Kind "Visual" mit Sprite Renderer + Animator.
// Clips am Animator: Idle, Walk, Block, Alert, Attack, Flipped, Hurt, Death (fehlende werden durch Idle ersetzt).
[RequireComponent(typeof(Rigidbody2D))]
public class Crayfish : MonoBehaviour, IHittable, IDamageSource, IStunnable, IRammable, IShielded, IApproachGap
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Leben")]
    [Tooltip("TEST: verliert kein Leben.")]
    public bool immortal = false;
    [Tooltip("Leben. Verlieren kann er sie nur, wenn er auf dem Rücken liegt.")]
    public int maxHealth = 2;
    [Tooltip("So viele Herzen verliert die Ente bei Berührung oder Scherenhieb.")]
    public int contactDamage = 1;

    [Header("Laufen")]
    [Tooltip("So weit läuft er von seinem Startplatz nach links und rechts (Einheiten).")]
    public float patrolDistance = 3f;
    public float walkSpeed = 1.2f;
    [Tooltip("Kurze Pause an den Enden (Sekunden).")]
    public float turnPause = 0.6f;
    [Tooltip("Was als Boden/Wand zählt (dein Boden-Layer). Vor Kanten und Wänden dreht er um.")]
    public LayerMask groundLayer;

    [Header("Ente verfolgen")]
    public bool chasePlayer = true;
    [Tooltip("Ab dieser Entfernung (waagerecht) läuft er der Ente hinterher.")]
    public float chaseRange = 5f;
    public float chaseSpeed = 1.8f;
    [Tooltip("Die Ente muss ungefähr auf seiner Höhe sein (Einheiten).")]
    public float sightHeight = 1.5f;
    [Tooltip("An: Er bemerkt die Ente nur, wenn sie VOR ihm ist (in Blickrichtung) – oder wenn er angegriffen wird.\n" +
             "Steht die Ente hinter ihm, reagiert er nicht, bis er sich beim Patrouillieren von selbst umdreht.")]
    public bool onlyNoticeInFront = true;
    [Tooltip("So lange bleibt er aufmerksam, nachdem er die Ente aus den Augen verloren hat (Sekunden)")]
    public float forgetTime = 3f;

    [Header("Scheren-Angriff")]
    [Tooltip("So nah muss die Ente VOR seinen Scheren sein, damit er zwickt (Abstand von der Vorderkante).")]
    public float attackRange = 1.2f;
    [Tooltip("Warnung vor dem Zwicken (Animation 'Alert', '!' erscheint).")]
    public float alertTime = 0.45f;
    [Tooltip("So lange dauert das Zwicken (Animation 'Attack').")]
    public float attackTime = 0.35f;
    [Tooltip("Ab hier im Zwicken trifft die Schere (Sekunden nach Beginn).")]
    public float attackHitStart = 0.08f;
    [Tooltip("Bis hier trifft die Schere.")]
    public float attackHitEnd = 0.25f;
    [Tooltip("Optional: Collider an der Schere (Kind von Visual, in den Animationen mitbewegt). " +
             "Ist er gesetzt, trifft das Zwicken genau dort, wo dieser Collider gerade ist. Leer = Kasten unten benutzen.")]
    public Collider2D clawHitbox;
    [Tooltip("Treffer-Bereich der Schere (nur wenn Claw Hitbox leer ist): Mitte vor dem Krebs (X = nach vorne) und Größe.")]
    public Vector2 attackOffset = new Vector2(0.8f, 0.2f);
    public Vector2 attackSize = new Vector2(0.9f, 0.6f);
    [Tooltip("So weit schnellt er beim Zwicken nach vorne (Einheiten), immer gleich weit.")]
    public float attackLunge = 1.2f;
    [Tooltip("Wie schnell er nach dem Losschießen abbremst. Klein = gleitet lange aus, groß = stoppt schnell. (Die Strecke bleibt Attack Lunge.)")]
    public float lungeGlide = 5f;
    [Tooltip("Nach dem Schlag so lange im letzten Bild stehen bleiben (Sekunden). Gut zum Bestrafen.")]
    public float attackRecoverTime = 1f;
    [Tooltip("Ist die Ente höher als das über ihm (Einheiten), zwickt er nicht nach vorne.")]
    public float attackMaxHeight = 0.8f;
    [Tooltip("Pause bis zum nächsten Zwicken.")]
    public float attackCooldown = 1.2f;
    [Tooltip("Rückstoß für die Ente beim Scherenhieb (1 = normal).")]
    public float playerKnockbackScale = 0.8f;

    [Header("Panzer")]
    [Tooltip("So weit rutscht die Ente zurück, wenn ihr Schnabel am Panzer abprallt (Einheiten).")]
    public float blockPushDistance = 0.2f;
    [Tooltip("So lange dauert das Zurückrutschen (Sekunden). Länger = weicher.")]
    public float blockPushTime = 0.22f;
    [Tooltip("So lange bleibt er nach dem LETZTEN Abprallen in der Block-Pose (jeder neue Treffer startet die Zeit neu).")]
    public float blockTime = 0.8f;
    [Tooltip("Bildschirmwackeln beim Abprallen (Stärke, Dauer).")]
    public Vector2 blockShake = new Vector2(0.08f, 0.08f);

    [Tooltip("Liegt er auf dem Rücken und die Ente landet normal auf ihm, hüpft sie so stark ab. (Auf dem Panzer ohne Sturzflug gibt es Schaden.)")]
    public float shellBounce = 9f;
    [Tooltip("So stark wird die Ente vom Panzer runtergeschubst, wenn sie ohne Sturzflug draufspringt (X = zur Seite, Y = hoch).")]
    public Vector2 shellPushOff = new Vector2(6f, 6f);
    [Tooltip("So tief unter der Panzer-Oberkante dürfen die Füße der Ente sein und es zählt noch als 'oben drauf'.")]
    public float shellTopTolerance = 0.3f;

    [Header("Auf dem Rücken")]
    [Tooltip("So lange liegt er nach dem Stier-Dash hilflos auf dem Rücken.")]
    public float flippedTime = 2.5f;
    [Tooltip("Kleiner Hüpfer beim Umwerfen.")]
    public float flipHop = 5f;
    [Tooltip("So weit wird er dabei zur Seite geschubst.")]
    public float flipPush = 3f;
    [Tooltip("Zurückdrehen: Hüpfer nach oben.")]
    public float flipBackHop = 6f;
    [Tooltip("Zurückdrehen: so lange dauert die Drehung (Sekunden).")]
    public float flipBackTime = 0.35f;
    [Tooltip("So lange zeigt er nach einem Treffer auf dem Rücken die Hurt-Animation.")]
    public float hurtTime = 0.3f;
    [Tooltip("Kurz vor dem Umdrehen zappelt er (Sekunden vorher), als Warnung.")]
    public float flipBackWarn = 0.6f;
    [Tooltip("So schnell bremst er auf dem Rücken ab (größer = rutscht nach einem Treffer weniger weit)")]
    public float flippedFriction = 25f;
    [Tooltip("So nah geht die Ente beim Schlagen an den Krebs ran, wenn er auf dem Rücken liegt (Einheiten).")]
    public float duckGap = 0.12f;
    public float DuckGap => duckGap;
    [Tooltip("So schwer ist er auf dem Rücken: Die Ente kann ihn dann nicht herumschieben oder mit dem Kopf hochheben")]
    public float stunnedMass = 100f;
    [Tooltip("Sterne-Halo, solange er auf dem Rücken liegt (z. B. dasselbe Prefab wie bei der Kröte)")]
    public GameObject stunEffect;
    [Tooltip("Position der Sterne relativ zum Krebs")]
    public Vector2 stunEffectOffset = new Vector2(0f, 0.6f);

    [Header("Warnung")]
    [Tooltip("Das '!' (gleiches Prefab wie bei der Kröte).")]
    public GameObject warningSign;
    [Tooltip("Position des '!'. X = nach vorne, wird beim Umdrehen gespiegelt.")]
    public Vector2 warningOffset = new Vector2(0.3f, 1f);
    public float warningPopScale = 1.4f;

    [Header("Tod")]
    [Tooltip("Fällt er ins Wasser, geht er unter und zählt als besiegt")]
    public bool drownInWater = true;
    [Tooltip("So tief unter der Wasseroberfläche (Mitte des Krebses) gilt er als ertrunken")]
    public float drownDepth = 0.3f;
    public GameObject deathEffect;
    public float deathGravity = 3f;
    public Vector2 deathLaunchRange = new Vector2(5f, 8f);
    public Vector2 deathSideSpeedRange = new Vector2(2f, 4f);
    public Vector2 deathSpinRange = new Vector2(150f, 350f);
    public float deathRemoveTime = 1.5f;
    public Vector2 hitShake = new Vector2(0.12f, 0.12f);
    public Vector2 deathShake = new Vector2(0.22f, 0.18f);

    [Header("Blitz beim Treffer")]
    public float flashIntensity = 0.85f;
    public int flashCount = 2;
    public float flashPulse = 0.07f;

    [Header("Sounds")]
    [Tooltip("Treffer auf den PANZER von oben (Sturzflug oder Landung auf dem Rücken), z. B. 'Tock'.")]
    public Sfx shellSound = new Sfx { pitch = new Vector2(0.9f, 1.1f) };
    [Tooltip("Schnabelhieb, während er normal steht: Scheren blocken ('Klong').")]
    public Sfx blockSound = new Sfx { pitch = new Vector2(0.9f, 1.1f) };
    [Tooltip("Panzer- und Block-Sound so viele Sekunden VOR dem Treffer starten, damit sie genau beim Aufprall zu hören sind.")]
    public float soundLead = 0.08f;
    [Tooltip("So nah muss der Schnabel sein (Abstand Ente bis Panzerkante), damit der Block-Sound schon beim Ausholen startet.")]
    public float blockSoundReach = 1.3f;
    [Tooltip("Laufen (Dauerschleife). Wird leiser, je weiter die Ente weg ist, und verstummt, wenn er stehen bleibt.")]
    public AudioClip walkSound;
    [Range(0f, 1f)] public float walkVolume = 0.4f;
    [Tooltip("Tonhöhe (zufällig zwischen den Werten, damit nicht alle Krebse gleich klingen).")]
    public Vector2 walkPitch = new Vector2(0.95f, 1.05f);
    [Tooltip("Optional: Mixer-Gruppe für das Laufen (z. B. 'SFX').")]
    public UnityEngine.Audio.AudioMixerGroup walkMixerGroup;
    public Sfx alertSound;
    public Sfx attackSound;
    [Tooltip("Wird auf den Rücken geworfen.")]
    public Sfx flipSound;
    [Tooltip("Dreht sich wieder um.")]
    public Sfx flipBackSound;
    public Sfx hurtSound = new Sfx { pitch = new Vector2(1.2f, 1.4f) };
    public Sfx deathSound = new Sfx { pitch = new Vector2(1.1f, 1.3f) };
    [Tooltip("Bis zu dieser Entfernung zur Ente: volle Lautstärke.")]
    public float fullVolumeDistance = 3f;
    [Tooltip("Ab dieser Entfernung zur Ente ist nichts mehr zu hören.")]
    public float hearingDistance = 12f;

    [Header("Grafik")]
    [Tooltip("Kind-Objekt mit Sprite Renderer und Animator.")]
    public Transform visual;
    [Tooltip("Schaut der Krebs in deinen Bildern nach rechts?")]
    public bool spriteFacesRight = true;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    enum State { Patrol, Pause, Chase, Alert, Attack, Block, Flipped, Hurt, FlipBack, Dead }

    public bool CanDamagePlayer => state != State.Dead && state != State.Flipped && state != State.Hurt
                                   && state != State.FlipBack;
    public int ContactDamage => contactDamage;
    // Panzer: solange er nicht auf dem Rücken liegt, prallt alles ab
    public bool IsShielded(Vector2 hitDirection) => state != State.Flipped && state != State.Hurt && state != State.Dead;

    Rigidbody2D rb;
    Animator animator;
    SpriteRenderer[] renderers;
    Transform player;
    DuckController duck;
    Collider2D[] playerColliders;
    State state = State.Patrol;
    float stateTimer, cooldownTimer;
    int hp, facing = 1, patrolDir = 1;
    float homeX;
    bool attackHit;
    AudioSource walkSource;
    float lastShellSound = -1f, lastBlockSound = -1f;
    bool wasWalking;
    float basePitch = 1f;
    float lungeDistance;
    bool lungeStarted;
    int lastHitFrame = -1, lastRamFrame = -1;
    bool lastHitKilled;
    string currentAnim;
    Vector3 visualBaseScale;
    GameObject activeWarning;
    Vector3 warningBaseScale;
    float warningShownAt;
    MaterialPropertyBlock flashBlock;
    float lastShellSpark = -10f;        // wann zuletzt Panzer-Funken kamen
    float noticedUntil = -999f;         // bis wann er die Ente bemerkt hat
    GameObject activeStunEffect;        // Sterne über dem Kopf
    float baseMass = 1f;                // normale Masse (auf dem Rücken wird er schwer)
    static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    // =====================================================================
    // Unity
    // =====================================================================

    // Teile holen, Startplatz merken
    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
        baseMass = rb ? rb.mass : 1f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        homeX = rb.position.x;
        hp = maxHealth;
        if (!visual && transform.childCount > 0) visual = transform.Find("Visual") ?? transform.GetChild(0);
        if (visual)
        {
            animator = visual.GetComponent<Animator>();
            visualBaseScale = visual.localScale;
        }
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        StartWalkSound();
        var p = GameObject.FindWithTag("Player");
        if (p)
        {
            player = p.transform;
            duck = p.GetComponent<DuckController>();
            playerColliders = p.GetComponentsInChildren<Collider2D>();
        }
        Face(1);
        Play("Idle");
    }

    // Zustände abarbeiten
    void Update()
    {
        float dt = Time.deltaTime;
        if (cooldownTimer > 0f) cooldownTimer -= dt;
        stateTimer += dt;

        if (state != State.Dead && drownInWater && CheckDrown()) return;

        switch (state)
        {
            case State.Patrol: UpdatePatrol(); break;
            case State.Pause: UpdatePause(); break;
            case State.Chase: UpdateChase(); break;
            case State.Alert: UpdateAlert(); break;
            case State.Attack: UpdateAttack(); break;
            case State.Block: if (stateTimer >= blockTime) ToWalking(); break;
            case State.Flipped: UpdateFlipped(); break;
            case State.Hurt:
                BrakeOnGround();
                if (stateTimer >= hurtTime) { state = State.Flipped; Play("Flipped"); }
                break;
            case State.FlipBack: UpdateFlipBack(); break;
            case State.Dead: return;
        }
        AnticipateSounds();
        UpdateShellBounce();
        UpdateWalkSound(dt);
        UpdateWarning();
    }

    // Lauf-Geräusch anlegen (eigene Audioquelle, weil es dauerhaft läuft)
    void StartWalkSound()
    {
        if (!walkSound) return;
        walkSource = gameObject.AddComponent<AudioSource>();
        walkSource.clip = walkSound;
        walkSource.loop = true;
        walkSource.playOnAwake = false;
        walkSource.spatialBlend = 0f;
        walkSource.volume = 0f;
        basePitch = Random.Range(walkPitch.x, walkPitch.y);
        walkSource.pitch = basePitch;
        if (walkMixerGroup) walkSource.outputAudioMixerGroup = walkMixerGroup;
        walkSource.time = Random.Range(0f, walkSound.length * 0.9f);
        walkSource.Play();
    }

    // Nur hörbar, solange er läuft; leiser, je weiter die Ente weg ist. Startet und stoppt mit der Bewegung,
    // und läuft schneller, wenn er schneller krabbelt (Verfolgen)
    void UpdateWalkSound(float dt)
    {
        if (!walkSource) return;
        float speed = Mathf.Abs(rb.linearVelocity.x);
        bool walking = (state == State.Patrol || state == State.Chase) && speed > 0.1f;
        if (walking && !wasWalking) walkSource.time = 0f; // Schritt-Rhythmus beginnt mit der Bewegung
        wasWalking = walking;

        float target = walking ? walkVolume * DistanceVolume() : 0f;
        walkSource.volume = Mathf.MoveTowards(walkSource.volume, target, dt * (walking ? 30f : 15f));
        float speedFactor = walkSpeed > 0f ? Mathf.Clamp(speed / walkSpeed, 0.8f, 1.6f) : 1f;
        walkSource.pitch = basePitch * (walking ? speedFactor : 1f);
        walkSource.panStereo = Pan();
    }

    // 1 = nah, 0 = zu weit weg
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
        return Mathf.Clamp((transform.position.x - player.position.x) / Mathf.Max(hearingDistance, 0.01f), -1f, 1f) * 0.6f;
    }

    // Landet die Ente auf dem Panzer: kleiner Hüpfer statt einsinken (und kein Schaden)
    void UpdateShellBounce()
    {
        if (!duck || state == State.Dead) return;
        if (duck.IsDownDashing || duck.IsDashing) return; // Sturzflug regelt die Ente selbst
        if (!PlayerOnTop() || !TouchingPlayer()) return;
        var drb = duck.GetComponent<Rigidbody2D>();
        if (drb && drb.linearVelocity.y > 0.5f) return;
        if (IsShielded(Vector2.down))
        {
            // normal auf den Panzer gesprungen (ohne Sturzflug): Funken, und das tut weh ...
            if (Time.time - lastShellSpark > 0.3f)
            {
                lastShellSpark = Time.time;
                duck.ShellSparks(new Vector2(duck.transform.position.x, BodyBounds().max.y));
            }
            duck.TakeDamage(contactDamage, rb.position, playerKnockbackScale);
            // ... und die Ente wird IMMER zur näheren Seite runtergeschubst (auch wenn sie gerade unverwundbar ist),
            // damit sie nie auf dem langen Panzer hängen bleibt
            Bounds b = BodyBounds();
            duck.Recoil(new Vector2(b.center.x, rb.position.y), shellPushOff);
        }
        else duck.Bounce(shellBounce); // liegt auf dem Rücken: auf dem Bauch einfach abhüpfen
    }

    // Sind die Füße der Ente über der Oberkante des Panzers?
    bool PlayerOnTop()
    {
        if (!player || playerColliders == null) return false;
        float duckBottom = float.MaxValue;
        foreach (var c in playerColliders)
            if (c && !c.isTrigger) duckBottom = Mathf.Min(duckBottom, c.bounds.min.y);
        return duckBottom > BodyBounds().max.y - shellTopTolerance;
    }

    // Berührt die Ente einen seiner Körper-Collider?
    bool TouchingPlayer()
    {
        foreach (var c in GetComponentsInChildren<Collider2D>())
        {
            if (!c.enabled || c.isTrigger || c == clawHitbox) continue;
            foreach (var pc in playerColliders)
            {
                if (!pc || pc.isTrigger) continue;
                var d = c.Distance(pc);
                if (d.isValid && d.distance <= 0.06f) return true;
            }
        }
        return false;
    }

    // Beim Löschen auch das "!" entfernen
    void OnDestroy()
    {
        if (activeWarning) Destroy(activeWarning);
    }

    // =====================================================================
    // Laufen und Verfolgen
    // =====================================================================

    // Hin und her zwischen den Enden, vor Kanten und Wänden umdrehen
    void UpdatePatrol()
    {
        if (SeesPlayer()) { state = State.Chase; return; }

        float x = rb.position.x;
        if ((patrolDir > 0 && x > homeX + patrolDistance) || (patrolDir < 0 && x < homeX - patrolDistance) || Blocked(patrolDir))
        {
            patrolDir = -patrolDir;
            SetState(State.Pause);
            return;
        }
        Face(patrolDir);
        Move(patrolDir * walkSpeed);
        Play("Walk");
    }

    // Kurze Pause am Ende der Strecke, dann weiterlaufen (oder die Ente verfolgen)
    void UpdatePause()
    {
        Move(0f);
        Play("Idle");
        if (SeesPlayer()) { state = State.Chase; return; }
        if (stateTimer >= turnPause) SetState(State.Patrol);
    }

    // Der Ente hinterher, bis sie in Reichweite der Schere ist
    void UpdateChase()
    {
        if (!SeesPlayer()) { SetState(State.Patrol); return; }
        float dx = player.position.x - rb.position.x;
        Face(dx);
        float gap = GapToPlayer(); // Abstand von seiner Vorderkante (Scheren) bis zur Ente
        bool duckAbove = player.position.y - rb.position.y > attackMaxHeight;
        if (gap <= attackRange && cooldownTimer <= 0f && !duckAbove)
        {
            StartAlert();
            return;
        }
        if (gap <= attackRange * 0.6f || Blocked(facing) || !chasePlayer)
        {
            Move(0f);
            Play("Idle");
            return;
        }
        Move(facing * chaseSpeed);
        Play("Walk");
    }

    // Abstand von seiner Vorderseite (Scheren) bis zur Ente, in Blickrichtung (negativ = Ente steckt schon in ihm)
    float GapToPlayer()
    {
        if (!player) return float.MaxValue;
        Bounds b = BodyBounds();
        float front = facing > 0 ? b.max.x : b.min.x;
        float duckHalf = 0f;
        if (playerColliders != null)
            foreach (var c in playerColliders)
                if (c && !c.isTrigger) { duckHalf = Mathf.Max(duckHalf, c.bounds.extents.x); }
        return (player.position.x - front) * facing - duckHalf;
    }

    // Ist die Ente nah genug und ungefähr auf seiner Höhe?
    bool SeesPlayer()
    {
        if (!player) return false;
        Vector2 d = (Vector2)player.position - rb.position;
        float range = chasePlayer ? chaseRange : attackRange;
        if (Mathf.Abs(d.x) > range || Mathf.Abs(d.y) > sightHeight) return false;
        bool inFront = Mathf.Abs(d.x) < 0.2f || Mathf.Sign(d.x) == facing;
        if (inFront) Notice();             // vor ihm: bemerkt
        return Noticed;                    // hinter ihm und noch nicht bemerkt: nichts tun
    }

    // Aufmerksamkeit: bemerkt (vorne gesehen oder angegriffen) bleibt er eine Weile, dann vergisst er die Ente wieder
    void Notice() => noticedUntil = Time.time + forgetTime;
    bool Noticed => !onlyNoticeInFront || Time.time < noticedUntil;

    // Wand vorne oder kein Boden mehr vor den Füßen?
    bool Blocked(int dir)
    {
        if (groundLayer.value == 0) return false;
        Bounds b = BodyBounds();
        Vector2 front = new Vector2(dir > 0 ? b.max.x + 0.05f : b.min.x - 0.05f, b.min.y + 0.1f);
        bool wall = Physics2D.Raycast(new Vector2(b.center.x, b.min.y + 0.15f), Vector2.right * dir, b.extents.x + 0.15f, groundLayer);
        bool ground = Physics2D.Raycast(front, Vector2.down, 0.5f, groundLayer);
        return wall || !ground;
    }

    // Umriss aller Collider zusammen
    Bounds BodyBounds()
    {
        bool any = false;
        Bounds b = new Bounds(transform.position, Vector3.one * 0.5f);
        foreach (var c in GetComponentsInChildren<Collider2D>())
        {
            if (!c.enabled || c.isTrigger || c == clawHitbox) continue;
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        return b;
    }

    // Waagerechtes Tempo setzen (Fallen bleibt)
    void Move(float vx) => rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);

    // Zurück zum normalen Laufen – oder gleich verfolgen, wenn er die Ente sieht
    void ToWalking()
    {
        SetState(SeesPlayer() ? State.Chase : State.Patrol);
    }

    // =====================================================================
    // Scheren-Angriff
    // =====================================================================

    // Warnung: Scheren hoch, '!' erscheint
    void StartAlert()
    {
        SetState(State.Alert);
        Move(0f);
        Play("Alert");
        ShowWarning();
        PlaySound(alertSound);
    }

    // Warnung: stehen bleiben, zur Ente schauen; ist sie über ihm, abbrechen, sonst nach Alert Time zwicken
    void UpdateAlert()
    {
        Move(0f);
        if (player) Face(player.position.x - rb.position.x);
        // Ente ist inzwischen über ihm: Angriff abbrechen
        if (player && player.position.y - rb.position.y > attackMaxHeight)
        {
            HideWarning();
            cooldownTimer = 0.3f;
            ToWalking();
            return;
        }
        if (stateTimer >= alertTime) StartAttack();
    }

    // Zwicken: nach vorne rutschen, Schere trifft in einem kurzen Zeitfenster
    void StartAttack()
    {
        SetState(State.Attack);
        HideWarning();
        attackHit = false;
        currentAnim = null;
        Play("Attack");
        PlaySound(attackSound);
        // immer dieselbe Strecke nach vorne schnellen (egal wo die Ente steht)
        lungeDistance = attackLunge;
        lungeStarted = false;
    }

    // Zwicken: nach vorne schnellen und ausgleiten, im Treffer-Fenster prüfen, danach kurz stehen bleiben
    void UpdateAttack()
    {
        // Vorschnellen: bei Beginn des Schlags kräftig losschießen, dann wie auf glattem Boden auslaufen (gleiten)
        float vx = rb.linearVelocity.x;
        if (stateTimer < attackHitStart) vx = 0f;
        else if (!lungeStarted)
        {
            lungeStarted = true;
            // so schnell starten, dass er mit dem Abbremsen genau lungeDistance weit gleitet
            vx = facing * lungeDistance * lungeGlide;
        }
        else vx *= Mathf.Exp(-lungeGlide * Time.deltaTime);
        if (Blocked(facing) && vx * facing > 0f) vx = 0f;
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);


        if (!attackHit && stateTimer >= attackHitStart && stateTimer <= attackHitEnd) CheckClawHit();
        // nach dem Schlag noch im letzten Bild stehen bleiben (Clip 'Attack' ohne Loop Time)
        if (stateTimer >= attackTime + attackRecoverTime)
        {
            if (visual) visual.localRotation = Quaternion.identity;
            cooldownTimer = attackCooldown;
            ToWalking();
        }
    }

    // Trifft die Schere die Ente?
    void CheckClawHit()
    {
        if (!duck || playerColliders == null) return;
        if (clawHitbox)
        {
            // die Schere selbst (bewegt sich mit der Animation)
            foreach (var pc in playerColliders)
            {
                if (!pc || pc.isTrigger) continue;
                var d = clawHitbox.Distance(pc);
                if (!d.isValid || d.distance > 0.02f) continue;
                attackHit = true;
                duck.TakeDamage(contactDamage, rb.position, playerKnockbackScale);
                return;
            }
            return;
        }
        Vector2 center = rb.position + new Vector2(attackOffset.x * facing, attackOffset.y);
        foreach (var hit in Physics2D.OverlapBoxAll(center, attackSize, 0f))
        {
            foreach (var pc in playerColliders)
            {
                if (hit != pc || pc.isTrigger) continue;
                attackHit = true;
                duck.TakeDamage(contactDamage, rb.position, playerKnockbackScale);
                return;
            }
        }
    }

    // =====================================================================
    // Treffer
    // =====================================================================

    // Schnabel oder Sturzflug der Ente: Panzer blockt, außer er liegt auf dem Rücken
    public bool TakeHit(int damage, Vector2 direction, float force)
    {
        if (state == State.Dead) return false;
        // mehrere Collider: ein Schlag trifft sonst jeden einzeln -> pro Bild nur einmal zählen
        if (lastHitFrame == Time.frameCount) return lastHitKilled;
        lastHitFrame = Time.frameCount;
        lastHitKilled = false;
        Notice(); // angegriffen = bemerkt

        if (state != State.Flipped && state != State.Hurt)
        {
            // Panzer: kein Schaden. Sturzflug (von oben) federt die Ente einfach hoch (macht die Ente selbst).
            bool fromAbove = direction.y < -0.5f;
            if (!fromAbove) Block();
            else PlayShell();
            return false;
        }

        if (!immortal) hp -= damage;
        StopCoroutine(nameof(Flash));
        StartCoroutine(nameof(Flash));
        CameraFollow.Shake(hitShake.x, hitShake.y);
        if (hp <= 0)
        {
            Die(direction);
            lastHitKilled = true;
            return true;
        }
        PlaySound(hurtSound);
        SetState(State.Hurt);
        currentAnim = null;
        Play("Hurt");
        return false;
    }

    // Schnabel prallt ab: Klong, Ente zurückstoßen, Block-Pose
    void Block()
    {
        if (visual) visual.localRotation = Quaternion.identity;
        PlayBlock();
        CameraFollow.Shake(blockShake.x, blockShake.y);
        if (duck) duck.PushBack(rb.position, blockPushDistance, blockPushTime);
        if (player) Face(player.position.x - rb.position.x);
        HideWarning();
        SetState(State.Block);
        Move(0f);
        currentAnim = null;
        Play("Block");
    }

    // Betäuben (z. B. nach Sturzflug) wirkt nur, wenn er auf dem Rücken liegt: dann bleibt er länger liegen
    public void Stun(float duration)
    {
        if (state == State.Flipped) stateTimer = Mathf.Min(stateTimer, flippedTime - duration);
    }

    // Stier-Dash: auf den Rücken werfen
    public void Ram(Vector2 direction, float force, int damage, float stunTime)
    {
        if (state == State.Dead) return;
        if (lastRamFrame == Time.frameCount) return;
        lastRamFrame = Time.frameCount;
        Notice();
        if (state == State.Flipped || state == State.Hurt)
        {
            // liegt schon: Schaden (falls der Dash welchen macht) und Liegezeit neu starten
            if (damage > 0) TakeHit(damage, direction, force); // spielt Treffer-Sound und Blitz
            else
            {
                // ohne Schaden: kein Blitz, kein Schmerz-Sound, nur kurz wackeln
                CameraFollow.Shake(hitShake.x, hitShake.y);
            }
            if (state != State.Dead)
            {
                stateTimer = 0f;
                // kleiner Hüpfer in Dash-Richtung: man sieht, dass er getroffen wurde
                float s2 = Mathf.Abs(direction.x) > 0.1f ? Mathf.Sign(direction.x) : -facing;
                rb.linearVelocity = new Vector2(s2 * flipPush * 0.5f, flipHop * 0.6f);
            }
            return;
        }
        HideWarning();
        if (visual) visual.localRotation = Quaternion.identity;
        SetState(State.Flipped);
        currentAnim = null;
        Play("Flipped");
        PlaySound(flipSound);
        CameraFollow.Shake(hitShake.x, hitShake.y);
        float side = Mathf.Abs(direction.x) > 0.1f ? Mathf.Sign(direction.x) : -facing;
        rb.linearVelocity = new Vector2(side * flipPush, flipHop);
        // kein Blitz: Umwerfen macht keinen Schaden
    }

    // Auf dem Rücken über den Boden rutschen und abbremsen – aber nicht in der Luft,
    // sonst schluckt die Bremse den Wegflug von der Kopfnuss (3. Schlag)
    void BrakeOnGround()
    {
        if (Mathf.Abs(rb.linearVelocity.y) > 0.3f) return;
        rb.linearVelocity = new Vector2(Mathf.MoveTowards(rb.linearVelocity.x, 0f, flippedFriction * Time.deltaTime), rb.linearVelocity.y);
    }

    // Auf dem Rücken: zappeln, kurz vor dem Umdrehen stärker (Warnung), dann umdrehen
    void UpdateFlipped()
    {
        BrakeOnGround();
        Play("Flipped");
        if (visual)
        {
            float warn = Mathf.InverseLerp(flippedTime - flipBackWarn, flippedTime, stateTimer);
            float wobble = Mathf.Sin(Time.time * 30f) * 6f * warn;
            visual.localRotation = Quaternion.Euler(0f, 0f, wobble);
        }
        if (stateTimer >= flippedTime)
        {
            SetState(State.FlipBack);
            rb.linearVelocity = new Vector2(0f, flipBackHop);
            PlaySound(flipBackSound);
        }
    }

    // Umdrehen per Code: Hüpfer und eine halbe Drehung, in der Mitte Bild von "auf dem Rücken" zu "normal"
    void UpdateFlipBack()
    {
        float t = Mathf.Clamp01(stateTimer / Mathf.Max(flipBackTime, 0.01f));
        // erste Hälfte: Rücken-Bild dreht sich bis 90°, zweite Hälfte: normales Bild dreht sich von -90° zurück auf 0°
        float angle = t < 0.5f ? 180f * t : 180f * t - 180f;
        if (visual) visual.localRotation = Quaternion.Euler(0f, 0f, angle * facing);
        if (t >= 0.5f) Play("Idle");
        if (t >= 1f)
        {
            if (visual) visual.localRotation = Quaternion.identity;
            ToWalking();
        }
    }

    // Besiegt: wie die Kröte drehend in hohem Bogen davon
    void Die(Vector2 direction)
    {
        LevelProgress.EnemyDefeated();   // für die Fortschritts-Ansicht und die 2. Ente
        SetState(State.Dead);
        HideWarning();
        PlaySound(deathSound.HasClip ? deathSound : hurtSound);
        if (walkSource) walkSource.Stop();
        CameraFollow.Shake(deathShake.x, deathShake.y);
        currentAnim = null;
        Play("Death");
        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
        rb.freezeRotation = false;
        rb.gravityScale = deathGravity;
        float side = Mathf.Abs(direction.x) > 0.1f ? Mathf.Sign(direction.x) : (Random.value > 0.5f ? 1f : -1f);
        rb.linearVelocity = new Vector2(side * Random.Range(deathSideSpeedRange.x, deathSideSpeedRange.y),
                                        Random.Range(deathLaunchRange.x, deathLaunchRange.y));
        rb.angularVelocity = -side * Random.Range(deathSpinRange.x, deathSpinRange.y);
        if (deathEffect) Instantiate(deathEffect, transform.position, Quaternion.identity);
        Destroy(gameObject, deathRemoveTime);
    }

    // Ins Wasser gefallen? Dann untergehen lassen (zählt als besiegt)
    bool CheckDrown()
    {
        foreach (var w in WaterZone.All)
        {
            if (!w || !w.ContainsX(transform.position.x)) continue;
            if (transform.position.y > w.SurfaceY - drownDepth) continue;
            Drown();
            return true;
        }
        return false;
    }

    // Untergehen: Collider aus, langsam absinken und ausblenden, zählt als besiegt
    void Drown()
    {
        LevelProgress.EnemyDefeated();
        SetState(State.Dead);
        HideWarning();
        PlaySound(deathSound.HasClip ? deathSound : hurtSound);
        if (walkSource) walkSource.Stop();
        currentAnim = null;
        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
        rb.gravityScale = 0.2f;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.2f, -1f);
        StartCoroutine(SinkFade(0.8f));
        Destroy(gameObject, 1f);
    }

    // Alle Bilder in time Sekunden durchsichtig machen
    IEnumerator SinkFade(float time)
    {
        var rends = GetComponentsInChildren<SpriteRenderer>();
        var start = new float[rends.Length];
        for (int i = 0; i < rends.Length; i++) start[i] = rends[i] ? rends[i].color.a : 1f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = 1f - t / time;
            for (int i = 0; i < rends.Length; i++)
                if (rends[i]) { var c = rends[i].color; c.a = start[i] * k; rends[i].color = c; }
            yield return null;
        }
        foreach (var r in rends) if (r) { var c = r.color; c.a = 0f; r.color = c; }
    }

    // Weiße Blitze (braucht den SpriteFlash-Shader)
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

    // "!" über dem Krebs erzeugen
    void ShowWarning()
    {
        HideWarning();
        if (!warningSign) return;
        activeWarning = Instantiate(warningSign, WarningPos(), Quaternion.identity);
        warningBaseScale = activeWarning.transform.localScale;
        warningShownAt = Time.time;
    }

    // "!" mitwandern lassen und kurz aufploppen
    void UpdateWarning()
    {
        if (!activeWarning) return;
        activeWarning.transform.position = WarningPos();
        float t = Time.time - warningShownAt;
        float pop = t < 0.08f ? Mathf.Lerp(0.2f, warningPopScale, t / 0.08f)
                              : Mathf.Lerp(warningPopScale, 1f, Mathf.Clamp01((t - 0.08f) / 0.1f));
        activeWarning.transform.localScale = warningBaseScale * pop;
    }

    // Position des "!" (X in Blickrichtung gespiegelt)
    Vector3 WarningPos() => transform.position + new Vector3(warningOffset.x * facing, warningOffset.y, 0f);

    // "!" entfernen
    void HideWarning()
    {
        if (activeWarning) Destroy(activeWarning);
        activeWarning = null;
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Zustand wechseln; beim Liegen auf dem Rücken schwer machen und Sterne zeigen
    void SetState(State s)
    {
        state = s;
        stateTimer = 0f;

        // Sterne-Halo nur, solange er auf dem Rücken liegt
        bool dizzy = s == State.Flipped || s == State.Hurt;
        if (rb) rb.mass = dizzy ? stunnedMass : baseMass; // schwer = lässt sich nicht herumschieben
        if (dizzy && stunEffect && !activeStunEffect)
        {
            activeStunEffect = Instantiate(stunEffect, transform);
            activeStunEffect.transform.localPosition = stunEffectOffset;
        }
        else if (!dizzy && activeStunEffect) Destroy(activeStunEffect);
    }

    // In Richtung dx schauen (nur das Bild spiegeln)
    void Face(float dx)
    {
        if (Mathf.Abs(dx) < 0.05f) return;
        facing = dx > 0f ? 1 : -1;
        if (!visual) return;
        float sx = Mathf.Abs(visualBaseScale.x) * facing * (spriteFacesRight ? 1f : -1f);
        visual.localScale = new Vector3(sx, visualBaseScale.y, visualBaseScale.z);
    }

    // Animation abspielen (fehlt sie, dann Idle)
    void Play(string clip)
    {
        if (!animator || currentAnim == clip) return;
        int hash = Animator.StringToHash(clip);
        if (!animator.HasState(0, hash))
        {
            hash = Animator.StringToHash("Idle");
            if (!animator.HasState(0, hash)) return;
        }
        animator.Play(hash, 0, 0f);
        currentAnim = clip;
    }

    // Block-Sound (nie doppelt kurz hintereinander, weil er schon vorher angekündigt wird)
    void PlayBlock()
    {
        if (Time.time - lastBlockSound < 0.2f) return;
        lastBlockSound = Time.time;
        PlaySound(blockSound);
    }

    // Sounds schon KURZ VOR dem Aufprall starten, damit sie genau beim Treffen zu hören sind
    void AnticipateSounds()
    {
        if (!duck || state == State.Dead || !IsShielded(Vector2.down) || playerColliders == null) return;
        Bounds b = BodyBounds();

        // Sturzflug kommt von oben auf den Panzer zu
        if (duck.IsDownDashing)
        {
            var drb = duck.GetComponent<Rigidbody2D>();
            float duckBottom = float.MaxValue;
            float duckX = player.position.x;
            foreach (var c in playerColliders) if (c && !c.isTrigger) duckBottom = Mathf.Min(duckBottom, c.bounds.min.y);
            float fall = drb ? -drb.linearVelocity.y : 0f;
            if (fall > 1f && duckX > b.min.x - 0.3f && duckX < b.max.x + 0.3f)
            {
                float timeToHit = (duckBottom - b.max.y) / fall;
                if (timeToHit >= -0.02f && timeToHit <= soundLead) PlayShell();
            }
        }

        // Schnabelhieb kommt von vorne
        if (duck.IsAttacking && Time.time - lastBlockSound > 0.3f)
        {
            float dirToMe = Mathf.Sign(b.center.x - player.position.x);
            float edge = dirToMe > 0 ? b.min.x : b.max.x;
            float gap = Mathf.Abs(edge - player.position.x);
            bool sameHeight = player.position.y < b.max.y + 0.3f && player.position.y > b.min.y - 1f;
            if (dirToMe == duck.Facing && gap <= blockSoundReach && sameHeight) PlayBlock();
        }
    }

    // Panzer-Sound (nie doppelt kurz hintereinander, falls Sturzflug und Landung beide melden)
    void PlayShell()
    {
        if (Time.time - lastShellSound < 0.15f) return;
        lastShellSound = Time.time;
        PlaySound(shellSound);
    }

    // Sound, leiser je weiter die Ente weg ist
    void PlaySound(Sfx sfx) => SoundFX.Play(sfx, 1f, DistanceVolume(), Pan());

    // Laufweg, Verfolgen-Reichweite und Scheren-Bereich in der Scene anzeigen
    void OnDrawGizmosSelected()
    {
        float hx = Application.isPlaying ? homeX : transform.position.x;
        Vector3 p = transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(hx - patrolDistance, p.y, 0f), new Vector3(hx + patrolDistance, p.y, 0f));
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
        Gizmos.DrawWireCube(p, new Vector3(chaseRange * 2f, sightHeight * 2f, 0f));
        // ab hier zwickt er: Strecke vor seiner Vorderkante
        Bounds bb = BodyBounds();
        int ff = Application.isPlaying ? facing : 1;
        float front = ff > 0 ? bb.max.x : bb.min.x;
        Gizmos.color = Color.magenta;
        Gizmos.DrawLine(new Vector3(front, bb.center.y, 0f), new Vector3(front + attackRange * ff, bb.center.y, 0f));
        if (clawHitbox) return;
        Gizmos.color = Color.red;
        int f = Application.isPlaying ? facing : 1;
        Gizmos.DrawWireCube(p + new Vector3(attackOffset.x * f, attackOffset.y, 0f), attackSize);
    }
}