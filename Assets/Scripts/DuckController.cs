using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Ein Schlag der Combo (Pick, Pick, Kopfnuss). Alle Zeiten in Sekunden ab Beginn des Schlags.
[System.Serializable]
public class ComboHit
{
    [Tooltip("Name der Animation im Animator, z. B. Attack1.")]
    public string clip = "Attack1";
    [Tooltip("Gesamtdauer des Schlags. Die Bilder der Animation werden auf diese Zeit verteilt.")]
    public float duration = 0.25f;
    [Tooltip("Ab hier trifft der Schlag ...")]
    public float activeStart = 0.05f;
    [Tooltip("... bis hier.")]
    public float activeEnd = 0.14f;
    [Tooltip("Ab hier macht die Ente ihren Satz nach vorne (bis Active End).")]
    public float lungeStart = 0f;
    [Tooltip("Tempo des Satzes nach vorne.")]
    public float lungeSpeed = 5f;
    public int damage = 1;
    [Tooltip("Wie weit Gegner wegfliegen (1 = normal).")]
    public float knockback = 1f;
    [Tooltip("Einfrieren beim Treffer (Sekunden).")]
    public float hitStop = 0.05f;
    [Tooltip("Bildschirmwackeln beim Treffer.")]
    public float shake = 0.1f;

    public ComboHit() { }

    // Schlag mit allen Werten auf einmal anlegen (für die Standard-Combo)
    public ComboHit(string clip, float duration, float activeStart, float activeEnd, float lungeStart,
                    float lungeSpeed, int damage, float knockback, float hitStop, float shake)
    {
        this.clip = clip; this.duration = duration; this.activeStart = activeStart; this.activeEnd = activeEnd;
        this.lungeStart = lungeStart; this.lungeSpeed = lungeSpeed; this.damage = damage;
        this.knockback = knockback; this.hitStop = hitStop; this.shake = shake;
    }
}

// Steuerung der Ente: Laufen, Springen, Doppelsprung mit Salto, Dash, Sturzflug,
// Combo-Angriff, Schwimmen, Hoch-/Runterschauen, Treffer und Sounds.
[RequireComponent(typeof(Rigidbody2D))]
public class DuckController : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Laufen")]
    public float moveSpeed = 7f;
    public float acceleration = 70f;
    public float deceleration = 90f;
    [Range(0f, 1f), Tooltip("Wie gut man in der Luft lenken kann.")]
    public float airControl = 0.75f;

    [Header("Springen")]
    public float jumpForce = 14f;
    [Tooltip("Kurz nach dem Verlassen einer Kante darf man noch springen.")]
    public float coyoteTime = 0.1f;
    [Tooltip("Sprung wird gemerkt, wenn man kurz vor dem Landen drückt.")]
    public float jumpBuffer = 0.12f;
    [Tooltip("So lange drückt sich die Ente vor dem Absprung in den Boden (0 = sofort springen).")]
    public float jumpWindup = 0.06f;
    public float fallGravityMultiplier = 1.8f;
    [Tooltip("Taste früh loslassen = kleiner Sprung.")]
    public float lowJumpMultiplier = 2.5f;
    public float maxFallSpeed = 20f;
    [Tooltip("Ab dieser Aufprallgeschwindigkeit wird die Ente beim Landen voll platt gedrückt. Langsamere Landungen = weniger Squash.")]
    public float fullLandSquashSpeed = 15f;

    [Header("Doppelsprung")]
    [Tooltip("Wie oft man in der Luft noch springen darf.")]
    public int extraJumps = 1;
    public float doubleJumpForce = 12f;
    public GameObject doubleJumpEffect;
    [Tooltip("Salto beim Doppelsprung (Drehung per Code).")]
    public bool doubleJumpFlip = true;
    [Tooltip("So lange dauert der Salto in Sekunden.")]
    public float flipDuration = 0.35f;
    [Tooltip("Anzahl der Umdrehungen.")]
    public int flipSpins = 1;
    [Tooltip("Höhe der Körpermitte über den Füßen (Einheiten). Um diesen Punkt wird gedreht.")]
    public float flipCenterHeight = 0.45f;

    [Header("Dash (Shift / Controller RB)")]
    public float dashSpeed = 18f;
    public float dashDuration = 0.15f;
    [Tooltip("Wartezeit, bis man wieder dashen kann.")]
    public float dashCooldown = 0.35f;
    [Tooltip("Wie oft man pro Sprung in der Luft dashen darf.")]
    public int airDashes = 1;
    [Tooltip("Abstand zwischen den Nachbildern in Sekunden (0 = keine Nachbilder).")]
    public float ghostInterval = 0.03f;
    public float ghostLifetime = 0.2f;
    public Color ghostColor = new Color(1f, 1f, 1f, 0.5f);
    public GameObject dashEffect;
    [Tooltip("In der Luft in 8 Richtungen dashen (Richtung beim Drücken halten).")]
    public bool airDashAnyDirection = true;
    [Tooltip("Auch am Boden schräg nach oben / nach oben dashen.")]
    public bool groundDashUpwards = false;
    [Tooltip("Wie stark man während des Dashs lenken kann (Grad pro Sekunde). 0 = gar nicht.")]
    public float dashSteerSpeed = 360f;
    [Tooltip("Die Ente neigt sich in die Dash-Richtung.")]
    public bool rotateWithDash = true;

    [Header("Sturzflug (in der Luft: unten + Springen)")]
    [Tooltip("So lange bleibt die Ente vor dem Sturz kurz in der Luft stehen.")]
    public float downDashWindup = 0.08f;
    public float downDashSpeed = 28f;
    [Tooltip("In dieser Zeit laufen die Bilder von 'DownDash' (das Runterschießen) einmal durch.")]
    public float downDashAnimDuration = 0.12f;
    [Tooltip("An: 'DownDash' läuft bei langen Stürzen in Schleife. Aus: letztes Bild bleibt bis zum Aufprall.")]
    public bool downDashAnimLoop = false;
    [Tooltip("Schaden, wenn man im Sturz direkt auf einen Gegner trifft.")]
    public int downDashDamage = 2;
    [Tooltip("Trefferzone an den Füßen beim Sturzflug (Breite, Höhe). Klein = man muss den Gegner wirklich berühren.")]
    public Vector2 downDashHitSize = new Vector2(0.7f, 0.25f);
    [Tooltip("So lange ist ein Gegner betäubt, wenn man ihn mit dem Sturzflug direkt trifft.")]
    public float downDashStunTime = 1.5f;
    [Tooltip("So hoch prallt die Ente nach einem Sturzflug-Treffer auf einen Gegner zurück.")]
    public float pogoBounce = 13f;
    [Tooltip("So lange sind Gegner betäubt, die nur von der Schockwelle beim Aufprall getroffen werden (0 = gar nicht).")]
    public float stompStunTime = 0.6f;
    [Tooltip("Reichweite der Schockwelle beim Aufprall auf den Boden.")]
    public float stompRadius = 1.3f;
    public int stompDamage = 1;
    public GameObject stompEffect;
    [Tooltip("Bildschirmwackeln beim Aufprall: Stärke (Einheiten) und Dauer (Sekunden).")]
    public Vector2 stompShake = new Vector2(0.35f, 0.25f);
    [Tooltip("Bildschirmwackeln, wenn der Sturzflug direkt einen Gegner trifft.")]
    public Vector2 downDashHitShake = new Vector2(0.4f, 0.25f);
    [Tooltip("So lange bleibt die Ente nach dem Aufprall stehen und zeigt die Lande-Animation (0 = keine Pause).")]
    public float stompRecoverTime = 0.25f;
    [Tooltip("An: Sturzflug geht nur nach einem Doppelsprung.")]
    public bool downDashOnlyAfterDoubleJump = false;

    [Header("Boden-Check")]
    public Transform groundCheck;
    public Vector2 groundCheckSize = new Vector2(0.5f, 0.1f);
    public LayerMask groundLayer;

    [Header("Leben und Schaden")]
    [Tooltip("TEST: Die Ente verliert keine Herzen (Treffer, Rückstoß usw. passieren trotzdem).")]
    public bool immortal = false;
    public int maxHearts = 5;
    [Tooltip("So lange fliegt die Ente nach einem Treffer zurück und kann nicht gesteuert werden.")]
    public float hurtTime = 0.35f;
    [Tooltip("So lange ist die Ente nach einem Treffer unverwundbar.")]
    public float invincibleTime = 1f;
    [Tooltip("Rückstoß beim Treffer (X = weg vom Gegner, Y = nach oben).")]
    public Vector2 hurtKnockback = new Vector2(7f, 8f);
    [Tooltip("Wie stark sie nach einem Treffer am Boden abbremst. Größer = rutscht weniger weit.")]
    public float hurtGroundBrake = 30f;
    [Tooltip("Beim Dash kann man durch Gegner hindurch.")]
    public bool dashInvincible = true;
    [Tooltip("Steht die Ente auf einem Gegner, rutscht sie mit dieser Geschwindigkeit zur Seite runter (außer beim Sturzflug).")]
    public float slideOffEnemySpeed = 5f;
    [Range(0f, 1f), Tooltip("Stärke des weißen Blitzes beim Treffer (braucht das Material mit 'RageOfTheDuckling/SpriteFlash' am Visual). 0 = kein Blitz.")]
    public float hitFlashIntensity = 0.9f;
    [Tooltip("Wie oft es beim Treffer weiß aufblitzt.")]
    public int hitFlashCount = 2;
    [Tooltip("Dauer eines Blitzes.")]
    public float hitFlashPulse = 0.08f;
    [Tooltip("Danach: so oft kurz durchsichtig werden.")]
    public int hitBlinkCount = 2;
    [Tooltip("Dauer eines Durchsichtig-Blinkers.")]
    public float hitBlinkPulse = 0.12f;
    [Range(0f, 1f), Tooltip("So durchsichtig wird die Ente beim Blinken (0 = unsichtbar, 1 = gar nicht).")]
    public float blinkMinAlpha = 0.4f;
    [Tooltip("Nach dem Neustart (alle Herzen weg) blinkt die Ente so lange.")]
    public float respawnBlinkTime = 1.5f;

    [Header("Combo: Pick, Pick, Kopfnuss")]
    public ComboHit[] combo = new ComboHit[]
    {
        new ComboHit("Attack1", 0.25f, 0.05f, 0.14f, 0f,    5f, 1, 1f,   0.05f, 0.10f),
        new ComboHit("Attack2", 0.25f, 0.05f, 0.14f, 0f,    5f, 1, 1f,   0.05f, 0.10f),
        new ComboHit("Attack3", 0.50f, 0.24f, 0.34f, 0.20f, 9f, 2, 1.8f, 0.12f, 0.30f),
    };
    [Tooltip("So lange nach einem Schlag darf man noch drücken, um die Combo fortzusetzen.")]
    public float comboWindow = 0.3f;
    [Tooltip("Pause nach dem letzten Schlag der Combo, bevor man wieder angreifen kann.")]
    public float finisherCooldown = 0.2f;
    [Tooltip("Während eines Schlags verletzen Gegner VOR der Ente sie nicht durch Berührung.")]
    public bool attackProtectsFront = true;
    [Tooltip("Der Satz nach vorne beim Schlagen kommt nur, wenn ein Gegner in der Nähe vor der Ente ist.")]
    public bool lungeOnlyNearEnemy = true;
    [Tooltip("So weit vor der Ente wird nach einem Gegner gesucht.")]
    public float lungeSearchDistance = 1.5f;
    [Tooltip("Rückstoß für die Ente selbst, wenn ein Schlag trifft (0 = keiner).")]
    public float hitRecoil = 3f;
    public float hitRecoilTime = 0.1f;
    [Tooltip("Mitte der Trefferzone vor dem Schnabel.")]
    public Transform attackPoint;
    [Tooltip("Größe der Trefferzone.")]
    public Vector2 attackSize = new Vector2(0.9f, 0.6f);
    public LayerMask enemyLayer;
    public GameObject hitEffect;

    [Header("Grafik")]
    [Tooltip("Kind-Objekt mit SpriteRenderer und Animator. Sprite-Pivot unten!")]
    public Transform visual;
    public Animator animator;
    public ParticleSystem jumpDust;
    public ParticleSystem landDust;
    [Tooltip("So lange dauert das Vorwärtsabspielen der Sprungbilder nach dem Absprung.")]
    public float jumpAnimDuration = 0.15f;
    [Tooltip("So lange dauert das Rückwärtsabspielen am höchsten Punkt.")]
    public float fallAnimDuration = 0.12f;
    [Tooltip("Ab dieser Steiggeschwindigkeit beginnt schon das Rückwärtsabspielen (kurz vor dem höchsten Punkt). 0 = genau am höchsten Punkt.")]
    public float reverseBeforeApex = 3f;

    [Header("Hoch/Runter schauen (im Stehen W/S halten)")]
    [Tooltip("So lange muss man W oder S im Stehen halten, bis die Ente schaut.")]
    public float lookDelay = 0.35f;
    [Tooltip("Dauer der Animationen 'LookUp' / 'LookDown'. Danach bleibt das letzte Bild stehen.")]
    public float lookAnimDuration = 0.2f;
    [Tooltip("Auch in der Luft (z. B. beim Hochschleudern) mit S nach unten schauen.")]
    public bool lookDownInAir = true;
    [Tooltip("So lange muss man S in der Luft halten, bis die Kamera runterfährt.")]
    public float lookDownAirDelay = 0.12f;

    [Header("Schwimmen")]
    [Tooltip("So schnell schwimmt die Ente.")]
    public float swimSpeed = 3f;
    [Tooltip("Wie schnell sie im Wasser losschwimmt (und wendet).")]
    public float swimAcceleration = 12f;
    [Tooltip("Wie schnell sie ohne Eingabe abbremst. Klein = treibt länger nach.")]
    public float swimDeceleration = 4f;
    [Tooltip("Ist sie schneller als das Schwimmtempo (z. B. vom Rennen reingesprungen), bremst sie so stark auf Schwimmtempo runter.")]
    public float overSpeedBrake = 25f;
    [Tooltip("Rückstoß, wenn sie im Wasser getroffen wird (X = zur Seite, Y = kleiner Hopser).")]
    public Vector2 waterHurtKnockback = new Vector2(3f, 1.5f);
    [Tooltip("Wie stark sie nach einem Treffer im Wasser abbremst. Größer = treibt weniger weit.")]
    public float waterHurtBrake = 8f;
    [Tooltip("So tief liegt die Ente im Wasser (Füße unter der Oberfläche, Einheiten).")]
    public float floatDepth = 0.35f;
    [Tooltip("Wie stark das Wasser die Ente nach oben drückt.")]
    public float buoyancy = 45f;
    [Tooltip("Wie schnell das Auf-und-ab-Wippen aufhört (klein = wippt länger).")]
    public float waterDrag = 7f;
    [Tooltip("Sprungkraft aus dem Wasser heraus.")]
    public float swimJumpForce = 13f;
    [Tooltip("Optional: Partikel (Kind-Objekt der Ente), die beim Schwimmen hinter ihr an der Oberfläche entstehen.")]
    public ParticleSystem swimTrail;
    [Tooltip("Abstand der Schwimm-Partikel hinter der Ente (X) und zur Wasseroberfläche (Y, negativ = tiefer).")]
    public Vector2 swimTrailOffset = new Vector2(-0.3f, -0.05f);
    [Tooltip("Ab dieser Geschwindigkeit entstehen Schwimm-Partikel.")]
    public float swimTrailMinSpeed = 0.5f;
    [Tooltip("Order in Layer der Ente beim Schwimmen (muss KLEINER sein als das vordere Wasser, damit sie halb drin steckt). Sonst gilt die Order in Layer vom Visual.")]
    public int swimOrderInLayer = 12;
    [Tooltip("Im Wasser angreifen erlaubt.")]
    public bool attackInWater = false;

    [Header("Sounds")]
    [Tooltip("Ein Sound pro Combo-Schlag (1, 2, 3).")]
    public Sfx[] comboSounds = new Sfx[3];
    public Sfx jumpSound;
    [Tooltip("Leer = Jump Sound etwas höher.")]
    public Sfx doubleJumpSound;
    public Sfx landSound;
    public Sfx footstepSound;
    [Tooltip("Stellen in der Run-Animation (0 = Anfang, 0.5 = Mitte), an denen ein Fuß aufsetzt.")]
    public float[] footstepPoints = new float[] { 0f, 0.5f };
    public Sfx dashSound;
    [Tooltip("Beim Start des Sturzflugs.")]
    public Sfx downDashSound;
    [Tooltip("Beim Aufprall des Sturzflugs.")]
    public Sfx stompSound;
    public Sfx hurtSound;
    [Tooltip("Ins Wasser fallen bzw. springen.")]
    public Sfx splashSound;
    [Tooltip("Langsam ins Wasser gehen (ohne Sprung), z. B. von einer Kante oder mit einer sinkenden Seerose.")]
    public Sfx waterEnterSound;
    [Tooltip("So weit über der Wasseroberfläche kommt der sanfte Reingeh-Sound schon (Einheiten). Größer = früher.")]
    public float waterEnterEarly = 0.12f;
    [Tooltip("Aus dem Wasser springen (kommt, wenn die Füße die Oberfläche verlassen).")]
    public Sfx waterJumpSound;
    [Tooltip("So viel früher kommt der Platsch beim Reinfallen (Sekunden). Größer = früher.")]
    public float splashLeadTime = 0.05f;
    [Tooltip("So viel früher kommt der Spritzer beim Rausspringen (Sekunden). Größer = früher.")]
    public float waterJumpLeadTime = 0.1f;
    [Tooltip("Schwimm-Plätschern, im Takt der Schwimm-Animation.")]
    public Sfx swimSound;
    [Tooltip("Stellen in der Schwimm-Animation (0 = Anfang, 0.5 = Mitte), an denen geplätschert wird.")]
    public float[] swimSoundPoints = new float[] { 0f };
    [Tooltip("Nur bei jedem soundsovielten Durchlauf plätschern (1 = jedes Mal, 3 = jedes dritte Mal).")]
    public int swimSoundEveryCycles = 2;

    // =====================================================================
    // Für andere Skripte (Kamera, Seerosen, Kröte, Herzleiste ...)
    // =====================================================================

    public int Facing => facing;
    public int LookDirection => lookDir;          // 1 = hoch, -1 = runter, 0 = normal
    public bool IsGrounded => grounded || swimming;
    public bool IsSwimming => swimming;
    public bool IsDashing => Dashing;
    public bool IsDownDashing => downDashing;
    public int Hearts => hearts;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // Physik und Eingabe
    Rigidbody2D rb;
    Collider2D bodyCollider;
    float baseGravity;
    float moveInput, verticalInput;
    bool downHeld, jumpHeld, attackPressed, dashPressed;
    int facing = 1;

    // Boden und Springen
    bool grounded, wasGrounded;
    float coyoteTimer, jumpBufferTimer, windupTimer, lastFallSpeed;
    bool windingUp, straightJump, bounceLaunch;
    int airJumpsLeft;
    bool usedDoubleJump;
    float flipTimer = -1f;

    // Dash
    float dashTimer = -1f, dashCooldownTimer, ghostTimer;
    int airDashesLeft;
    Vector2 dashVector = Vector2.right;

    // Sturzflug
    bool canDownDash = true, downDashing;
    float downDashWindupTimer, downDashAnimTimer, stompRecoverTimer;
    readonly HashSet<Collider2D> hitThisDash = new HashSet<Collider2D>();

    // Angriff
    float attackTimer = -1f, cooldownTimer, comboTimer, recoilTimer;
    int comboIndex = -1;
    bool attackQueued, lungeBlocked, lungeEnabled = true;
    Vector3 attackOffset;
    readonly HashSet<Collider2D> hitThisAttack = new HashSet<Collider2D>();

    // Leben und Gegner
    int hearts;
    float hurtTimer, invincibleTimer;
    Vector3 spawnPosition;
    bool enemyCollisionOff = true; // beim Start einmal auf "zusammenstoßen" stellen
    readonly Collider2D[] touchBuffer = new Collider2D[8];
    readonly ContactPoint2D[] contactBuffer = new ContactPoint2D[8];

    // Schauen
    int lookDir;
    float lookHoldTimer, lookAnimTimer;

    // Schwimmen und Wasser-Sounds
    WaterZone currentWater;
    bool swimming;
    float swimJumpGrace;
    float lastSplashTime = -10f;
    bool feetWereAboveWater = true;
    float lastAnimTime = -1f;
    int animCycle;
    readonly List<AudioSource> swimSources = new List<AudioSource>();

    // Grafik
    SpriteRenderer visualRenderer;
    Vector3 visualBasePos, visualBaseScale = Vector3.one;
    Vector2 squash = Vector2.one;
    Color visualColor = Color.white;
    int normalOrderInLayer;
    string currentAnim;
    float airAnimProgress, doubleJumpAnimTimer;
    float hitFxTimer = -1f, respawnBlinkTimer;
    MaterialPropertyBlock flashBlock;
    static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    bool Attacking => attackTimer >= 0f;
    bool Dashing => dashTimer >= 0f;
    ComboHit CurrentHit => (combo != null && comboIndex >= 0 && comboIndex < combo.Length) ? combo[comboIndex] : null;

    // =====================================================================
    // Unity
    // =====================================================================

    // Komponenten holen, Startwerte merken, Reibung ausschalten
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        baseGravity = rb.gravityScale;
        bodyCollider = GetComponent<Collider2D>();
        hearts = maxHearts;
        spawnPosition = transform.position;

        if (visual)
        {
            visualBaseScale = visual.localScale;
            visualBasePos = visual.localPosition;
            visualRenderer = visual.GetComponent<SpriteRenderer>();
        }
        if (visualRenderer)
        {
            visualColor = visualRenderer.color;
            normalOrderInLayer = visualRenderer.sortingOrder;
        }
        if (attackPoint) attackOffset = attackPoint.localPosition;

        // keine Reibung: sonst bremst eine Wand den Sprung, wenn man dagegen läuft
        if (bodyCollider)
        {
            var mat = new PhysicsMaterial2D("DuckNoFriction") { friction = 0f, bounciness = 0f };
#if UNITY_2023_1_OR_NEWER
            mat.frictionCombine = PhysicsMaterialCombine2D.Minimum;
            mat.bounceCombine = PhysicsMaterialCombine2D.Minimum;
#endif
            bodyCollider.sharedMaterial = mat;
        }
    }

    // Jedes Frame: Eingabe, Zustände, Aktionen, Grafik
    void Update()
    {
        ReadInput();
        CheckGround();
        TickTimers();
        UpdateSwim();
        UpdateSortingAndTrail();
        UpdateStepSounds();
        UpdateEnemyCollision();
        CheckContactDamage();
        HandleDash();
        HandleJump();
        HandleAttack();
        HandleLook();
        UpdateVisual();
        UpdateAnimation();
    }

    // Nachbilder erst hier erzeugen: dann hat der Animator schon das aktuelle Dash-Bild gesetzt
    void LateUpdate()
    {
        if (!Dashing || ghostInterval <= 0f) return;
        ghostTimer -= Time.deltaTime;
        if (ghostTimer <= 0f)
        {
            SpawnGhost();
            ghostTimer = ghostInterval;
        }
    }

    // Physik: je nach Zustand schwimmen, dashen, stürzen, Rückstoß oder normal laufen
    void FixedUpdate()
    {
        if (swimming)
        {
            SwimPhysics();
            return;
        }
        if (Dashing)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = dashVector * dashSpeed;
            return;
        }
        if (downDashing)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = downDashWindupTimer > 0f ? Vector2.zero : new Vector2(0f, -downDashSpeed);
            return;
        }
        if (hurtTimer > 0f)
        {
            // Rückstoß nicht durch Laufen überschreiben, aber am Boden abbremsen
            if (grounded)
                rb.linearVelocity = new Vector2(Mathf.MoveTowards(rb.linearVelocity.x, 0f, hurtGroundBrake * Time.fixedDeltaTime), rb.linearVelocity.y);
            ApplyGravity();
            return;
        }
        Move();
        SlideOffEnemies();
        ApplyGravity();
    }

    // Beim Beenden die Kollision zwischen Ente und Gegnern wieder normal stellen
    void OnDisable()
    {
        for (int layer = 0; layer < 32; layer++)
            if ((enemyLayer.value & (1 << layer)) != 0)
                Physics2D.IgnoreLayerCollision(gameObject.layer, layer, false);
    }

    // =====================================================================
    // Eingabe
    // =====================================================================

    // Tastatur, Maus und Controller abfragen
    void ReadInput()
    {
        var kb = Keyboard.current;
        var gp = Gamepad.current;
        var mouse = Mouse.current;

        float x = 0f;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) x += 1f;
        }
        if (gp != null)
        {
            float stick = gp.leftStick.x.ReadValue();
            if (Mathf.Abs(stick) > 0.2f) x = stick;
            if (gp.dpad.left.isPressed) x = -1f;
            if (gp.dpad.right.isPressed) x = 1f;
        }
        moveInput = Mathf.Clamp(x, -1f, 1f);

        float y = 0f;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) y -= 1f;
        }
        if (gp != null)
        {
            float sy = gp.leftStick.y.ReadValue();
            if (Mathf.Abs(sy) > 0.4f) y = Mathf.Sign(sy);
            if (gp.dpad.up.isPressed) y = 1f;
            if (gp.dpad.down.isPressed) y = -1f;
        }
        verticalInput = y;
        downHeld = y < -0.5f;

        bool jumpPressed = (kb != null && kb.spaceKey.wasPressedThisFrame) || (gp != null && gp.buttonSouth.wasPressedThisFrame);
        jumpHeld = (kb != null && kb.spaceKey.isPressed) || (gp != null && gp.buttonSouth.isPressed);
        if (jumpPressed) jumpBufferTimer = jumpBuffer;

        dashPressed = (kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame))
                      || (gp != null && gp.rightShoulder.wasPressedThisFrame);

        attackPressed = (kb != null && kb.jKey.wasPressedThisFrame)
                        || (mouse != null && mouse.leftButton.wasPressedThisFrame)
                        || (gp != null && gp.buttonWest.wasPressedThisFrame);

        if (swimming)
        {
            dashPressed = false;
            if (!attackInWater) attackPressed = false;
        }

        if (!Attacking && !Dashing && hurtTimer <= 0f)
        {
            if (moveInput > 0.1f) facing = 1;
            else if (moveInput < -0.1f) facing = -1;
        }
    }

    // =====================================================================
    // Boden und Timer
    // =====================================================================

    // Prüfen, ob die Ente steht; beim Aufsetzen Sprünge und Dashes wieder freigeben
    void CheckGround()
    {
        if (!grounded) lastFallSpeed = Mathf.Max(0f, -rb.linearVelocity.y);
        Collider2D groundCol = groundCheck != null
            ? Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, groundLayer) : null;

        // bewegt sich der Untergrund selbst (z. B. Seerose), seine Bewegung herausrechnen
        float groundVy = groundCol && groundCol.attachedRigidbody ? groundCol.attachedRigidbody.linearVelocity.y : 0f;
        bool standing = groundCol != null && rb.linearVelocity.y - groundVy <= 0.15f;

        if (standing && !wasGrounded) OnLand();
        if (!standing && wasGrounded && rb.linearVelocity.y <= 0.1f) { airAnimProgress = 1f; straightJump = false; }
        if (standing)
        {
            coyoteTimer = coyoteTime;
            airJumpsLeft = extraJumps;
            usedDoubleJump = false;
            canDownDash = true;
            airDashesLeft = airDashes;
        }
        grounded = standing;
        wasGrounded = grounded;
    }

    // Beim Landen: Sturzflug-Aufprall oder normales Aufsetzen mit Squash, Staub und Sound
    void OnLand()
    {
        flipTimer = -1f;
        if (downDashing) { Stomp(); return; }
        float k = fullLandSquashSpeed > 0f ? Mathf.Clamp01(lastFallSpeed / fullLandSquashSpeed) : 1f;
        squash = Vector2.Lerp(Vector2.one, new Vector2(1.3f, 0.7f), k);
        if (landDust && k > 0.4f) landDust.Play();
        if (k > 0.25f) SoundFX.Play(landSound);
    }

    // Alle Zeitzähler herunterzählen
    void TickTimers()
    {
        float dt = Time.deltaTime;
        jumpBufferTimer -= dt;
        coyoteTimer -= dt;
        cooldownTimer -= dt;
        doubleJumpAnimTimer -= dt;
        stompRecoverTimer -= dt;
        dashCooldownTimer -= dt;
        hurtTimer -= dt;
        recoilTimer -= dt;
        invincibleTimer -= dt;
        if (swimJumpGrace > 0f) swimJumpGrace -= dt;

        if (!Attacking && comboTimer > 0f)
        {
            comboTimer -= dt;
            if (comboTimer <= 0f) comboIndex = -1; // zu lange gewartet: Combo beginnt von vorn
        }
        if (flipTimer >= 0f)
        {
            flipTimer += dt;
            if (flipTimer >= flipDuration) flipTimer = -1f;
        }
    }

    // =====================================================================
    // Laufen und Springen
    // =====================================================================

    // Waagerecht laufen, inklusive Satz nach vorne beim Schlagen und Rückstoß nach Treffern
    void Move()
    {
        float target = stompRecoverTimer > 0f ? 0f : moveInput * moveSpeed;

        var hit = CurrentHit;
        if (recoilTimer > 0f)
            target = -facing * hitRecoil;                                   // nach einem Treffer etwas zurück
        else if (hit != null && Attacking && attackTimer >= hit.lungeStart && attackTimer < hit.activeEnd)
            target = (!lungeBlocked && lungeEnabled) ? facing * hit.lungeSpeed : 0f; // Satz nach vorne
        else if (Attacking && grounded)
            target *= 0.3f;                                                 // beim Schlagen langsamer

        float accel = Mathf.Abs(target) > 0.01f ? acceleration : deceleration;
        if (!grounded) accel *= airControl;

        float vx = Mathf.MoveTowards(rb.linearVelocity.x, target, accel * Time.fixedDeltaTime);
        rb.linearVelocity = new Vector2(vx, rb.linearVelocity.y);
    }

    // Schwerkraft anpassen: schneller fallen, kleiner Sprung beim Loslassen, Höchstfallgeschwindigkeit
    void ApplyGravity()
    {
        float vy = rb.linearVelocity.y;
        if (vy <= 0f) bounceLaunch = false;
        if (vy < 0f) rb.gravityScale = baseGravity * fallGravityMultiplier;
        else if (vy > 0f && !jumpHeld && !bounceLaunch) rb.gravityScale = baseGravity * lowJumpMultiplier;
        else rb.gravityScale = baseGravity;

        if (vy < -maxFallSpeed)
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, -maxFallSpeed);
    }

    // Sprung, Doppelsprung und Start des Sturzflugs
    void HandleJump()
    {
        if (hurtTimer > 0f) return;

        // Ausholen: kurz in den Boden drücken, dann abspringen
        if (windingUp)
        {
            windupTimer -= Time.deltaTime;
            squash = new Vector2(1.25f, 0.75f);
            if (windupTimer <= 0f || !grounded) DoJump(jumpForce);
            return;
        }

        if (downDashing)
        {
            UpdateDownDash();
            return;
        }

        if (stompRecoverTimer > 0f || jumpBufferTimer <= 0f) return;

        // Aus dem Dash heraus springen: sofort, ohne Ausholen
        if (Dashing)
        {
            if (coyoteTimer <= 0f) return;
            EndDash();
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            straightJump = false;
            DoJump(jumpForce);
            return;
        }

        // Normaler Sprung vom Boden (oder kurz nach einer Kante)
        if (coyoteTimer > 0f)
        {
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            straightJump = Mathf.Abs(moveInput) < 0.1f;
            if (grounded && jumpWindup > 0f)
            {
                CancelAttack();
                windingUp = true;
                windupTimer = jumpWindup;
            }
            else DoJump(jumpForce);
            return;
        }

        if (grounded) return;

        // In der Luft: unten + Springen = Sturzflug
        bool downDashAllowed = canDownDash && (!downDashOnlyAfterDoubleJump || usedDoubleJump);
        if (downHeld && downDashAllowed)
        {
            jumpBufferTimer = 0f;
            StartDownDash();
            return;
        }

        // In der Luft: Springen = Doppelsprung
        if (!downHeld && airJumpsLeft > 0)
        {
            jumpBufferTimer = 0f;
            airJumpsLeft--;
            usedDoubleJump = true;
            straightJump = Mathf.Abs(moveInput) < 0.1f;
            DoJump(doubleJumpForce, false);
            if (doubleJumpSound != null && doubleJumpSound.HasClip) SoundFX.Play(doubleJumpSound);
            else SoundFX.Play(jumpSound, 1.2f);
            doubleJumpAnimTimer = 0.3f;
            currentAnim = null;
            if (doubleJumpFlip) flipTimer = 0f;
            if (doubleJumpEffect)
                Instantiate(doubleJumpEffect, groundCheck ? groundCheck.position : transform.position, Quaternion.identity);
        }
        // sonst bleibt der Druck gemerkt (Jump Buffer) und zählt beim Landen
    }

    // Absprung mit einer bestimmten Kraft ausführen
    void DoJump(float force, bool playSound = true)
    {
        if (playSound) SoundFX.Play(jumpSound);
        CancelAttack();
        windingUp = false;
        grounded = false;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, force);
        airAnimProgress = 0f;
        squash = new Vector2(0.7f, 1.3f);
        if (jumpDust) jumpDust.Play();
    }

    // Von außen (z. B. Sprungblatt): Ente hochschleudern, in der Luft ist danach alles wieder frei
    public void Bounce(float force)
    {
        CancelAttack();
        windingUp = false;
        downDashing = false;
        stompRecoverTimer = 0f;
        dashTimer = -1f;
        flipTimer = -1f;
        lookDir = 0;
        rb.gravityScale = baseGravity;
        grounded = false;
        coyoteTimer = 0f;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, force);
        bounceLaunch = true;
        airJumpsLeft = extraJumps;
        usedDoubleJump = false;
        canDownDash = true;
        airDashesLeft = airDashes;
        straightJump = Mathf.Abs(moveInput) < 0.1f;
        airAnimProgress = 0f;
        squash = new Vector2(0.7f, 1.35f);
        currentAnim = null;
        if (jumpDust) jumpDust.Play();
    }

    // =====================================================================
    // Dash
    // =====================================================================

    // Dash starten, während des Dashs lenken und beenden
    void HandleDash()
    {
        if (Dashing)
        {
            dashTimer += Time.deltaTime;
            squash = Vector2.Lerp(squash, new Vector2(1.3f, 0.8f), Time.deltaTime * 20f);

            Vector2 wish = DashInputDirection(!grounded || groundDashUpwards);
            if (dashSteerSpeed > 0f && wish != Vector2.zero)
            {
                dashVector = Vector3.RotateTowards(dashVector, wish, dashSteerSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
                dashVector.Normalize();
                if (Mathf.Abs(dashVector.x) > 0.1f) facing = dashVector.x > 0f ? 1 : -1;
            }
            if (dashTimer >= dashDuration) EndDash();
            return;
        }

        if (!dashPressed || dashCooldownTimer > 0f || hurtTimer > 0f) return;
        if (downDashing || stompRecoverTimer > 0f) return;
        if (!grounded && airDashesLeft <= 0) return;

        bool inAir = !grounded;
        if (inAir) airDashesLeft--;
        if (Mathf.Abs(moveInput) > 0.1f) facing = moveInput > 0f ? 1 : -1;

        Vector2 dir = Vector2.zero;
        if ((inAir && airDashAnyDirection) || (!inAir && groundDashUpwards))
            dir = DashInputDirection(true);
        if (!inAir && dir.y < 0f) dir = Vector2.zero; // am Boden nicht nach unten
        dashVector = dir != Vector2.zero ? dir : new Vector2(facing, 0f);

        dashTimer = 0f;
        ghostTimer = 0f;
        windingUp = false;
        flipTimer = -1f;
        CancelAttack();
        SoundFX.Play(dashSound);
        squash = new Vector2(1.4f, 0.7f);
        currentAnim = null;
        CameraFollow.Shake(0.05f, 0.08f);
        if (dashEffect)
            Instantiate(dashEffect, transform.position + Vector3.up * 0.4f,
                Quaternion.Euler(0f, 0f, Mathf.Atan2(dashVector.y, dashVector.x) * Mathf.Rad2Deg));
    }

    // Dash beenden und etwas Schwung behalten
    void EndDash()
    {
        dashTimer = -1f;
        dashCooldownTimer = dashCooldown;
        rb.linearVelocity = new Vector2(dashVector.x * moveSpeed, dashVector.y * dashSpeed * 0.35f);
    }

    // Gedrückte Richtung als Vektor (8 Richtungen). allowVertical = false: nur links/rechts
    Vector2 DashInputDirection(bool allowVertical)
    {
        float x = Mathf.Abs(moveInput) > 0.3f ? Mathf.Sign(moveInput) : 0f;
        float y = allowVertical ? verticalInput : 0f;
        Vector2 d = new Vector2(x, y);
        return d == Vector2.zero ? Vector2.zero : d.normalized;
    }

    // Ein verblassendes Nachbild der Ente erzeugen
    void SpawnGhost()
    {
        if (!visualRenderer || !visualRenderer.sprite) return;
        var go = new GameObject("DashGhost");
        go.transform.SetPositionAndRotation(visual.position, visual.rotation);
        go.transform.localScale = visual.lossyScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = visualRenderer.sprite;
        sr.sortingLayerID = visualRenderer.sortingLayerID;
        sr.sortingOrder = visualRenderer.sortingOrder - 1;
        sr.color = ghostColor;
        go.AddComponent<DashGhost>().lifetime = ghostLifetime;
    }

    // =====================================================================
    // Sturzflug
    // =====================================================================

    // Sturzflug beginnen (kurz in der Luft stehen, dann runterschießen)
    void StartDownDash()
    {
        SoundFX.Play(downDashSound);
        flipTimer = -1f;
        downDashing = true;
        canDownDash = false;
        downDashWindupTimer = downDashWindup;
        downDashAnimTimer = 0f;
        hitThisDash.Clear();
        CancelAttack();
        squash = new Vector2(1.3f, 0.8f);
        currentAnim = null;
    }

    // Während des Sturzflugs: Gegner unter den Füßen treffen, betäuben und wieder hochprallen
    void UpdateDownDash()
    {
        if (downDashWindupTimer > 0f)
        {
            downDashWindupTimer -= Time.deltaTime;
            if (downDashWindupTimer <= 0f) squash = new Vector2(0.65f, 1.45f); // los geht's
            return;
        }

        squash = Vector2.Lerp(squash, new Vector2(0.75f, 1.3f), Time.deltaTime * 20f);

        Vector2 feet = groundCheck ? (Vector2)groundCheck.position : (Vector2)transform.position;
        Vector2 point = feet + new Vector2(0f, -downDashHitSize.y * 0.5f);
        bool hitSomething = false;
        float landY = float.MinValue;
        foreach (var col in Physics2D.OverlapBoxAll(point, downDashHitSize, 0f, enemyLayer))
        {
            if (!hitThisDash.Add(col)) continue;
            var target = col.GetComponentInParent<IHittable>();
            if (target == null) continue;
            hitSomething = true;
            landY = Mathf.Max(landY, col.bounds.max.y);
            bool killed = target.TakeHit(downDashDamage, Vector2.down, 1.5f);
            if (!killed) col.GetComponentInParent<IStunnable>()?.Stun(downDashStunTime);
            if (hitEffect) Instantiate(hitEffect, col.ClosestPoint(point), Quaternion.identity);
            GameFeel.HitStop(killed ? 0.13f : 0.08f);
            CameraFollow.Shake(downDashHitShake.x, downDashHitShake.y);
        }

        if (hitSomething)
        {
            // genau auf dem Rücken des Gegners aufsetzen, damit man den Aufprall sieht
            float feetOffset = feet.y - transform.position.y;
            Vector2 p = rb.position;
            p.y = landY - feetOffset;
            rb.position = p;
            transform.position = new Vector3(p.x, p.y, transform.position.z);
            squash = new Vector2(1.4f, 0.65f);

            downDashing = false;
            rb.linearVelocity = new Vector2(0f, pogoBounce);
            airJumpsLeft = extraJumps; // Belohnung: Doppelsprung wieder frei
            canDownDash = true;
        }
    }

    // Aufprall des Sturzflugs auf dem Boden: Schockwelle trifft und betäubt Gegner in der Nähe
    void Stomp()
    {
        SoundFX.Play(stompSound);
        downDashing = false;
        stompRecoverTimer = stompRecoverTime;
        currentAnim = null;
        squash = new Vector2(1.6f, 0.5f);
        CameraFollow.Shake(stompShake.x, stompShake.y);
        if (landDust) landDust.Play();

        Vector2 feet = groundCheck ? (Vector2)groundCheck.position : (Vector2)transform.position;
        if (stompEffect) Instantiate(stompEffect, feet, Quaternion.identity);

        bool hitSomething = false;
        foreach (var col in Physics2D.OverlapCircleAll(feet, stompRadius, enemyLayer))
        {
            var target = col.GetComponentInParent<IHittable>();
            if (target == null) continue;
            hitSomething = true;
            float side = col.transform.position.x >= transform.position.x ? 1f : -1f;
            bool killed = target.TakeHit(stompDamage, new Vector2(side, 0.6f), 1.3f);
            if (!killed && stompStunTime > 0f) col.GetComponentInParent<IStunnable>()?.Stun(stompStunTime);
        }
        if (hitSomething) GameFeel.HitStop(0.06f);
    }

    // =====================================================================
    // Combo-Angriff
    // =====================================================================

    // Angriff starten, Combo fortsetzen und Trefferzeit prüfen
    void HandleAttack()
    {
        if (attackPoint)
            attackPoint.localPosition = new Vector3(Mathf.Abs(attackOffset.x) * facing, attackOffset.y, attackOffset.z);

        // während eines Schlags gedrückt: nächsten Schlag merken (Combo flüssig)
        if (attackPressed && Attacking) attackQueued = true;

        if (attackPressed && !Attacking && !Dashing && !downDashing && hurtTimer <= 0f && stompRecoverTimer <= 0f && cooldownTimer <= 0f)
            StartAttack();

        var hit = CurrentHit;
        if (!Attacking || hit == null) return;

        attackTimer += Time.deltaTime;
        if (attackTimer >= hit.activeStart && attackTimer <= hit.activeEnd)
            CheckHits();

        if (attackTimer >= hit.duration)
        {
            attackTimer = -1f;
            if (comboIndex >= combo.Length - 1)
            {
                // Combo zu Ende: kurze Pause, dann beginnt sie von vorn
                comboIndex = -1;
                attackQueued = false;
                cooldownTimer = finisherCooldown;
            }
            else if (attackQueued)
            {
                attackQueued = false;
                StartAttack(); // direkt weiter mit dem nächsten Schlag
            }
            else
            {
                comboTimer = comboWindow; // man darf noch kurz nachdrücken
            }
        }
    }

    // Nächsten Schlag der Combo beginnen
    void StartAttack()
    {
        if (combo == null || combo.Length == 0) return;
        lungeBlocked = false;
        lungeEnabled = !lungeOnlyNearEnemy || EnemyInDirection(facing, lungeSearchDistance);
        attackTimer = 0f;
        flipTimer = -1f;
        attackQueued = false;
        comboIndex = (comboIndex + 1) % combo.Length;
        comboTimer = 0f;
        hitThisAttack.Clear();

        if (comboSounds != null && comboSounds.Length > 0)
            SoundFX.Play(comboSounds[Mathf.Min(comboIndex, comboSounds.Length - 1)]);

        bool finisher = comboIndex == combo.Length - 1;
        squash = finisher ? new Vector2(0.85f, 1.15f) : new Vector2(1.25f, 0.85f);
        currentAnim = null; // Animation neu starten, auch wenn sie schon lief
    }

    // Laufenden Angriff abbrechen, Combo beginnt von vorn
    void CancelAttack()
    {
        attackTimer = -1f;
        attackQueued = false;
        comboIndex = -1;
    }

    // Gegner in der Trefferzone treffen (jeder nur einmal pro Schlag)
    void CheckHits()
    {
        var hit = CurrentHit;
        if (attackPoint == null || hit == null) return;

        foreach (var col in Physics2D.OverlapBoxAll(attackPoint.position, attackSize, 0f, enemyLayer))
        {
            if (!hitThisAttack.Add(col)) continue;
            var target = col.GetComponentInParent<IHittable>();
            if (target == null) continue;

            bool killed = target.TakeHit(hit.damage, new Vector2(facing, 0.4f), hit.knockback);

            GameFeel.HitStop(killed ? Mathf.Max(0.13f, hit.hitStop) : hit.hitStop);
            CameraFollow.Shake(killed ? Mathf.Max(0.35f, hit.shake) : hit.shake, killed ? 0.25f : 0.12f + hit.shake * 0.3f);
            squash = new Vector2(1.35f, 0.75f);
            if (hitEffect) Instantiate(hitEffect, col.ClosestPoint(attackPoint.position), Quaternion.identity);

            lungeBlocked = true;
            if (grounded && hitRecoil > 0f) recoilTimer = hitRecoilTime;
        }
    }

    // Ist in Richtung dir (1 = rechts, -1 = links) ein Gegner näher als distance?
    bool EnemyInDirection(int dir, float distance)
    {
        float half = bodyCollider ? bodyCollider.bounds.extents.x : 0.25f;
        float reach = half + Mathf.Max(distance, 0.01f);
        Vector2 center = (Vector2)transform.position + new Vector2(dir * reach * 0.5f, 0.4f);
        foreach (var h in Physics2D.OverlapBoxAll(center, new Vector2(reach, 0.6f), 0f, enemyLayer))
            if ((h.bounds.center.x - transform.position.x) * dir > 0f) return true;
        return false;
    }

    // =====================================================================
    // Gegner berühren und Schaden
    // =====================================================================

    // Normal stoßen Ente und Gegner zusammen; beim Dash und Sturzflug kurz abschalten, damit man hindurch kommt
    void UpdateEnemyCollision()
    {
        bool passThrough = (Dashing && dashInvincible) || downDashing;
        if (passThrough == enemyCollisionOff) return;
        enemyCollisionOff = passThrough;
        for (int layer = 0; layer < 32; layer++)
            if ((enemyLayer.value & (1 << layer)) != 0)
                Physics2D.IgnoreLayerCollision(gameObject.layer, layer, passThrough);
    }

    // Berührt die Ente einen Gegner, der Schaden macht? Dann Treffer auslösen
    void CheckContactDamage()
    {
        if (bodyCollider == null || invincibleTimer > 0f) return;
        if ((Dashing && dashInvincible) || downDashing) return;

        var filter = new ContactFilter2D { useLayerMask = true, layerMask = enemyLayer, useTriggers = true };

        // echte Berührung: überlappen oder aneinanderstoßen
        int count = bodyCollider.Overlap(filter, touchBuffer);
        if (count == 0) count = bodyCollider.GetContacts(filter, touchBuffer);
        if (count == 0)
        {
            // Sicherheitsnetz: Gegner, die ganz knapp anliegen (max. 3 mm Luft), zählen auch
            Bounds bb = bodyCollider.bounds;
            foreach (var c in Physics2D.OverlapBoxAll(bb.center, bb.size + new Vector3(0.1f, 0.1f, 0f), 0f, enemyLayer))
            {
                if (c.isTrigger || count >= touchBuffer.Length) continue;
                var dist = bodyCollider.Distance(c);
                if (dist.isValid && dist.distance <= 0.03f) touchBuffer[count++] = c;
            }
        }

        for (int i = 0; i < count; i++)
        {
            var source = touchBuffer[i].GetComponentInParent<IDamageSource>();
            if (source == null || !source.CanDamagePlayer) continue;

            // beim Schlagen schützt der Angriff nach vorne
            if (attackProtectsFront && Attacking)
            {
                float dx = touchBuffer[i].bounds.center.x - transform.position.x;
                if (Mathf.Abs(dx) < 0.05f || Mathf.Sign(dx) == facing) continue;
            }
            TakeDamage(source.ContactDamage, touchBuffer[i].bounds.center);
            break;
        }
    }

    // Steht die Ente auf einem Gegner, zur Seite runterrutschen
    void SlideOffEnemies()
    {
        if (bodyCollider == null || grounded || stompRecoverTimer > 0f || slideOffEnemySpeed <= 0f) return;
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = enemyLayer };
        int count = bodyCollider.GetContacts(filter, contactBuffer);
        for (int i = 0; i < count; i++)
        {
            Collider2D other = contactBuffer[i].collider == bodyCollider ? contactBuffer[i].otherCollider : contactBuffer[i].collider;
            if (other == null || other.isTrigger) continue;
            if (bodyCollider.bounds.min.y < other.bounds.center.y) continue; // nur wenn sie oben drauf ist
            float dx = transform.position.x - other.bounds.center.x;
            int dir = Mathf.Abs(dx) > 0.05f ? (dx > 0f ? 1 : -1) : facing;
            rb.linearVelocity = new Vector2(dir * slideOffEnemySpeed, Mathf.Min(rb.linearVelocity.y, 0f));
            return;
        }
    }

    // Treffer einstecken: Herz abziehen, Rückstoß, Blitz, Hit-Stop. Kann auch von anderen Skripten aufgerufen werden (z. B. Zunge)
    public void TakeDamage(int amount, Vector2 sourcePosition)
    {
        if (invincibleTimer > 0f) return;
        SoundFX.Play(hurtSound);

        if (!immortal) hearts -= amount;
        CancelAttack();
        dashTimer = -1f;
        windingUp = false;
        downDashing = false;
        flipTimer = -1f;
        stompRecoverTimer = 0f;

        int away = transform.position.x >= sourcePosition.x ? 1 : -1;
        facing = -away; // schaut zum Gegner
        if (swimming)
        {
            // im Wasser: nur sanft zur Seite, an der Oberfläche bleiben
            rb.linearVelocity = new Vector2(away * waterHurtKnockback.x, waterHurtKnockback.y);
        }
        else
        {
            rb.gravityScale = baseGravity;
            rb.linearVelocity = new Vector2(away * hurtKnockback.x, hurtKnockback.y);
        }

        hurtTimer = hurtTime;
        invincibleTimer = invincibleTime;
        hitFxTimer = 0f;
        squash = new Vector2(0.75f, 1.25f);
        currentAnim = null;
        GameFeel.HitStop(0.08f);
        CameraFollow.Shake(0.25f, 0.2f);

        if (hearts <= 0) Respawn();
    }

    // Neuer Startpunkt (z. B. für Checkpoints)
    public void SetSpawnPoint(Vector3 position) => spawnPosition = position;

    // Alle Herzen weg: am Startpunkt neu beginnen
    void Respawn()
    {
        respawnBlinkTimer = respawnBlinkTime;
        hitFxTimer = -1f;
        hearts = maxHearts;
        transform.position = spawnPosition;
        rb.linearVelocity = Vector2.zero;
        hurtTimer = 0f;
        invincibleTimer = invincibleTime;
    }

    // =====================================================================
    // Hoch/Runter schauen
    // =====================================================================

    // W/S im Stehen (oder S in der Luft) halten: Ente schaut, die Kamera fährt mit
    void HandleLook()
    {
        bool canLook = grounded && Mathf.Abs(moveInput) < 0.1f && !Attacking && !Dashing && !downDashing
                       && !windingUp && hurtTimer <= 0f && stompRecoverTimer <= 0f;
        int wish = canLook ? (verticalInput > 0.5f ? 1 : verticalInput < -0.5f ? -1 : 0) : 0;

        // in der Luft: nur nach unten schauen
        if (lookDownInAir && !grounded && !Dashing && hurtTimer <= 0f && verticalInput < -0.5f) wish = -1;
        float delay = grounded ? lookDelay : lookDownAirDelay;

        if (wish == 0)
        {
            lookHoldTimer = 0f;
            if (lookDir != 0) currentAnim = null;
            lookDir = 0;
            lookAnimTimer = 0f;
            return;
        }
        if (wish != lookDir)
        {
            lookHoldTimer += Time.deltaTime;
            if (lookHoldTimer >= delay)
            {
                lookDir = wish;
                lookAnimTimer = 0f;
                currentAnim = null;
            }
        }
    }

    // =====================================================================
    // Schwimmen
    // =====================================================================

    // Wird von der Wasser-Zone aufgerufen, solange die Ente darin ist
    public void EnterWater(WaterZone water) => currentWater = water;

    // Wird von der Wasser-Zone aufgerufen, wenn die Ente sie verlässt
    public void ExitWater(WaterZone water)
    {
        if (currentWater == water) currentWater = null;
    }

    // Entscheiden, ob die Ente schwimmt; beim Eintauchen Zustände zurücksetzen; Rausspringen
    void UpdateSwim()
    {
        CheckSplash();

        bool was = swimming;
        // steht sie auf etwas (z. B. Seerose), schwimmt sie nicht.
        // Neu ins Wasser nur, wenn sie wirklich eintaucht und dabei nicht nach oben fliegt
        bool canSwim = currentWater != null && swimJumpGrace <= 0f && !grounded;
        float y = transform.position.y;
        swimming = was
            ? canSwim && y < currentWater.SurfaceY + 0.05f
            : canSwim && y < currentWater.SurfaceY - 0.1f && rb.linearVelocity.y <= 0.5f;

        if (swimming && !was)
        {
            CancelAttack();
            dashTimer = -1f;
            downDashing = false;
            windingUp = false;
            flipTimer = -1f;
            stompRecoverTimer = 0f;
            lookDir = 0;
            squash = new Vector2(1.3f, 0.75f);
            currentAnim = null;
            // ohne Platsch reingekommen (z. B. sinkende Seerose): sanfter Sound
            if (Time.time - lastSplashTime > 0.4f)
            {
                lastSplashTime = Time.time;
                SoundFX.Play(waterEnterSound);
            }
        }
        if (!swimming) return;

        // im Wasser ist alles wieder aufgeladen
        airJumpsLeft = extraJumps;
        usedDoubleJump = false;
        canDownDash = true;
        airDashesLeft = airDashes;

        // Rausspringen
        if (jumpBufferTimer > 0f && hurtTimer <= 0f)
        {
            jumpBufferTimer = 0f;
            swimming = false;
            swimJumpGrace = 0.3f;
            rb.gravityScale = baseGravity;
            straightJump = Mathf.Abs(moveInput) < 0.1f;
            DoJump(swimJumpForce);
            StopSwimSound();
            // sind die Füße schon über der Oberfläche, gleich spritzen (sonst beim Durchstoßen)
            if (feetWereAboveWater)
            {
                lastSplashTime = Time.time;
                SoundFX.Play(waterJumpSound);
                SpawnSplash(currentWater);
            }
        }
    }

    // Physik im Wasser: schwimmen, nachtreiben und an der Oberfläche wippen
    void SwimPhysics()
    {
        rb.gravityScale = 0f;
        float dt = Time.fixedDeltaTime;
        float move = hurtTimer > 0f ? 0f : moveInput; // beim Treffer nicht steuern, nur treiben
        bool input = Mathf.Abs(move) > 0.1f;
        float vx = rb.linearVelocity.x;
        if (Mathf.Abs(vx) > swimSpeed)
            vx = Mathf.MoveTowards(vx, Mathf.Sign(vx) * swimSpeed, overSpeedBrake * dt); // zu schnell: erst aufs Schwimmtempo
        else
            vx = Mathf.MoveTowards(vx, move * swimSpeed, (input ? swimAcceleration : hurtTimer > 0f ? waterHurtBrake : swimDeceleration) * dt);

        // Auftrieb wie eine Feder zur Schwimmhöhe, mit Dämpfung
        float target = currentWater.SurfaceY - floatDepth;
        float vy = rb.linearVelocity.y;
        vy += ((target - transform.position.y) * buoyancy - vy * waterDrag) * dt;
        rb.linearVelocity = new Vector2(vx, vy);
    }

    // Reihenfolge der Ente (schwimmend hinter dem Wasser) und Schwimm-Partikel steuern
    void UpdateSortingAndTrail()
    {
        if (visualRenderer)
            visualRenderer.sortingOrder = swimming ? swimOrderInLayer : normalOrderInLayer;

        if (!swimTrail) return;
        bool on = swimming && Mathf.Abs(rb.linearVelocity.x) > swimTrailMinSpeed;
        var em = swimTrail.emission;
        em.enabled = on;
        if (on && !swimTrail.isPlaying) swimTrail.Play();
        if (swimming)
            swimTrail.transform.position = new Vector3(
                transform.position.x + swimTrailOffset.x * facing,
                currentWater.SurfaceY + swimTrailOffset.y, 0f);
    }

    // Platsch beim Eintauchen, sanfter Sound beim langsamen Reingehen, Spritzer beim Rausspringen
    void CheckSplash()
    {
        WaterZone water = null;
        foreach (var w in WaterZone.All)
            if (w.ContainsX(transform.position.x)) { water = w; break; }
        if (water == null) { feetWereAboveWater = true; return; }

        float feet = transform.position.y;
        float vy = rb.linearVelocity.y;
        float surface = water.SurfaceY;
        float futureFeet = feet + vy * Mathf.Max(splashLeadTime, Time.deltaTime); // etwas vorausschauen
        // kleine Toleranz, damit Wippen an der Oberfläche keine Sounds auslöst
        bool above = feet >= surface + (feetWereAboveWater ? 0f : 0.08f);
        bool cooldownOver = Time.time - lastSplashTime > 0.25f;

        if (feetWereAboveWater && vy < -2f && futureFeet < surface && !swimming && cooldownOver && !SolidBelowAtSurface(surface, futureFeet))
        {
            // reinfallen (nicht auf einer Seerose landen)
            lastSplashTime = Time.time;
            SoundFX.Play(splashSound);
            SpawnSplash(water);
            above = false;
        }
        else if (feetWereAboveWater && feet - waterEnterEarly < surface && vy < -0.1f && vy >= -2f && cooldownOver)
        {
            // langsam reingehen
            lastSplashTime = Time.time;
            SoundFX.Play(waterEnterSound);
            above = false;
        }
        else if (!feetWereAboveWater && vy > 2f && feet + vy * Mathf.Max(waterJumpLeadTime, Time.deltaTime) >= surface
                 && cooldownOver && (swimming || swimJumpGrace > 0f))
        {
            // rausspringen
            lastSplashTime = Time.time;
            SoundFX.Play(waterJumpSound);
            SpawnSplash(water);
            above = true;
        }
        feetWereAboveWater = above;
    }

    // Liegt unter den Füßen etwas zum Draufstehen (Seerose, Boden) auf Höhe der Wasseroberfläche?
    bool SolidBelowAtSurface(float surface, float targetFeet)
    {
        float feet = transform.position.y;
        float dist = Mathf.Max(0.1f, feet - Mathf.Min(targetFeet, surface - 0.3f));
        float halfWidth = bodyCollider ? bodyCollider.bounds.extents.x * 0.6f : 0.2f;
        foreach (float dx in new[] { -halfWidth, 0f, halfWidth })
        {
            var hit = Physics2D.Raycast(new Vector2(transform.position.x + dx, feet + 0.05f), Vector2.down, dist + 0.05f, groundLayer);
            if (hit && hit.point.y >= surface - 0.35f) return true;
        }
        return false;
    }

    // Spritzer-Effekt der Wasser-Zone an der Oberfläche erzeugen
    void SpawnSplash(WaterZone water)
    {
        if (water.splashEffect)
            Instantiate(water.splashEffect, new Vector3(transform.position.x, water.SurfaceY, 0f), Quaternion.identity);
    }

    // =====================================================================
    // Schritt- und Schwimm-Sounds
    // =====================================================================

    // Schritte an Land und Plätschern im Wasser genau im Takt der Animation abspielen
    void UpdateStepSounds()
    {
        float speed = Mathf.Abs(rb.linearVelocity.x);
        bool walking = grounded && !swimming && speed > 1f && !Dashing && hurtTimer <= 0f && !Attacking;
        bool swimMoving = swimming && Mathf.Abs(moveInput) > 0.1f && hurtTimer <= 0f;

        if (!swimMoving && swimSources.Count > 0) StopSwimSound(); // sofort stoppen, z. B. an Land

        if ((!walking && !swimMoving) || animator == null)
        {
            lastAnimTime = -1f;
            animCycle = 0;
            return;
        }

        // Fortschritt der aktuellen Animation (z. B. 2.35 = dritter Durchlauf, 35 %)
        float t = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
        if (lastAnimTime < 0f)
        {
            // gerade losgelaufen / losgeschwommen: sofort der erste Sound
            lastAnimTime = t;
            animCycle = 1;
            if (walking) SoundFX.Play(footstepSound);
            else PlaySwimSound();
            return;
        }

        float[] points = walking ? footstepPoints : swimSoundPoints;
        if (points != null)
        {
            foreach (float p in points)
            {
                // wurde die Stelle p seit dem letzten Frame überschritten? (auch über Durchläufe hinweg)
                if (Mathf.Floor(lastAnimTime - p) == Mathf.Floor(t - p)) continue;
                if (walking) SoundFX.Play(footstepSound);
                else
                {
                    animCycle++;
                    if (swimSoundEveryCycles <= 1 || animCycle % swimSoundEveryCycles == 1) PlaySwimSound();
                }
            }
        }
        lastAnimTime = t;
    }

    // Plätscher-Sound abspielen und merken (zum späteren Stoppen)
    void PlaySwimSound()
    {
        var src = SoundFX.Play(swimSound);
        if (src != null) swimSources.Add(src);
        if (swimSources.Count > 8) swimSources.RemoveAt(0);
    }

    // Alle noch klingenden Plätscher-Sounds sofort ausblenden
    void StopSwimSound()
    {
        foreach (var src in swimSources)
            if (src != null) SoundFX.FadeOut(src, src.clip, 0.02f);
        swimSources.Clear();
        lastAnimTime = -1f;
    }

    // =====================================================================
    // Grafik
    // =====================================================================

    // Squash & Stretch, Treffer-Blitz, Blinken, Neigung beim Dash und Salto
    void UpdateVisual()
    {
        if (!visual) return;
        squash = Vector2.Lerp(squash, Vector2.one, Time.deltaTime * 12f);
        visual.localScale = new Vector3(
            visualBaseScale.x * facing * squash.x,
            visualBaseScale.y * squash.y,
            visualBaseScale.z);

        if (visualRenderer) UpdateHitEffects();

        if (Dashing && rotateWithDash && Mathf.Abs(dashVector.y) > 0.01f)
        {
            // Dash: in Flugrichtung neigen (um die Körpermitte)
            float angle = Mathf.Atan2(dashVector.y, Mathf.Abs(dashVector.x)) * Mathf.Rad2Deg * facing;
            RotateAroundCenter(angle);
        }
        else if (flipTimer >= 0f && flipDuration > 0f)
        {
            // Salto: schnell anfangen, weich auslaufen, nach vorne drehen
            float t = Mathf.Clamp01(flipTimer / flipDuration);
            t = 1f - (1f - t) * (1f - t);
            RotateAroundCenter(-facing * 360f * flipSpins * t);
        }
        else
        {
            visual.localRotation = Quaternion.identity;
            visual.localPosition = visualBasePos;
        }
    }

    // Visual um die Körpermitte statt um die Füße drehen
    void RotateAroundCenter(float angle)
    {
        Quaternion rot = Quaternion.Euler(0f, 0f, angle);
        Vector3 center = visualBasePos + new Vector3(0f, flipCenterHeight, 0f);
        visual.localRotation = rot;
        visual.localPosition = center + rot * new Vector3(0f, -flipCenterHeight, 0f);
    }

    // Treffer: erst weiße Blitze, dann kurz durchsichtig; nach dem Neustart länger blinken
    void UpdateHitEffects()
    {
        float flash = 0f, alpha = 1f;
        if (hitFxTimer >= 0f)
        {
            float flashEnd = hitFlashCount * hitFlashPulse;
            float blinkEnd = flashEnd + hitBlinkCount * hitBlinkPulse;
            if (hitFxTimer < flashEnd && hitFlashPulse > 0f)
                flash = hitFlashIntensity * Mathf.Sin(Mathf.PI * Mathf.Repeat(hitFxTimer, hitFlashPulse) / hitFlashPulse);
            else if (hitFxTimer < blinkEnd && hitBlinkPulse > 0f)
                alpha = Mathf.Lerp(1f, blinkMinAlpha, Mathf.Sin(Mathf.PI * Mathf.Repeat(hitFxTimer - flashEnd, hitBlinkPulse) / hitBlinkPulse));
            hitFxTimer += Time.unscaledDeltaTime; // läuft auch im Hit-Stop
            if (hitFxTimer >= blinkEnd) hitFxTimer = -1f;
        }
        if (respawnBlinkTimer > 0f)
        {
            respawnBlinkTimer -= Time.deltaTime;
            alpha = Mathf.Lerp(1f, blinkMinAlpha, Mathf.Sin(Mathf.PI * Mathf.Repeat(respawnBlinkTimer / 0.2f, 1f)));
        }

        Color c = visualColor;
        c.a *= alpha;
        visualRenderer.color = c;

        if (visualRenderer.sharedMaterial && visualRenderer.sharedMaterial.HasProperty(FlashAmountId))
        {
            if (flashBlock == null) flashBlock = new MaterialPropertyBlock();
            visualRenderer.GetPropertyBlock(flashBlock);
            flashBlock.SetFloat(FlashAmountId, flash);
            visualRenderer.SetPropertyBlock(flashBlock);
        }
    }

    // Passende Animation für den aktuellen Zustand wählen
    void UpdateAnimation()
    {
        if (hurtTimer > 0f)
        {
            float th = hurtTime > 0f ? 1f - hurtTimer / hurtTime : 1f;
            if (!PlayFrame("Hurt", th)) PlayFrame(AirClip(), 1f);
            return;
        }
        if (swimming && !Attacking)
        {
            // "Swim" beim Schwimmen, "SwimIdle" beim Treiben (Ersatz: Run / Idle)
            bool moving = Mathf.Abs(moveInput) > 0.1f;
            string clip = moving ? "Swim" : "SwimIdle";
            if (!HasAnim(clip)) clip = moving ? "Run" : (HasAnim("Swim") ? "Swim" : "Idle");
            PlayAnim(clip);
            return;
        }
        if (Dashing)
        {
            if (HasAnim("Dash")) PlayAnim("Dash");
            else PlayFrame("Jump", 0f);
            return;
        }
        if (downDashing)
        {
            if (downDashWindupTimer > 0f)
            {
                // Phase 1: in der Luft Kraft sammeln -> "DownDashStart"
                float ts = downDashWindup > 0f ? 1f - downDashWindupTimer / downDashWindup : 1f;
                if (!PlayFrame("DownDashStart", ts) && !PlayFrame("DownDash", 0f)) PlayFrame(AirClip(), 1f);
            }
            else
            {
                // Phase 2: runterschießen -> "DownDash"
                downDashAnimTimer += Time.deltaTime;
                float t = downDashAnimDuration > 0f ? downDashAnimTimer / downDashAnimDuration : 1f;
                if (downDashAnimLoop) t = Mathf.Repeat(t, 1f);
                if (!PlayFrame("DownDash", t)) PlayFrame(AirClip(), 1f);
            }
            return;
        }
        if (stompRecoverTimer > 0f)
        {
            // Lande-Animation auf "Stomp Recover Time" verteilt
            float t = stompRecoverTime > 0f ? 1f - stompRecoverTimer / stompRecoverTime : 1f;
            if (!PlayFrame("StompLand", t) && !PlayFrame("Crouch", t)) PlayFrame("Jump", 0.5f);
            return;
        }
        if (windingUp)
        {
            // Crouch-Animation auf "Jump Windup" verteilt
            float t = jumpWindup > 0f ? 1f - windupTimer / jumpWindup : 1f;
            if (!PlayFrame("Crouch", t)) PlayFrame(AirClip(), 0.5f);
            return;
        }
        if (flipTimer >= 0f)
        {
            // während des Saltos: zusammengekauerte Pose
            float t = flipDuration > 0f ? flipTimer / flipDuration : 1f;
            if (!PlayFrame("DoubleJump", t) && !PlayFrame("Crouch", 0.5f)) PlayFrame("Jump", 0.5f);
            return;
        }
        if (!doubleJumpFlip && !Attacking && !grounded && usedDoubleJump && rb.linearVelocity.y > 0f && HasAnim("DoubleJump"))
        {
            // ohne Salto: eigene Doppelsprung-Animation, solange es nach oben geht
            PlayAnim("DoubleJump");
            return;
        }
        if (!Attacking && !grounded)
        {
            PlayAir();
            return;
        }
        if (Attacking)
        {
            var hit = CurrentHit;
            float t = hit != null && hit.duration > 0f ? attackTimer / hit.duration : 1f;
            if (hit == null || !PlayFrame(hit.clip, t)) PlayFrame("Attack", t);
            return;
        }
        if (lookDir != 0)
        {
            lookAnimTimer += Time.deltaTime;
            float tl = lookAnimDuration > 0f ? lookAnimTimer / lookAnimDuration : 1f;
            if (lookDir > 0 ? PlayFrame("LookUp", tl) : (PlayFrame("LookDown", tl) || PlayFrame("Crouch", 0.999f)))
                return;
        }
        PlayAnim(Mathf.Abs(moveInput) > 0.1f ? "Run" : "Idle");
    }

    // In der Luft: Sprungbilder beim Steigen vorwärts, beim Fallen rückwärts durchspielen
    void PlayAir()
    {
        if (rb.linearVelocity.y > reverseBeforeApex)
            airAnimProgress += jumpAnimDuration > 0f ? Time.deltaTime / jumpAnimDuration : 1f;
        else
            airAnimProgress -= fallAnimDuration > 0f ? Time.deltaTime / fallAnimDuration : 1f;
        airAnimProgress = Mathf.Clamp01(airAnimProgress);
        PlayFrame(AirClip(), airAnimProgress);
    }

    // Gerader Sprung (ohne links/rechts) nutzt "JumpStraight", falls vorhanden
    string AirClip() => straightJump && HasAnim("JumpStraight") ? "JumpStraight" : "Jump";

    // Gibt es diese Animation im Animator?
    bool HasAnim(string state) => animator && animator.HasState(0, Animator.StringToHash(state));

    // Animation an einer bestimmten Stelle zeigen (0 = erstes Bild, 1 = letztes Bild)
    bool PlayFrame(string state, float t)
    {
        if (!HasAnim(state)) return false;
        animator.Play(Animator.StringToHash(state), 0, Mathf.Clamp(t, 0f, 0.999f));
        animator.Update(0f);
        currentAnim = state;
        return true;
    }

    // Animation normal (in Schleife) abspielen, ohne sie bei jedem Aufruf neu zu starten
    void PlayAnim(string state)
    {
        if (state == currentAnim || !HasAnim(state)) return;
        animator.Play(state, 0, 0f);
        currentAnim = state;
    }

    // =====================================================================
    // Editor-Hilfen
    // =====================================================================

    // Bereiche im Scene-Fenster anzeigen: Boden-Check, Trefferzone, Salto-Mitte, Sturzflug, Schockwelle
    void OnDrawGizmosSelected()
    {
        if (groundCheck)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireCube((Vector2)groundCheck.position + new Vector2(0f, -downDashHitSize.y * 0.5f), downDashHitSize);
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(groundCheck.position, stompRadius);
        }
        if (attackPoint)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(attackPoint.position, attackSize);
        }
        if (visual && visual.parent)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(visual.parent.TransformPoint(visual.localPosition + new Vector3(0f, flipCenterHeight, 0f)), 0.05f);
        }
    }
}