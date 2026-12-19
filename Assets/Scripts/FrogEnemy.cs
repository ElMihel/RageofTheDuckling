using System.Collections;
using UnityEngine;

// FrogEnemy: Kröte. Läuft hin und her, macht Pausen und quakt, greift die Ente mit der Zunge an.
// Getroffen: blitzt weiß, fliegt zurück. Vom Sturzflug getroffen: ist betäubt.
// Besiegt: fliegt wie im Cartoon drehend aus dem Bild.
[RequireComponent(typeof(Rigidbody2D))]
public class FrogEnemy : MonoBehaviour, IHittable, IDamageSource, IStunnable, IRammable
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Leben")]
    [Tooltip("TEST: Kröte verliert kein Leben und stirbt nicht (Treffer-Effekte passieren trotzdem).")]
    public bool immortal = false;
    public int maxHealth = 3;
    [Tooltip("So viele Herzen verliert die Ente, wenn sie die Kröte berührt.")]
    public int contactDamage = 1;

    [Header("Laufen")]
    public float walkSpeed = 1.5f;
    [Tooltip("So weit läuft die Kröte von ihrem Startpunkt nach links und rechts.")]
    public float patrolDistance = 3f;
    [Tooltip("An Kanten umdrehen, statt runterzufallen.")]
    public bool turnAtEdges = true;

    [Header("Pausen und Quaken")]
    [Tooltip("So lange läuft die Kröte am Stück (zufällig zwischen den beiden Werten).")]
    public Vector2 walkTime = new Vector2(2f, 4f);
    [Tooltip("So lange sitzt sie dann still.")]
    public Vector2 idleTime = new Vector2(1f, 2.5f);
    [Tooltip("An diesen Stellen der Walk-Animation darf sie anhalten (0 = Bild 1; bei 4 Bildern: 0.25 = Bild 2, 0.5 = Bild 3, 0.75 = Bild 4).")]
    public float[] walkStopPoints = new float[] { 0.25f, 0.75f };
    [Range(0f, 1f), Tooltip("Wahrscheinlichkeit, dass sie in einer Pause quakt.")]
    public float croakChance = 0.6f;
    [Tooltip("Dauer der Quak-Animation. Die Bilder werden auf diese Zeit verteilt.")]
    public float croakDuration = 0.7f;

    [Header("Boden-Check")]
    public Transform groundCheck;
    public Vector2 groundCheckSize = new Vector2(0.5f, 0.1f);
    public LayerMask groundLayer;

    [Header("Zungen-Angriff")]
    public bool tongueEnabled = true;
    [Tooltip("So nah muss die Ente sein, damit die Kröte angreift.")]
    public float tongueSightRange = 4f;
    [Tooltip("So weit schnellt die Zunge heraus.")]
    public float tongueRange = 3.5f;
    [Tooltip("Höchster Winkel nach oben (Grad). 0 = nur geradeaus.")]
    public float tongueMaxUpAngle = 45f;
    [Tooltip("Höchster Winkel nach unten (Grad).")]
    public float tongueMaxDownAngle = 20f;
    [Tooltip("Steht die Ente hinter der Kröte, dreht sie sich um.")]
    public bool tongueTurnToPlayer = true;
    [Tooltip("So lange dauert die Animation 'TongueWindup' (Zunge kommt ein Stück raus).")]
    public float tongueWindup = 0.25f;
    [Tooltip("Danach bleibt die Kröte so lange mit rausschauender Zunge stehen (zufällig zwischen den Werten), damit man sich vorbereiten kann.")]
    public Vector2 tongueWindupHold = new Vector2(0.5f, 0.9f);
    [Tooltip("Springt die Ente während der Vorwarnung über die Kröte, dreht sie sich mit um.")]
    public bool tongueTurnDuringWindup = true;
    [Tooltip("So lange muss die Ente auf der anderen Seite sein, bis die Kröte sich umdreht (kleine Verzögerung = fair).")]
    public float tongueTurnDelay = 0.12f;
    [Tooltip("An: Die Kröte bemerkt die Ente nur, wenn sie in ihre Richtung schaut (Ente vor ihr) – oder wenn sie angegriffen wird.\n" +
             "Steht die Ente hinter ihr, reagiert sie nicht, bis sie sich von selbst umdreht. Aus: dreht sich immer zur Ente um.")]
    public bool onlyNoticeInFront = true;
    [Tooltip("So lange bleibt sie aufmerksam, nachdem sie die Ente aus den Augen verloren hat (Sekunden)")]
    public float forgetTime = 3f;
    [Tooltip("Nach einem Umdrehen zur Ente kann sich die Kröte so lange nicht wieder umdrehen (verhindert Hin-und-her-Zappeln).")]
    public float turnToPlayerCooldown = 0.6f;
    [Tooltip("So schnell folgt die Zunge der Ente während der Vorwarnung (Grad pro Sekunde). Klein = träge.")]
    public float tongueAimSpeed = 90f;
    [Tooltip("Am Ende der Vorwarnung wird die Richtung so lange vorher festgelegt (fair zum Ausweichen).")]
    public float tongueAimLock = 0.15f;
    [Tooltip("Zeit zum Rausschnellen (Clip 'TongueOut').")]
    public float tongueShootTime = 0.08f;
    [Tooltip("So lange bleibt die Zunge ganz draußen.")]
    public float tongueHoldTime = 0.12f;
    [Tooltip("Zeit zum Einziehen (Clip 'TongueBack').")]
    public float tongueRetractTime = 0.2f;
    [Tooltip("Pause bis zum nächsten Zungenangriff.")]
    public float tongueCooldown = 1.5f;
    public int tongueDamage = 1;
    [Tooltip("Dicke der Zunge für die Treffer-Prüfung.")]
    public float tongueHitRadius = 0.12f;
    [Tooltip("Maul-Position: X = nach vorne (in Blickrichtung), Y = Höhe über den Füßen.")]
    public Vector2 mouthOffset = new Vector2(0.3f, 0.35f);
    [Tooltip("Zungen-Stück (Sprite-Pivot LINKS Mitte). Kind-Objekt der Kröte, NICHT unter Visual.")]
    public SpriteRenderer tongueBody;
    [Tooltip("Optional: Zungenspitze (Pivot Mitte).")]
    public SpriteRenderer tongueTip;
    [Tooltip("Zunge stoppt an Wänden und Boden.")]
    public bool tongueStopsAtWalls = true;

    [Header("Warnung vor dem Zungenangriff")]
    [Tooltip("Prefab mit dem Ausrufezeichen (Sprite oder TextMeshPro-Text \"!\"). Erscheint über dem Kopf, solange die Kröte zielt.")]
    public GameObject warningSign;
    [Tooltip("Position über den Füßen: X = nach vorne (in Blickrichtung), Y = Höhe.")]
    public Vector2 warningOffset = new Vector2(0f, 1.1f);
    [Tooltip("So viel größer ploppt das Zeichen am Anfang auf.")]
    public float warningPopScale = 1.4f;
    [Tooltip("So stark wippt das Zeichen auf und ab (Einheiten).")]
    public float warningBob = 0.05f;
    [Tooltip("So lange vor dem Schuss blinkt das Zeichen schnell (Sekunden). 0 = kein Blinken.")]
    public float warningBlinkTime = 0.2f;
    [Tooltip("Optional: Sound, wenn das Zeichen erscheint.")]
    public Sfx warningSound;

    [Header("Sounds")]
    [Tooltip("Quaken in der Pause. Pitch-Bereich für Abwechslung, z. B. 0.85 - 1.15.")]
    public Sfx croakSound = new Sfx { pitch = new Vector2(0.85f, 1.15f) };
    [Tooltip("Wenn sie getroffen wird. Tipp: gleicher Quak-Clip, aber höherer Pitch (z. B. 1.3 - 1.6).")]
    public Sfx hitSound = new Sfx { pitch = new Vector2(1.3f, 1.6f) };
    [Tooltip("Wenn sie besiegt wird.")]
    public Sfx deathSound = new Sfx { pitch = new Vector2(1.1f, 1.3f) };
    public Sfx tongueSound;
    [Tooltip("Schritte.")]
    public Sfx stepSound = new Sfx { volume = 0.4f, pitch = new Vector2(0.9f, 1.1f) };
    [Tooltip("Abstand zwischen zwei Schritten beim Laufen (Sekunden).")]
    public float stepInterval = 0.35f;
    [Tooltip("Bis zu diesem Abstand zur Ente ist die Kröte voll laut (Einheiten).")]
    public float fullVolumeDistance = 3f;
    [Tooltip("Ab diesem Abstand hört man sie gar nicht mehr. Dazwischen wird sie langsam leiser.")]
    public float hearingDistance = 12f;
    [Range(0f, 1f), Tooltip("Wie stark der Sound nach links/rechts wandert, je nachdem wo die Kröte steht (0 = gar nicht).")]
    public float stereoAmount = 0.6f;

    [Header("Treffer")]
    public float knockback = 5f;
    public float hitStun = 0.35f;
    [Range(0f, 0.5f), Tooltip("Wie stark die Kröte beim Treffer gestaucht wird. 0 = gar nicht.")]
    public float hitSquash = 0.12f;
    [Range(0f, 1f), Tooltip("Stärke des weißen Blitzes (braucht das Material mit dem Shader 'RageOfTheDuckling/SpriteFlash' am Sprite Renderer). 0 = kein Blitz.")]
    public float flashIntensity = 0.85f;
    [Tooltip("Wie oft es beim Treffer weiß aufblitzt.")]
    public int flashCount = 2;
    [Tooltip("Dauer eines Blitzes (weich hell und wieder normal).")]
    public float flashPulse = 0.07f;

    [Header("Betäubt")]
    [Tooltip("Optional: Effekt über dem Kopf, solange die Kröte betäubt ist (z. B. kreisende Sterne).")]
    public GameObject stunEffect;
    [Tooltip("So schwer ist er, solange er betäubt ist: Die Ente kann ihn dann nicht herumschieben oder mit dem Kopf hochheben")]
    public float stunnedMass = 100f;
    [Tooltip("Position des Effekts: X = nach vorne (in Blickrichtung), Y = Höhe über den Füßen.")]
    public Vector2 stunEffectOffset = new Vector2(0f, 0.8f);
    [Tooltip("Wie stark die Kröte beim Betäubtsein hin und her schwankt (Grad).")]
    public float dizzySway = 6f;
    [Tooltip("An: Ein Schlag weckt die betäubte Kröte sofort auf.")]
    public bool hitEndsStun = false;

    [Header("Ins Wasser fallen")]
    [Tooltip("Fällt die Kröte ins Wasser (z. B. vom Stier-Dash von der Seerose geschubst), geht sie unter.")]
    public bool drownInWater = true;
    [Tooltip("So tief unter der Wasseroberfläche gilt sie als untergegangen.")]
    public float drownDepth = 0.5f;

    [Header("Tod")]
    public GameObject deathEffect;
    [Tooltip("So hoch fliegt die besiegte Kröte weg (zufällig zwischen den beiden Werten).")]
    public Vector2 deathLaunchRange = new Vector2(5f, 8f);
    [Tooltip("So schnell fliegt sie zur Seite weg (zufällig zwischen den beiden Werten).")]
    public Vector2 deathSideSpeedRange = new Vector2(2f, 4f);
    [Tooltip("So schnell dreht sie sich dabei (Grad pro Sekunde, zufällig). 0 / 0 = keine Saltos.")]
    public Vector2 deathSpinRange = new Vector2(150f, 350f);

    [Header("Grafik")]
    [Tooltip("Kind-Objekt mit SpriteRenderer und Animator. Sprite-Pivot unten!")]
    public Transform visual;
    public SpriteRenderer spriteRenderer;
    public Animator animator;

    // =====================================================================
    // Für andere Skripte (Ente)
    // =====================================================================

    // Betäubte oder besiegte Kröten tun nicht weh
    public bool CanDamagePlayer => !dead && stunTimer <= 0f && dizzyTimer <= 0f;
    public int ContactDamage => contactDamage;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    enum WalkState { Walking, Stopping, Idling, Croaking }
    enum TongueState { None, Windup, Shoot, Hold, Retract }

    // Allgemein
    Rigidbody2D rb;
    Transform player;
    Collider2D playerCollider;
    DuckController duck;
    int hp;
    int facing = -1;
    bool grounded, dead;

    // Laufen und Pausen
    WalkState walkState = WalkState.Walking;
    float startX, turnCooldown;
    float stateTimer, idleElapsed, croakAt, croakTimer, lastPhase, stoppingTime, stepTimer;
    bool croakPlanned;

    // Treffer und Betäubung
    float stunTimer, dizzyTimer;
    GameObject activeStunEffect;
    float baseMass = 1f;

    // Zunge
    TongueState tongueState = TongueState.None;
    float tongueTimer, tongueCooldownTimer, tongueAim, tongueLength, windupTotal, tongueTurnTimer, playerTurnCooldown;
    bool tongueHitDone;
    float noticedUntil = -999f; // bis wann sie die Ente bemerkt hat
    Vector3 tongueBodyBaseScale = Vector3.one;
    GameObject activeWarning;
    Vector3 warningBaseScale = Vector3.one;

    // Grafik
    Vector3 visualBaseScale = Vector3.one;
    Vector2 squash = Vector2.one;
    Color defaultColor;
    string currentAnim;
    MaterialPropertyBlock flashBlock;
    static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    Vector2 MouthPosition => (Vector2)transform.position + new Vector2(mouthOffset.x * facing, mouthOffset.y);
    Vector2 PlayerCenter => playerCollider ? (Vector2)playerCollider.bounds.center : (Vector2)player.position;

    // =====================================================================
    // Unity
    // =====================================================================

    // Startwerte merken, Zunge verstecken
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        baseMass = rb ? rb.mass : 1f;
        hp = maxHealth;
        startX = transform.position.x;
        stateTimer = Random.Range(walkTime.x, walkTime.y);
        tongueCooldownTimer = Random.Range(0.3f, 0.8f);
        if (visual) visualBaseScale = visual.localScale;
        if (tongueBody) tongueBodyBaseScale = tongueBody.transform.localScale;
        if (spriteRenderer) defaultColor = spriteRenderer.color;
        HideTongue();
    }

    // Ente suchen; Kröten sollen nicht miteinander zusammenstoßen
    void Start()
    {
        Physics2D.IgnoreLayerCollision(gameObject.layer, gameObject.layer, true);
        var p = GameObject.FindWithTag("Player");
        if (!p) return;
        player = p.transform;
        playerCollider = p.GetComponent<Collider2D>();
        duck = p.GetComponent<DuckController>();
    }

    // Jedes Frame: je nach Zustand getroffen, betäubt, Zunge oder laufen
    void Update()
    {
        UpdateVisual();
        if (dead) return;
        if (drownInWater && CheckDrown()) return;

        grounded = groundCheck != null && rb.linearVelocity.y <= 0.1f &&
                   Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, groundLayer);

        if (stunTimer > 0f)
        {
            UpdateHurt();
            return;
        }
        if (dizzyTimer > 0f)
        {
            UpdateDizzy();
            return;
        }

        if (tongueCooldownTimer > 0f) tongueCooldownTimer -= Time.deltaTime;
        if (playerTurnCooldown > 0f) playerTurnCooldown -= Time.deltaTime;

        if (tongueState != TongueState.None)
        {
            UpdateTongue();
            return;
        }
        if (CanStartTongue())
        {
            StartTongue();
            return;
        }
        Walk();
    }

    // =====================================================================
    // Laufen, Pausen und Quaken
    // =====================================================================

    // Ablauf: laufen -> an einer Halte-Pose anhalten -> sitzen (evtl. quaken) -> weiterlaufen
    void Walk()
    {
        if (!grounded)
        {
            PlayAnim("Hop"); // in der Luft
            return;
        }

        float dt = Time.deltaTime;
        switch (walkState)
        {
            case WalkState.Walking:
                StepForward();
                StepSound();
                stateTimer -= dt;
                if (stateTimer <= 0f)
                {
                    walkState = WalkState.Stopping;
                    lastPhase = WalkPhase();
                    stoppingTime = 0f;
                }
                break;

            case WalkState.Stopping:
                // weiterlaufen, bis die Laufanimation an einer Halte-Pose ankommt
                StepForward();
                StepSound();
                stoppingTime += dt;
                if (ReachedStopPose() || stoppingTime > 1.5f) StartIdle();
                break;

            case WalkState.Idling:
                StandStill();
                PlayAnim("Idle");
                idleElapsed += dt;
                stateTimer -= dt;
                if (croakPlanned && idleElapsed >= croakAt)
                {
                    croakPlanned = false;
                    walkState = WalkState.Croaking;
                    croakTimer = 0f;
                    squash = new Vector2(0.9f, 1.15f);
                    PlaySound(croakSound);
                }
                else if (stateTimer <= 0f)
                {
                    walkState = WalkState.Walking;
                    stateTimer = Random.Range(walkTime.x, walkTime.y);
                }
                break;

            case WalkState.Croaking:
                StandStill();
                croakTimer += dt;
                float t = croakDuration > 0f ? croakTimer / croakDuration : 1f;
                if (!PlayFrame("Croak", t)) PlayAnim("Idle");
                if (croakTimer >= croakDuration) walkState = WalkState.Idling;
                break;
        }
    }

    // Ein Stück in Blickrichtung laufen, bei Bedarf umdrehen
    void StepForward()
    {
        turnCooldown -= Time.deltaTime;
        if (turnCooldown <= 0f && ShouldTurn())
        {
            facing = -facing;
            turnCooldown = 0.3f;
        }
        rb.linearVelocity = new Vector2(facing * walkSpeed, rb.linearVelocity.y);
        PlayAnim("Walk");
    }

    // Am Boden langsam abbremsen
    void StandStill()
    {
        rb.linearVelocity = new Vector2(Mathf.MoveTowards(rb.linearVelocity.x, 0f, 25f * Time.deltaTime), rb.linearVelocity.y);
    }

    // Pause beginnen und zufällig entscheiden, ob (und wann) gequakt wird
    void StartIdle()
    {
        walkState = WalkState.Idling;
        stateTimer = Random.Range(idleTime.x, idleTime.y);
        idleElapsed = 0f;
        croakPlanned = Random.value < croakChance && stateTimer > croakDuration + 0.3f;
        if (croakPlanned) croakAt = Random.Range(0.3f, stateTimer - croakDuration);
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    // Wo in der Laufanimation sind wir gerade? (0 bis 1)
    float WalkPhase()
    {
        if (animator == null || currentAnim != "Walk") return 0f;
        return Mathf.Repeat(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f);
    }

    // Wurde seit dem letzten Frame eine Halte-Pose der Laufanimation erreicht?
    bool ReachedStopPose()
    {
        if (animator == null || currentAnim != "Walk" || walkStopPoints == null || walkStopPoints.Length == 0)
            return true;
        float phase = WalkPhase();
        bool reached = false;
        foreach (float p in walkStopPoints)
        {
            bool crossed = lastPhase <= phase
                ? (p > lastPhase && p <= phase)
                : (p > lastPhase || p <= phase); // Animation ist von vorne losgegangen
            if (crossed) { reached = true; break; }
        }
        lastPhase = phase;
        return reached;
    }

    // Umdrehen am Ende des Laufbereichs, an Wänden und (optional) an Kanten
    bool ShouldTurn()
    {
        float x = transform.position.x;
        if (facing > 0 && x > startX + patrolDistance) return true;
        if (facing < 0 && x < startX - patrolDistance) return true;

        Vector2 pos = transform.position;
        if (Physics2D.Raycast(pos + Vector2.up * 0.3f, Vector2.right * facing, 0.45f, groundLayer)) return true;
        if (turnAtEdges && !Physics2D.Raycast(pos + new Vector2(facing * 0.45f, 0.1f), Vector2.down, 0.5f, groundLayer)) return true;
        return false;
    }

    // =====================================================================
    // Zungen-Angriff
    // =====================================================================

    // Winkel zur Ente: 0 = geradeaus in Blickrichtung, positiv = nach oben
    float AngleToPlayer()
    {
        Vector2 d = PlayerCenter - MouthPosition;
        return Mathf.Atan2(d.y, Mathf.Abs(d.x)) * Mathf.Rad2Deg;
    }

    // Ist die Ente nah genug, im Winkelbereich und nicht hinter einer Wand? (dreht sich ggf. zu ihr um)
    bool CanStartTongue()
    {
        if (!tongueEnabled || !grounded || player == null || tongueCooldownTimer > 0f) return false;

        Vector2 target = PlayerCenter;
        Vector2 d = target - MouthPosition;
        if (d.magnitude > tongueSightRange) return false;

        int side = d.x >= 0f ? 1 : -1;
        int oldFacing = facing;
        if (side == facing) Notice();   // Ente steht vor ihr: bemerkt
        if (side != facing)
        {
            if (!tongueTurnToPlayer || playerTurnCooldown > 0f) return false;
            if (onlyNoticeInFront && !Noticed) return false; // hinter ihr und noch nicht bemerkt: nichts tun
            facing = side; // probeweise umdrehen, nur behalten, wenn sie wirklich angreift
        }

        float a = AngleToPlayer();
        bool ok = a <= tongueMaxUpAngle + 15f && a >= -tongueMaxDownAngle - 15f
                  && !Physics2D.Linecast(MouthPosition, target, groundLayer);

        if (!ok) { facing = oldFacing; return false; }
        if (facing != oldFacing) playerTurnCooldown = turnToPlayerCooldown;
        return true;
    }

    // Aufmerksamkeit: bemerkt (vorne gesehen oder angegriffen) bleibt sie eine Weile, dann vergisst sie die Ente wieder
    void Notice() => noticedUntil = Time.time + forgetTime;
    bool Noticed => !onlyNoticeInFront || Time.time < noticedUntil;

    // Vorwarnung beginnen (Zunge schaut raus, Kröte zielt)
    void StartTongue()
    {
        tongueState = TongueState.Windup;
        windupTotal = tongueWindup + Random.Range(tongueWindupHold.x, tongueWindupHold.y);
        tongueTurnTimer = 0f;
        tongueTimer = 0f;
        tongueHitDone = false;
        ShowWarning();
        tongueLength = 0f;
        tongueAim = Mathf.Clamp(AngleToPlayer(), -tongueMaxDownAngle, tongueMaxUpAngle);
        squash = new Vector2(1.05f, 0.95f);
        currentAnim = null;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    // Ablauf der Zunge: Vorwarnung -> rausschnellen -> halten -> einziehen
    void UpdateTongue()
    {
        StandStill();
        tongueTimer += Time.deltaTime;

        switch (tongueState)
        {
            case TongueState.Windup:
                {
                    UpdateWarning();
                    if (player && tongueTimer < windupTotal - tongueAimLock) UpdateWindupAim();
                    float t = tongueWindup > 0f ? tongueTimer / tongueWindup : 1f;
                    // Animation einmal abspielen, dann letztes Bild halten
                    if (!PlayFrame("TongueWindup", t) && !PlayFrame("Croak", t)) PlayAnim("Idle");
                    if (tongueTimer >= windupTotal) NextTongueState(TongueState.Shoot);
                    break;
                }
            case TongueState.Shoot:
                {
                    float t = tongueShootTime > 0f ? Mathf.Clamp01(tongueTimer / tongueShootTime) : 1f;
                    tongueLength = MaxTongueLength() * (1f - (1f - t) * (1f - t)); // schnell raus, sanft am Ende
                    PlayTongueAnim("TongueOut", t);
                    CheckTongueHit();
                    if (t >= 1f) NextTongueState(TongueState.Hold);
                    break;
                }
            case TongueState.Hold:
                {
                    tongueLength = MaxTongueLength();
                    PlayTongueAnim("TongueOut", 0.999f);
                    CheckTongueHit();
                    if (tongueTimer >= tongueHoldTime) NextTongueState(TongueState.Retract);
                    break;
                }
            case TongueState.Retract:
                {
                    float t = tongueRetractTime > 0f ? Mathf.Clamp01(tongueTimer / tongueRetractTime) : 1f;
                    tongueLength = MaxTongueLength() * (1f - t * t);
                    if (!PlayFrame("TongueBack", t)) PlayTongueAnim("TongueOut", 0.999f);
                    if (t >= 1f) EndTongue();
                    break;
                }
        }
        DrawTongue();
    }

    // Während der Vorwarnung: träge hinterherzielen und mitdrehen, wenn die Ente rüberspringt
    void UpdateWindupAim()
    {
        int side = player.position.x >= transform.position.x ? 1 : -1;
        if (tongueTurnDuringWindup && side != facing)
        {
            tongueTurnTimer += Time.deltaTime;
            if (tongueTurnTimer >= tongueTurnDelay && playerTurnCooldown <= 0f)
            {
                facing = side;
                playerTurnCooldown = turnToPlayerCooldown;
                tongueTurnTimer = 0f;
                tongueAim = Mathf.Clamp(AngleToPlayer(), -tongueMaxDownAngle, tongueMaxUpAngle);
                squash = new Vector2(0.9f, 1.1f);
            }
        }
        else tongueTurnTimer = 0f;

        float want = Mathf.Clamp(AngleToPlayer(), -tongueMaxDownAngle, tongueMaxUpAngle);
        tongueAim = Mathf.MoveTowards(tongueAim, want, tongueAimSpeed * Time.deltaTime);
    }

    // Zungen-Animation zeigen, mit Ersatz, falls sie fehlt
    void PlayTongueAnim(string state, float t)
    {
        if (!PlayFrame(state, t) && !PlayFrame("TongueWindup", 0.999f)) PlayAnim("Idle");
    }

    // In die nächste Phase der Zunge wechseln
    void NextTongueState(TongueState next)
    {
        HideWarning(); // ab dem Schuss ist die Warnung vorbei
        tongueState = next;
        tongueTimer = 0f;
        if (next == TongueState.Shoot)
        {
            squash = new Vector2(1.08f, 0.94f);
            PlaySound(tongueSound);
        }
    }

    // Richtung der Zunge als Vektor
    Vector2 TongueDirection()
    {
        float rad = tongueAim * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(rad) * facing, Mathf.Sin(rad));
    }

    // Volle Zungenlänge, gekürzt, falls eine Wand im Weg ist
    float MaxTongueLength()
    {
        if (!tongueStopsAtWalls) return tongueRange;
        RaycastHit2D hit = Physics2D.Raycast(MouthPosition, TongueDirection(), tongueRange, groundLayer);
        return hit ? hit.distance : tongueRange;
    }

    // Trifft die Zunge die Ente? (einmal pro Angriff, durch den Dash kann man hindurch)
    void CheckTongueHit()
    {
        if (tongueHitDone || duck == null || tongueLength <= 0.01f) return;
        foreach (var h in Physics2D.CircleCastAll(MouthPosition, tongueHitRadius, TongueDirection(), tongueLength))
        {
            if (h.collider != playerCollider) continue;
            if (duck.IsDashing && duck.dashInvincible) return;
            tongueHitDone = true;
            duck.TakeDamage(tongueDamage, transform.position);
            return;
        }
    }

    // Zungen-Stück und Spitze passend zur Länge und Richtung hinlegen
    void DrawTongue()
    {
        if (tongueLength <= 0.01f) { HideTongue(); return; }
        Vector2 dir = TongueDirection();
        Vector2 mouth = MouthPosition;
        Quaternion rot = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        bool flipY = dir.x < 0f; // nach links: nicht auf dem Kopf stehen

        if (tongueBody && tongueBody.sprite)
        {
            tongueBody.enabled = true;
            tongueBody.flipX = false;
            tongueBody.flipY = flipY;
            Sprite sp = tongueBody.sprite;
            Vector2 n = new Vector2(-dir.y, dir.x);
            if (tongueBody.drawMode != SpriteDrawMode.Simple)
            {
                // Tiled/Sliced: Breite = Zungenlänge, Pivot beachten
                tongueBody.size = new Vector2(tongueLength, tongueBody.size.y);
                tongueBody.transform.localScale = tongueBodyBaseScale;
                float height = tongueBody.size.y * Mathf.Abs(tongueBodyBaseScale.y);
                Vector2 pivot01 = new Vector2(sp.pivot.x / sp.rect.width, sp.pivot.y / sp.rect.height);
                float centerY = (0.5f - pivot01.y) * height * (flipY ? -1f : 1f);
                tongueBody.transform.SetPositionAndRotation(mouth + dir * (pivot01.x * tongueLength) - n * centerY, rot);
            }
            else
            {
                // Simple: nur den sichtbaren Teil des Sprites strecken (durchsichtiger Rand zählt nicht)
                Bounds vb = VisibleBounds(sp);
                float sx = tongueLength / Mathf.Max(vb.size.x, 0.0001f);
                float sy = tongueBodyBaseScale.y;
                tongueBody.transform.localScale = new Vector3(sx, sy, tongueBodyBaseScale.z);
                float cy = vb.center.y * sy * (flipY ? -1f : 1f);
                tongueBody.transform.SetPositionAndRotation(mouth - dir * (vb.min.x * sx) - n * cy, rot);
            }
        }
        if (tongueTip)
        {
            tongueTip.enabled = true;
            tongueTip.flipY = flipY;
            // Mitte der Spitze ans Zungenende (egal wo ihr Pivot sitzt)
            Vector3 c = tongueTip.sprite ? VisibleBounds(tongueTip.sprite).center : Vector3.zero;
            if (flipY) c.y = -c.y;
            c = Vector3.Scale(c, tongueTip.transform.lossyScale);
            Vector2 end = mouth + dir * tongueLength;
            tongueTip.transform.SetPositionAndRotation(end - (Vector2)(rot * c), rot);
        }
    }

    // Umriss der sichtbaren Pixel eines Sprites (ohne durchsichtigen Rand)
    static Bounds VisibleBounds(Sprite sp)
    {
        Vector2[] v = sp.vertices;
        if (v == null || v.Length == 0) return sp.bounds;
        Vector2 min = v[0], max = v[0];
        foreach (var p in v) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        var b = new Bounds();
        b.SetMinMax(min, max);
        return b;
    }

    // Zunge unsichtbar machen
    void HideTongue()
    {
        if (tongueBody) tongueBody.enabled = false;
        if (tongueTip) tongueTip.enabled = false;
    }

    // Ausrufezeichen über dem Kopf erzeugen (Kind der Kröte, damit es mitwandert)
    void ShowWarning()
    {
        HideWarning();
        if (!warningSign) return;
        activeWarning = Instantiate(warningSign, transform);
        warningBaseScale = activeWarning.transform.localScale;
        UpdateWarning();
        PlaySound(warningSound);
    }

    // Zeichen über dem Kopf halten: aufploppen, leicht wippen, kurz vor dem Schuss schnell blinken
    void UpdateWarning()
    {
        if (!activeWarning) return;
        activeWarning.transform.localPosition = new Vector3(
            warningOffset.x * facing,
            warningOffset.y + Mathf.Sin(tongueTimer * 18f) * warningBob, 0f);

        float t = tongueTimer;
        float pop = t < 0.08f ? Mathf.Lerp(0.2f, warningPopScale, t / 0.08f)
                              : Mathf.Lerp(warningPopScale, 1f, Mathf.Clamp01((t - 0.08f) / 0.1f));
        activeWarning.transform.localScale = warningBaseScale * pop;

        bool blink = warningBlinkTime > 0f && t > windupTotal - warningBlinkTime;
        bool visible = !blink || Mathf.Repeat(t, 0.08f) < 0.05f;
        foreach (var r in activeWarning.GetComponentsInChildren<Renderer>()) r.enabled = visible;
    }

    // Zeichen entfernen
    void HideWarning()
    {
        if (activeWarning) Destroy(activeWarning);
        activeWarning = null;
    }

    // Angriff normal beenden, kurz verschnaufen, dann weiterlaufen
    void EndTongue()
    {
        CancelTongue();
        walkState = WalkState.Idling;
        stateTimer = 0.4f;
        idleElapsed = 0f;
        croakPlanned = false;
        currentAnim = null;
    }

    // Angriff sofort abbrechen (z. B. bei einem Treffer)
    void CancelTongue()
    {
        HideWarning();
        if (tongueState == TongueState.None) return;
        tongueState = TongueState.None;
        tongueLength = 0f;
        tongueCooldownTimer = tongueCooldown;
        HideTongue();
    }

    // =====================================================================
    // Treffer und Betäubung
    // =====================================================================

    // Von der Ente getroffen: Leben abziehen, Blitz, Rückstoß, ggf. besiegt
    public bool TakeHit(int damage, Vector2 direction, float force)
    {
        if (dead) return false;

        if (!immortal) hp -= damage;
        if (hp > 0 || immortal) PlaySound(hitSound);
        CancelTongue();
        StopCoroutine(nameof(Flash));
        StartCoroutine(nameof(Flash));
        squash = new Vector2(1f + hitSquash, 1f - hitSquash);

        if (hp <= 0)
        {
            Die(direction, force);
            return true;
        }

        stunTimer = hitStun;
        if (hitEndsStun && dizzyTimer > 0f) EndStun();
        currentAnim = null; // Hurt-Animation bei jedem Treffer von vorn
        walkState = WalkState.Walking;
        stateTimer = Random.Range(walkTime.x, walkTime.y);
        float vy = direction.y < 0f ? -2f : 3f + 2f * force;
        rb.linearVelocity = new Vector2(direction.x * knockback * force, vy);
        if (Mathf.Abs(direction.x) > 0.1f) facing = direction.x > 0 ? -1 : 1; // schaut zur Ente
        Notice(); // angegriffen = bemerkt
        return false;
    }

    // Kurz nach einem Treffer: Hurt-Animation; Betäubung läuft weiter (wird durch Schläge nicht verlängert)
    void UpdateHurt()
    {
        stunTimer -= Time.deltaTime;
        if (dizzyTimer > 0f)
        {
            dizzyTimer -= Time.deltaTime;
            if (dizzyTimer <= 0f) EndStun();
        }
        float t = hitStun > 0f ? 1f - stunTimer / hitStun : 1f;
        if (!PlayFrame("Hurt", t)) PlayAnim("Hurt");
    }

    // Betäubt: stehen bleiben, schwanken, Sterne über dem Kopf
    void UpdateDizzy()
    {
        dizzyTimer -= Time.deltaTime;
        if (grounded) StandStill();
        PlayAnim("Stunned");
        PlaceStunEffect();
        if (dizzyTimer <= 0f) EndStun();
    }

    // Vom Stier-Dash gerammt: wegfliegen und kurz betäubt sein (Schaden nur, wenn eingestellt)
    public void Ram(Vector2 direction, float force, int damage, float stunTime)
    {
        if (dead) return;
        if (!immortal) hp -= damage;
        if (hp <= 0)
        {
            Die(direction, force / 5f);
            return;
        }
        PlaySound(hitSound);
        if (damage > 0) { StopCoroutine(nameof(Flash)); StartCoroutine(nameof(Flash)); } // Blitz nur bei echtem Schaden
        Stun(stunTime);
        stunTimer = 0f;
        if (Mathf.Abs(direction.x) > 0.1f) facing = direction.x > 0 ? -1 : 1; // schaut zur Ente
        Notice(); // angegriffen = bemerkt
        rb.linearVelocity = direction * force; // Flugrichtung und -tempo kommen von der Ente
        squash = new Vector2(1f - hitSquash * 2f, 1f + hitSquash * 2f);
    }

    // Ist die Kröte ins Wasser gefallen? Dann untergehen lassen
    bool CheckDrown()
    {
        foreach (var w in WaterZone.All)
        {
            if (!w.ContainsX(transform.position.x)) continue;
            if (transform.position.y > w.SurfaceY - drownDepth) return false;
            Drown();
            return true;
        }
        return false;
    }

    // Untergehen: nicht mehr gefährlich, langsam absinken, dann verschwinden
    void Drown()
    {
        dead = true;
        CancelTongue();
        if (activeStunEffect) Destroy(activeStunEffect);
        PlaySound(deathSound.HasClip ? deathSound : hitSound);
        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
        rb.gravityScale = 0.2f;
        rb.linearVelocity = new Vector2(0f, -1f);
        LevelProgress.EnemyDefeated();   // untergegangen zählt auch als besiegt
        StartCoroutine(SinkFade(0.8f));  // beim Absinken ausblenden, statt hinter den Seerosen zu "verschwinden"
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

    // Von außen betäuben (z. B. Sturzflug der Ente)
    public void Stun(float duration)
    {
        if (dead || duration <= 0f) return;
        dizzyTimer = Mathf.Max(dizzyTimer, duration);
        if (rb) rb.mass = stunnedMass; // schwer: die Ente kann ihn nicht herumschieben oder mit dem Kopf hochheben
        CancelTongue();
        squash = new Vector2(1.4f, 0.6f);
        currentAnim = null;
        if (stunEffect && activeStunEffect == null)
        {
            activeStunEffect = Instantiate(stunEffect, transform);
            PlaceStunEffect();
        }
    }

    // Sterne an den Kopf setzen (folgen der Blickrichtung)
    void PlaceStunEffect()
    {
        if (!activeStunEffect) return;
        activeStunEffect.transform.localPosition = new Vector3(stunEffectOffset.x * facing, stunEffectOffset.y, 0f);
    }

    // Betäubung beenden und weiterlaufen
    void EndStun()
    {
        dizzyTimer = 0f;
        if (rb) rb.mass = baseMass;
        if (activeStunEffect) Destroy(activeStunEffect);
        walkState = WalkState.Walking;
        stateTimer = Random.Range(walkTime.x, walkTime.y);
        if (visual) visual.localRotation = Quaternion.identity;
    }

    // Weiße Blitze beim Treffer (Echtzeit, läuft auch im Hit-Stop)
    IEnumerator Flash()
    {
        if (!spriteRenderer) yield break;
        spriteRenderer.color = defaultColor;
        var mat = spriteRenderer.sharedMaterial;
        if (!mat || !mat.HasProperty(FlashAmountId)) yield break;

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

    // Helligkeit des weißen Blitzes im Shader setzen
    void SetFlash(float amount)
    {
        if (!spriteRenderer) return;
        if (flashBlock == null) flashBlock = new MaterialPropertyBlock();
        spriteRenderer.GetPropertyBlock(flashBlock);
        flashBlock.SetFloat(FlashAmountId, Mathf.Clamp01(amount));
        spriteRenderer.SetPropertyBlock(flashBlock);
    }

    // Besiegt: Collider aus, drehend aus dem Bild fliegen, nach 1,5 s löschen
    void Die(Vector2 direction, float force)
    {
        LevelProgress.EnemyDefeated();   // für die Fortschritts-Ansicht und die 2. Ente
        dead = true;
        PlaySound(deathSound.HasClip ? deathSound : hitSound);
        if (spriteRenderer) spriteRenderer.color = defaultColor;
        dizzyTimer = 0f;
        CancelTongue();
        if (activeStunEffect) Destroy(activeStunEffect);
        PlayAnim("Hurt");

        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;

        float side = Mathf.Abs(direction.x) > 0.1f ? Mathf.Sign(direction.x) : (Random.value > 0.5f ? 1f : -1f);
        rb.constraints = RigidbodyConstraints2D.None;
        rb.gravityScale = 3f;
        float up = Random.Range(deathLaunchRange.x, deathLaunchRange.y);
        float sideSpeed = Random.Range(deathSideSpeedRange.x, deathSideSpeedRange.y);
        float spin = Random.Range(deathSpinRange.x, deathSpinRange.y);
        rb.linearVelocity = new Vector2(side * (sideSpeed + force), up);
        rb.angularVelocity = -side * spin;

        if (deathEffect) Instantiate(deathEffect, transform.position + Vector3.up * 0.3f, Quaternion.identity);
        Destroy(gameObject, 1.5f);
    }

    // =====================================================================
    // Sounds
    // =====================================================================

    // Beim Laufen in festen Abständen einen Schritt-Sound abspielen
    void StepSound()
    {
        stepTimer -= Time.deltaTime;
        if (stepTimer > 0f) return;
        PlaySound(stepSound);
        stepTimer = stepInterval;
    }

    // Sound abspielen: leiser, je weiter weg die Ente ist; links/rechts je nach Position
    void PlaySound(Sfx sfx)
    {
        Vector3 listener = player ? player.position : (Camera.main ? Camera.main.transform.position : transform.position);
        float dist = Vector2.Distance(listener, transform.position);
        float volume = 1f - Mathf.InverseLerp(fullVolumeDistance, hearingDistance, dist);
        volume *= volume; // klingt natürlicher als linear
        volume *= SoundBlocker.Factor(transform.position, listener); // Höhlen dämpfen
        float pan = Mathf.Clamp((transform.position.x - listener.x) / Mathf.Max(hearingDistance, 0.01f), -1f, 1f) * stereoAmount;
        SoundFX.Play(sfx, 1f, volume, pan);
    }

    // =====================================================================
    // Grafik und Animation
    // =====================================================================

    // Squash zurückfedern, Blickrichtung setzen, beim Betäubtsein schwanken
    void UpdateVisual()
    {
        if (!visual) return;
        squash = Vector2.Lerp(squash, Vector2.one, Time.deltaTime * 10f);
        visual.localScale = new Vector3(
            visualBaseScale.x * facing * squash.x,
            visualBaseScale.y * squash.y,
            visualBaseScale.z);
        if (!dead)
        {
            float sway = dizzyTimer > 0f && stunTimer <= 0f ? Mathf.Sin(Time.time * 8f) * dizzySway : 0f;
            visual.localRotation = Quaternion.Euler(0f, 0f, sway);
        }
    }

    // Animation an einer bestimmten Stelle zeigen (0 = erstes Bild, 1 = letztes Bild)
    bool PlayFrame(string state, float t)
    {
        if (animator == null) return false;
        int hash = Animator.StringToHash(state);
        if (!animator.HasState(0, hash)) return false;
        animator.Play(hash, 0, Mathf.Clamp(t, 0f, 0.999f));
        animator.Update(0f);
        currentAnim = state;
        return true;
    }

    // Animation normal abspielen; fehlt sie, wird ein passender Ersatz genommen
    void PlayAnim(string state)
    {
        if (animator == null || state == currentAnim) return;
        if (!animator.HasState(0, Animator.StringToHash(state)))
        {
            if (state == "Stunned")
                state = animator.HasState(0, Animator.StringToHash("Hurt")) ? "Hurt" : "Idle";
            else if (state == "Hurt" || state == "Walk" || state == "Hop") state = "Idle";
            if (!animator.HasState(0, Animator.StringToHash(state))) return;
            if (state == currentAnim) return;
        }
        animator.Play(state, 0, 0f);
        currentAnim = state;
    }

    // =====================================================================
    // Editor-Hilfen
    // =====================================================================

    // Im Editor: so herum, wie die Kröte gerade in der Szene aussieht (im Spiel: Blickrichtung)
    int GizmoFacing()
    {
        if (Application.isPlaying) return facing;
        return visual && visual.localScale.x < 0f ? -1 : 1;
    }

    // Im Scene-Fenster anzeigen: Boden-Check, Maul und Zungenwinkel, Sterne, Laufbereich
    void OnDrawGizmosSelected()
    {
        if (groundCheck)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
        }

        int f = GizmoFacing();
        if (tongueEnabled)
        {
            Vector2 m = (Vector2)transform.position + new Vector2(mouthOffset.x * f, mouthOffset.y);
            Gizmos.color = new Color(1f, 0.4f, 0.6f);
            Gizmos.DrawWireSphere(m, 0.05f);
            foreach (float a in new[] { tongueMaxUpAngle, 0f, -tongueMaxDownAngle })
            {
                float r = a * Mathf.Deg2Rad;
                Gizmos.DrawLine(m, m + new Vector2(Mathf.Cos(r) * f, Mathf.Sin(r)) * tongueRange);
            }
        }

        Gizmos.color = new Color(1f, 0.85f, 0f);
        Vector3 starPos = transform.position + new Vector3(stunEffectOffset.x * f, stunEffectOffset.y, 0f);
        Gizmos.DrawWireCube(starPos, new Vector3(0.7f, 0.2f, 0f));

        float sx = Application.isPlaying ? startX : transform.position.x;
        float y = transform.position.y;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(sx - patrolDistance, y, 0f), new Vector3(sx + patrolDistance, y, 0f));
        Gizmos.DrawLine(new Vector3(sx - patrolDistance, y - 0.2f, 0f), new Vector3(sx - patrolDistance, y + 0.2f, 0f));
        Gizmos.DrawLine(new Vector3(sx + patrolDistance, y - 0.2f, 0f), new Vector3(sx + patrolDistance, y + 0.2f, 0f));
    }
}