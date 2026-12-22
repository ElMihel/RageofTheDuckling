using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// ComboHit: ein Schlag der Combo (Pick, Pick, Kopfnuss). Alle Zeiten in Sekunden ab Beginn des Schlags.
// Schaden macht jeder Schlag gleich viel (Peck Damage an der Ente).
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
    [Tooltip("Wie weit Gegner wegfliegen (1 = normal).")]
    public float knockback = 1f;
    [Tooltip("Einfrieren beim Treffer (Sekunden).")]
    public float hitStop = 0.05f;
    [Tooltip("Bildschirmwackeln beim Treffer.")]
    public float shake = 0.1f;

    // Leerer Schlag (für den Inspector)
    public ComboHit() { }

    // Schlag mit allen Werten auf einmal anlegen (für die Standard-Combo)
    public ComboHit(string clip, float duration, float activeStart, float activeEnd, float lungeStart,
                    float lungeSpeed, float knockback, float hitStop, float shake)
    {
        this.clip = clip; this.duration = duration; this.activeStart = activeStart; this.activeEnd = activeEnd;
        this.lungeStart = lungeStart; this.lungeSpeed = lungeSpeed;
        this.knockback = knockback; this.hitStop = hitStop; this.shake = shake;
    }
}

// DuckController: Steuerung der Ente – Laufen, Springen, Doppelsprung mit Salto, Dash, Sturzflug,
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

    [Header("Controller-Vibration (x = links tief, y = rechts hoch, z = Dauer)")]
    [Tooltip("Beim Start vom Sturzflug (kurz, leicht)")]
    public Vector3 rumbleDownDashStart = new Vector3(0.1f, 0.25f, 0.08f);
    [Tooltip("Sturzflug trifft Boden oder Gegner (kräftiger Schlag)")]
    public Vector3 rumbleDownDashImpact = new Vector3(0.7f, 0.5f, 0.18f);
    [Tooltip("Ente wird getroffen")]
    public Vector3 rumbleHurt = new Vector3(0.8f, 0.6f, 0.3f);
    [Tooltip("Wutanfall startet (langes Wummern)")]
    public Vector3 rumbleRage = new Vector3(1f, 0.4f, 0.6f);
    [Tooltip("Gesamtstärke (0 = aus)")]
    [Range(0f, 1f)] public float rumbleStrength = 1f;

    [Header("Dash (Shift / Controller RT)")]
    public float dashSpeed = 18f;
    public float dashDuration = 0.15f;
    [Tooltip("Wartezeit, bis man wieder dashen kann.")]
    public float dashCooldown = 0.35f;
    [Tooltip("Dash nach oben: so viel schneller/weiter als der normale Dash (1 = gleich, 0.7 = kürzer, 1.3 = weiter)")]
    public float upDashPower = 1f;
    [Tooltip("Dash nach oben: wie viel Schwung danach noch nach oben weiterträgt (0 = stoppt sofort, 0.35 = wie bisher)")]
    public float upDashCarry = 0.35f;
    [Tooltip("Wie oft man pro Sprung in der Luft dashen darf.")]
    public int airDashes = 1;
    [Tooltip("Pro Sprung nur EIN Dash nach oben (weitere Dashes gehen dann nur zur Seite/nach unten). Verhindert, dass man immer höher kommt.")]
    public bool oneUpDashPerJump = true;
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

    [Header("Stier-Dash (Dash wirft Gegner über die Ente nach hinten)")]
    [Tooltip("Der Dash rammt Gegner auf dem Weg, wirft sie hinter die Ente und betäubt sie kurz.")]
    public bool ramEnabled = true;
    [Tooltip("Schaden beim Rammen (0 = nur wegwerfen und betäuben). Rammen füllt die Wut-Leiste nicht.")]
    public int ramDamage = 0;
    [Tooltip("So schnell fliegen gerammte Gegner nach HINTEN (entgegen der Dash-Richtung).")]
    public float ramBackSpeed = 4f;
    [Tooltip("So hoch werden sie dabei über die Ente geworfen (Geschwindigkeit nach oben).")]
    public float ramUpSpeed = 10f;
    [Tooltip("So weit VOR der Ente werden Gegner schon gerammt (Einheiten). Größer = man bleibt nie vor einem Gegner stehen.")]
    public float ramReach = 0.6f;
    [Tooltip("So lange sind gerammte Gegner betäubt.")]
    public float ramStunTime = 0.8f;
    [Tooltip("Trifft der Dash in der Luft einen Gegner, gibt es den Doppelsprung zurück.")]
    public bool ramRefillsJump = true;
    [Tooltip("So lange nach einem Dash tut die Berührung von Gegnern nicht weh (falls man mitten in ihnen landet). Zungen treffen trotzdem.")]
    public float postDashGraceTime = 0.3f;
    [Tooltip("Kurzes Einfrieren beim Rammen (Sekunden). Wird mit jedem Combo-Treffer etwas länger. 0 = aus.")]
    public float ramHitStop = 0.05f;
    [Tooltip("Bildschirmwackeln beim Rammen: Stärke und Dauer.")]
    public Vector2 ramShake = new Vector2(0.25f, 0.15f);
    public Sfx ramSound;
    [Tooltip("Optional: Effekt an der Stelle, wo gerammt wird.")]
    public GameObject ramEffect;

    [Header("Sturzflug (in der Luft: Tastatur S + Leertaste, Controller unten + X)")]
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
    public Vector2 downDashHitSize = new Vector2(1.1f, 0.35f);
    [Tooltip("Sturzflug: so viel breiter (links + rechts zusammen) als die Ente wird geprüft. Hilft, wenn man nur knapp am Rand eines Gegners landet.")]
    public float downDashEdgeTolerance = 0.3f;
    [Tooltip("Zielhilfe: So weit links/rechts von der Ente wird beim Start des Sturzflugs nach einem Gegner darunter gesucht. 0 = aus.")]
    public float downDashAssistRange = 1.3f;
    [Tooltip("So schnell zieht die Zielhilfe die Ente im Fallen zum Gegner hin (Einheiten pro Sekunde).")]
    public float downDashAssistSpeed = 9f;
    [Tooltip("Toleranz: Drückt man S bis zu so viele Sekunden NACH dem Doppelsprung, wird daraus doch noch ein Sturzflug (Doppelsprung kommt zurück).")]
    public float downDashLateWindow = 0.15f;
    [Tooltip("So lange ist ein Gegner betäubt, wenn man ihn mit dem Sturzflug direkt trifft.")]
    public float downDashStunTime = 1.5f;
    [Tooltip("So hoch prallt die Ente nach einem Sturzflug-Treffer auf einen Gegner zurück.")]
    public float pogoBounce = 15f;
    [Range(0.1f, 1f), Tooltip("Schweben am höchsten Punkt nach dem Abprall: so stark wirkt die Schwerkraft dort (1 = normal, 0.4 = schwebt deutlich).")]
    public float pogoApexGravity = 0.4f;
    [Tooltip("In diesem Bereich um den höchsten Punkt wird geschwebt (Geschwindigkeit nach oben/unten). Größer = längeres Schweben.")]
    public float pogoApexSpeed = 3.5f;
    [Tooltip("Höchstens so lange wird nach dem Abprall geschwebt (Sekunden). Danach fällt die Ente normal.")]
    public float pogoFloatMaxTime = 0.3f;

    [Header("Ketten-Flow (von Gegner zu Gegner)")]
    [Tooltip("Nach einem Abprall startet der nächste Sturzflug sofort (ohne kurzes Stehenbleiben in der Luft)")]
    public bool chainInstantDive = true;
    [Tooltip("Zielhilfe bei Ketten: so weit seitlich wird der nächste Gegner gesucht (Einheiten)")]
    public float chainAssistRange = 2.6f;
    [Tooltip("Zielhilfe bei Ketten: so schnell wird seitlich zum Gegner gezogen")]
    public float chainAssistSpeed = 14f;
    [Tooltip("Beim Abprallen das Lauf-Tempo behalten (wenn du eine Richtung hältst), statt seitlich auf 0 zu bremsen")]
    public bool pogoKeepMomentum = true;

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

    [Header("Sturzflug-Kette (Gegner nacheinander treffen, ohne zu landen)")]
    [Tooltip("Zusätzliches Einfrieren pro Kettenglied (Sekunden).")]
    public float chainHitStopBonus = 0.015f;
    [Tooltip("Zusätzliches Bildschirmwackeln pro Kettenglied.")]
    public float chainShakeBonus = 0.06f;
    [Tooltip("Sound bei jedem Sturzflug-Treffer. Wird mit jedem Kettenglied höher.")]
    public Sfx chainHitSound;
    [Tooltip("So viel höher wird der Ton pro Kettenglied (0.08 = etwa ein Halbton).")]
    public float chainPitchStep = 0.08f;
    [Tooltip("Optional: Prefab mit PopupText-Skript, zeigt ab dem 2. Treffer \"x2!\", \"x3!\" ... über der Ente.")]
    public PopupText chainPopup;
    [Tooltip("Position der Anzeige über den Füßen der Ente.")]
    public float chainPopupHeight = 1.4f;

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
    [Tooltip("Schaden JEDES Schnabelhiebs – immer gleich, egal welcher Combo-Schlag (nur Wut macht mehr). So weiß man immer, wie viele Treffer ein Gegner braucht.")]
    public int peckDamage = 1;
    public ComboHit[] combo = new ComboHit[]
    {
        new ComboHit("Attack1", 0.25f, 0.05f, 0.14f, 0f,    5f, 1f,   0.05f, 0.10f),
        new ComboHit("Attack2", 0.25f, 0.05f, 0.14f, 0f,    5f, 1f,   0.05f, 0.10f),
        new ComboHit("Attack3", 0.50f, 0.24f, 0.34f, 0.20f, 9f, 1.8f, 0.12f, 0.30f),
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
    [Tooltip("Der Satz nach vorne läuft so viel länger als die Trefferzeit (Sekunden). Mehr = die Ente schreitet weiter voran.")]
    public float lungeExtraTime = 0.08f;
    [Tooltip("Dasselbe nur für den letzten Schlag (Kopfnuss). Kleiner = die Ente gleitet bei der Kopfnuss weniger weit.")]
    public float finisherLungeExtraTime = 0f;
    [Tooltip("Bei der Kopfnuss gleitet die Ente nur mit diesem Anteil des Tempos (1 = voll, 0.6 = deutlich kürzer).")]
    [Range(0.1f, 1f)] public float finisherLungeScale = 0.7f;
    [Tooltip("Getroffene Gegner werden beim Satz nach vorne mitgeschoben, statt den Satz zu stoppen.")]
    public bool carryEnemies = true;
    [Tooltip("So schnell werden mitgenommene Gegner geschoben (1 = genauso schnell wie die Ente).")]
    public float carryStrength = 1.1f;
    [Tooltip("Wenn der Satz vorbei ist, gleitet der Gegner mit diesem Anteil des Tempos weiter (0 = bleibt sofort stehen, 1 = rutscht voll weiter).")]
    [Range(0f, 1f)] public float carryRelease = 0.3f;
    [Tooltip("So lange tun Gegner nach dem Schieben bei Berührung nicht weh (Sekunden).")]
    public float carryDamageGrace = 0.35f;
    [Tooltip("Abstand, den die Ente beim Schieben zum Gegner hält (Einheiten). Größer = sie steht nicht im Gegner drin.")]
    public float carryGap = 0.4f;
    [Tooltip("Beim Schlagen geht die Ente nie näher als so an einen Gegner heran (Einheiten). Die rote Angriffsbox muss weiter reichen!\n" +
             "In der Scene als cyan Linie vor der Ente zu sehen.")]
    public float approachGap = 0.7f;
    [Tooltip("Panzer (Krebs): so nah läuft die Ente beim Schlagen ran (Einheiten). Klein = Schnabel direkt am Panzer.")]
    public float shellGap = 0.04f;
    [Tooltip("Panzer (Krebs): der Schnabel klongt erst, wenn die Ente höchstens so weit weg ist. Vorher geht sie mit dem Schlag weiter ran.")]
    public float shellPeckReach = 0.1f;
    [Tooltip("Steckt die Ente in einem Gegner mit Panzer, wird sie so schnell rausgeschoben.")]
    public float shieldPushOutSpeed = 6f;
    [Tooltip("Wie lange das Spiel bei Treffern kurz einfriert (1 = wie eingestellt, 0.5 = halb so lang, 0 = gar nicht). Zu viel fühlt sich wie Lag an.")]
    [Range(0f, 1.5f)] public float hitStopScale = 0.6f;
    [Tooltip("Der letzte Schlag der Combo schiebt nicht, sondern lässt den Gegner wegfliegen (Knockback der Kopfnuss).")]
    public bool finisherKnocksAway = true;
    [Tooltip("So fliegt der Gegner bei der Kopfnuss weg: X = nach hinten, Y = nach oben. Gilt für alle Gegner, egal was am Gegner eingestellt ist.")]
    public Vector2 finisherKnockback = new Vector2(7f, 4f);
    [Tooltip("Nach jedem Treffer tun Gegner so lange bei Berührung nicht weh (Sekunden). Damit fühlt sich Schlagen sicher an.")]
    public float safeAfterHit = 0.4f;
    [Tooltip("Rückstoß für die Ente selbst, wenn ein Schlag trifft (0 = keiner).")]
    public float hitRecoil = 3f;
    public float hitRecoilTime = 0.1f;
    [Tooltip("So lange rutscht die Ente zurück, wenn sie von außen weggestoßen wird (z. B. Schnabel prallt am Panzer ab).")]
    public float pushBackTime = 0.15f;
    [Tooltip("Mitte der Trefferzone vor dem Schnabel.")]
    public Transform attackPoint;
    [Tooltip("Größe der Trefferzone.")]
    public Vector2 attackSize = new Vector2(0.9f, 0.6f);
    public LayerMask enemyLayer;
    public GameObject hitEffect;

    [Header("Zorn (Leiste füllen, mit Q / Controller Y Wutanfall auslösen)")]
    [Tooltip("So viel Zorn passt in die Leiste.")]
    public float rageMax = 100f;
    [Tooltip("Zorn pro Pick-Treffer.")]
    public float rageOnPick = 6f;
    [Tooltip("Zorn pro Sturzflug-Treffer.")]
    public float rageOnDownDash = 9f;
    [Tooltip("Combo-Bonus: Jeder weitere Treffer in einer Kette gibt so viel MEHR (0.5 = x2 gibt 1,5-fach, x3 gibt 2-fach ...).")]
    public float rageComboBonus = 0.5f;
    [Tooltip("So viel Zorn geht verloren, wenn die Ente getroffen wird.")]
    public float rageLossOnHurt = 20f;
    [Tooltip("Nach so vielen Sekunden ohne Treffer fängt die Leiste an, sich zu leeren.")]
    public float rageDecayDelay = 3f;
    [Tooltip("So schnell leert sie sich dann (Zorn pro Sekunde).")]
    public float rageDecaySpeed = 4f;
    [Tooltip("So lange dauert der Wutanfall (Sekunden).")]
    public float rageDuration = 6f;
    [Tooltip("Im Wutanfall kann die Ente nicht verletzt werden (Gegner, Zunge, Berührung). Der Hecht holt sie trotzdem.")]
    public bool rageInvincible = true;
    [Tooltip("Optional: Sound, wenn im Wutanfall ein Treffer an der Ente abprallt.")]
    public Sfx rageBlockSound;
    [Tooltip("Schaden im Wutanfall wird damit malgenommen.")]
    public float rageDamageMultiplier = 2f;
    [Tooltip("So viel schneller laufen die Picks im Wutanfall (1.3 = 30 % schneller).")]
    public float rageAttackSpeed = 1.3f;
    [Tooltip("Im Wutanfall gibt es keine Wartezeit zwischen Dashes.")]
    public bool rageNoDashCooldown = true;
    [Tooltip("Färbung der Ente im Wutanfall (pulsiert).")]
    public Color rageTint = new Color(1f, 0.35f, 0.25f);
    [Tooltip("Optional: Dampf-Partikel (Kind-Objekt der Ente), laufen nur im Wutanfall.")]
    public ParticleSystem rageSteam;
    [Tooltip("Beim Auslösen des Wutanfalls.")]
    public Sfx rageStartSound;
    [Tooltip("Wenn der Wutanfall vorbei ist.")]
    public Sfx rageEndSound;
    [Tooltip("Einmal, wenn die Leiste voll wird.")]
    public Sfx rageReadySound;
    [Tooltip("TEST: Wut hört nicht auf (zum Einstellen von Dampf, Farbe usw.). Vor dem Abgeben ausmachen!")]
    public bool testEndlessRage = false;
    [Tooltip("TEST: Wutleiste ist immer voll, und die Wut-Taste löst das Losbrechen JEDES MAL neu aus (auch mitten in der Wut).\n" +
             "Zum Einstellen von Losbrech-Bildern, Sound, Puff, Wackeln. Vor dem Abgeben ausmachen!")]
    public bool testRageAlwaysReady = false;
    [Tooltip("Bilder, die beim Auslösen der Wut kurz abwechselnd gezeigt werden (1-2-1-2 …)")]
    public Sprite[] rageBurstFrames;
    [Tooltip("So lange werden die Wut-Bilder gezeigt (Sekunden)")]
    public float rageBurstTime = 0.5f;
    [Tooltip("So schnell wechseln die Bilder (pro Sekunde)")]
    public float rageBurstFps = 12f;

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
    [Tooltip("Nach einem Sprungblatt: so lange muss man W/S in der Luft halten, bis die Kamera fährt.")]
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
    [Tooltip("Wie stark die Ente mit den Wellen mitwippt (0 = gar nicht, 1 = genau mit der Welle).")]
    public float waveBob = 1f;
    [Tooltip("So tief bleibt die Ente beim Hochwippen MINDESTENS im Wasser (Einheiten), damit die Beine nie rausschauen.\n" +
             "Gleich Float Depth = wippt gar nicht über die normale Höhe hinaus, 0 = darf bis ganz an die Oberfläche.")]
    public float minSubmerge = 0.25f;
    [Tooltip("Sturzflug ins Wasser: mit dieser Geschwindigkeit taucht sie ein (größer = taucht tiefer ab).")]
    public float downDashDiveSpeed = 7f;
    [Tooltip("Sturzflug ins Wasser: so tief darf sie höchstens unter ihre normale Schwimmhöhe (Einheiten).")]
    public float downDashDiveDepth = 1.2f;
    [Tooltip("Sturzflug beim Schwimmen: so tief taucht die Ente nur kurz ein (Einheiten).")]
    public float waterDiveDepth = 0.25f;
    [Tooltip("Sturzflug beim Schwimmen: so schnell geht es dabei runter.")]
    public float waterDiveSpeed = 3f;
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
    [Tooltip("Ein Sound pro Combo-Treffer (1, 2, 3). Schlägt die Ente ins Leere, kommt immer der erste.")]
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
    public int LookDirection => lookDir;
    public bool IsGroundedNow => grounded;
    // Level-Ende: Ente läuft von selbst in diese Richtung (1 = rechts, -1 = links, 0 = normal steuern)
    public void SetAutoWalk(int dir) => autoWalk = dir;
    // Steuerung sperren (z. B. solange der Level-Titel zu sehen ist)
    public void SetInputLocked(bool locked) => inputLocked = locked;
    public bool IsInputLocked => inputLocked;
    bool inputLocked;
    int autoWalk;          // 1 = läuft allein nach rechts, -1 = nach links, 0 = normal steuern
    public bool IsGrounded => grounded || swimming;
    // Für die Kamera: Ente prallt gerade von einem Gegner ab (bis sie landet, springt oder dasht)
    public bool PogoBouncing => pogoCamActive;
    public float PogoAnchorY => pogoAnchorY;
    public bool IsSwimming => swimming;
    public bool IsDashing => Dashing;
    public bool IsDownDashing => downDashing;
    public Vector2 DashDirection => dashVector;
    public bool IsAttacking => Attacking;
    public bool AttackProtectsFront => attackProtectsFront;
    public int Hearts => hearts;
    public float RageFraction => rageMax > 0f ? rage / rageMax : 0f;           // 0..1, Füllstand der Leiste
    public bool RageReady => !raging && rage >= rageMax;                       // voll, kann ausgelöst werden
    public bool IsRaging => raging;                                            // Wutanfall läuft

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // Physik und Eingabe
    Rigidbody2D rb;
    Collider2D bodyCollider;
    float baseGravity;
    float moveInput, verticalInput;
    bool downHeld, jumpHeld, attackPressed, dashPressed;
    bool downDashPressed, jumpWithDown, downJustPressed, downHeldBefore;
    float lastDoubleJumpTime = -10f;
    float lastAirSpaceTime = -10f;
    Collider2D downDashTarget; // Zielhilfe: Gegner, zu dem der Sturzflug hinzieht
    int facing = 1;

    // Boden und Springen
    bool grounded, wasGrounded;
    float coyoteTimer, jumpBufferTimer, windupTimer, lastFallSpeed;
    bool windingUp, straightJump, bounceLaunch;
    bool leafAirLook;      // vom Sprungblatt hochgeschleudert: darf in der Luft schauen
    int airJumpsLeft;
    readonly Collider2D[] groundHits = new Collider2D[8];
    bool usedDoubleJump;
    float flipTimer = -1f;

    // Dash
    float dashTimer = -1f, dashCooldownTimer, ghostTimer;
    int airDashesLeft;
    Vector2 dashVector = Vector2.right;
    bool upDashUsed;  // schon einen Dash nach oben in diesem Sprung gemacht
    float postDashGrace; // kurz nach dem Dash keine Berührungs-Schäden
    int ramCount;        // gerammte Gegner in diesem Dash

    bool dashMayGoUp; // darf der aktuelle Dash beim Lenken nach oben gehen?

    // Sturzflug
    bool canDownDash = true, downDashing;
    float downDashWindupTimer, downDashAnimTimer, stompRecoverTimer;
    int chainCount; // Gegner, die seit dem letzten Bodenkontakt per Sturzflug getroffen wurden

    // Zorn
    float rage, rageTimer, rageIdleTimer;
    bool raging, ragePressed;
    float rageBlockTimer;
    float pogoGrace; // kurz nach dem Abprall: nicht vom Gegner abrutschen
    bool pogoFloat;
    float pogoFloatTime;
    bool chainDive; // aktueller Sturzflug ist Teil einer Kette (stärkere Zielhilfe)
    bool pogoCamActive;
    float pogoAnchorY;  // nach dem Abprall: am höchsten Punkt kurz schweben
    readonly HashSet<Collider2D> hitThisDash = new HashSet<Collider2D>();
    readonly HashSet<Collider2D> rammedThisDash = new HashSet<Collider2D>();
    // pro Gegner nur einmal zählen, auch wenn er mehrere Collider hat (z. B. Krebs mit Körper + Schere)
    readonly HashSet<Object> rammedEnemies = new HashSet<Object>();
    readonly HashSet<Object> stompedEnemies = new HashSet<Object>();
    readonly HashSet<Object> peckedEnemies = new HashSet<Object>();

    // Angriff
    float attackTimer = -1f, cooldownTimer, comboTimer, recoilTimer;
    int comboIndex = -1;
    bool attackQueued, lungeBlocked, lungeEnabled = true;
    Vector3 attackOffset;
    HitFeel hitFeel;
    readonly HashSet<Collider2D> hitThisAttack = new HashSet<Collider2D>();
    readonly Dictionary<Rigidbody2D, Collider2D> carried = new Dictionary<Rigidbody2D, Collider2D>();
    bool wasLunging;
    bool attackSoundPlayed;
    float pushBackTimer, pushBackSpeed, pushBackDuration = 0.15f;
    float frontGapSmooth = 1f;
    const float GapRecoverSpeed = 5f;   // wie schnell die Ente nach dem Abbremsen wieder anzieht (pro Sekunde)
    const float CarryCatchUp = 12f;     // Gegner etwas schneller schieben, wenn die Ente zu nah dran ist
    const float CarryCatchUpMax = 3f;   // ... aber höchstens so viel extra (sonst schießt er weg)
    bool diveSweepValid;
    float diveSweepLastY;
    readonly RaycastHit2D[] carryCastBuffer = new RaycastHit2D[4];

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
    bool diving;          // nach Sturzflug ins Wasser: darf tiefer abtauchen
    float lastStandTime;  // wann sie zuletzt sicher stand (gegen kurzes Flackern der Fall-Animation an Kanten/Nahtstellen)
    bool shallowDive;     // Sturzflug beim Schwimmen: nur minimal eintauchen
    float lastWaterDiveTime = -10f;
    const float WaterDiveCooldown = 0.35f;
    bool dashInWater;     // Dash im Wasser gestartet: nicht nach unten lenken
    float lastSplashTime = -10f;
    bool feetWereAboveWater = true;
    float lastAnimTime = -1f;
    int animCycle;
    readonly List<AudioSource> swimSources = new List<AudioSource>();

    // Grafik
    SpriteRenderer visualRenderer;
    float rageBurstTimer;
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
    bool IsFinisher => combo != null && comboIndex == combo.Length - 1;
    float LungeExtra => IsFinisher ? finisherLungeExtraTime : lungeExtraTime;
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
        hitFeel = GetComponent<HitFeel>();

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
        HandleDash();           // zuerst: ein neuer Dash schaltet sofort "durch Gegner hindurch" ein
        UpdateEnemyCollision();
        CheckContactDamage();
        HandleDownDashInput();
        HandleJump();
        HandleAttack();
        HandleLook();
        UpdateRage();
        UpdateVisual();
        UpdateAnimation();
    }

    // Nachbilder erst hier erzeugen: dann hat der Animator schon das aktuelle Dash-Bild gesetzt
    void LateUpdate()
    {
        // Wut bricht los: eigene Bilder abwechselnd zeigen (nach dem Animator, damit er sie nicht überschreibt;
        // läuft auch im kurzen Einfrieren weiter)
        if (rageBurstTimer > 0f && visualRenderer && rageBurstFrames != null && rageBurstFrames.Length > 0)
        {
            float elapsed = rageBurstTime - rageBurstTimer;
            int i = (int)(elapsed * rageBurstFps) % rageBurstFrames.Length;
            if (rageBurstFrames[i]) visualRenderer.sprite = rageBurstFrames[i];
            rageBurstTimer -= Time.unscaledDeltaTime;
            if (rageBurstTimer <= 0f) currentAnim = null; // danach normale Animation wieder sauber starten
        }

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
            rb.linearVelocity = dashVector * dashSpeed * (dashVector.y > 0.3f ? upDashPower : 1f);
            return;
        }
        if (downDashing)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = downDashWindupTimer > 0f ? Vector2.zero : new Vector2(DownDashAssistX(), -downDashSpeed);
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
        SetEnemyCollision(false);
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
        if (inputLocked && autoWalk == 0)
        {
            // gesperrt: Ente steht still, keine Taste wirkt
            moveInput = 0f;
            verticalInput = 0f; downHeld = false; jumpHeld = false;
            downDashPressed = dashPressed = ragePressed = attackPressed = false;
            return;
        }
        if (autoWalk != 0)
        {
            // Level-Ende: Ente läuft von selbst, alle Tasten aus
            moveInput = autoWalk;
            verticalInput = 0f; downHeld = false; jumpHeld = false;
            downDashPressed = dashPressed = ragePressed = attackPressed = false;
            facing = autoWalk;
            return;
        }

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
        if (jumpPressed)
        {
            jumpBufferTimer = jumpBuffer;
            jumpWithDown = kb != null && kb.spaceKey.wasPressedThisFrame && downHeld; // Tastatur: S + Leertaste
        }

        // Sturzflug: Tastatur S + Leertaste, Controller unten + X
        downDashPressed = downHeld && ((kb != null && kb.spaceKey.wasPressedThisFrame)
                                       || (gp != null && gp.buttonWest.wasPressedThisFrame));
        downJustPressed = downHeld && !downHeldBefore;
        downHeldBefore = downHeld;
        if (kb != null && kb.spaceKey.wasPressedThisFrame && !grounded) lastAirSpaceTime = Time.time; // für "erst Leertaste, dann S"

        dashPressed = (kb != null && (kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame))
                      || (gp != null && gp.rightTrigger.wasPressedThisFrame);

        ragePressed = (kb != null && kb.qKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame);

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
        // nur echte Böden zählen, keine Trigger (z. B. Höhlen-/Sound-Bereiche auf dem Ground-Layer),
        // sonst "steht" die Ente in der Luft und kann endlos weiterspringen
        Collider2D groundCol = null;
        if (groundCheck != null)
        {
            var filter = new ContactFilter2D { useLayerMask = true, layerMask = groundLayer, useTriggers = false };
            int n = Physics2D.OverlapBox(groundCheck.position, groundCheckSize, 0f, filter, groundHits);
            for (int i = 0; i < n; i++)
                if (groundHits[i] && !groundHits[i].transform.IsChildOf(transform)) { groundCol = groundHits[i]; break; }
        }

        // bewegt sich der Untergrund selbst (z. B. Seerose), seine Bewegung herausrechnen
        float groundVy = groundCol && groundCol.attachedRigidbody ? groundCol.attachedRigidbody.linearVelocity.y : 0f;
        // Seerosen bewegen sich per MovePosition (ohne Geschwindigkeit): ihre echte Bewegung abfragen
        var pad = groundCol ? groundCol.GetComponentInParent<LilyPad>() : null;
        if (pad) groundVy = pad.VerticalSpeed;
        bool standing = groundCol != null && rb.linearVelocity.y - groundVy <= (pad ? 0.6f : 0.15f);

        // Landung auf einem Sprungblatt: gleich hochschleudern, ohne erst zu landen (sonst kurz Lande-Animation)
        if (standing && !wasGrounded && groundCol)
        {
            var leaf = groundCol.GetComponentInParent<BounceLeaf>();
            if (leaf && leaf.TryBounce(this, lastFallSpeed))
            {
                leafAirLook = true; // vom Sprungblatt: in der Luft hoch/runter schauen erlaubt
                grounded = false;
                wasGrounded = false;
                return;
            }
        }
        if (standing && !wasGrounded)
        {
            OnLand();
            // beim Aufsetzen doch noch einen Gegner getroffen und abgeprallt? Dann ist sie wieder in der Luft
            if (rb.linearVelocity.y > 1f) { grounded = false; wasGrounded = false; return; }
        }
        if (!standing && wasGrounded && rb.linearVelocity.y <= 0.1f) { airAnimProgress = 1f; straightJump = false; }
        if (standing)
        {
            lastStandTime = Time.time;
            if (rb.linearVelocity.y <= 1f) pogoCamActive = false;
            // nur echte Landung beendet die Kette – nicht, wenn die Ente in diesem Moment gerade von einem Gegner abprallt
            if (rb.linearVelocity.y <= 1f) chainCount = 0;
            pogoFloat = false;
            coyoteTimer = coyoteTime;
            airJumpsLeft = extraJumps;
            usedDoubleJump = false;
            canDownDash = true;
            airDashesLeft = airDashes;
            upDashUsed = false;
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
        if (!Dashing) jumpBufferTimer -= dt; // Sprungdruck im Dash nicht verfallen lassen
        coyoteTimer -= dt;
        cooldownTimer -= dt;
        doubleJumpAnimTimer -= dt;
        stompRecoverTimer -= dt;
        pogoGrace -= dt;
        postDashGrace -= dt;
        pushBackTimer -= dt;
        rageBlockTimer -= dt;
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
        if (pushBackTimer > 0f)
        {
            // von außen zurückgestoßen (z. B. Schnabel prallt am Panzer ab): weich ausrutschen
            float k = pushBackTimer / Mathf.Max(0.01f, pushBackDuration);
            k *= k; // weich ausrollen statt abrupt stoppen
            rb.linearVelocity = new Vector2(pushBackSpeed * k, rb.linearVelocity.y);
            return;
        }
        if (recoilTimer > 0f)
            target = -facing * hitRecoil;                                   // nach einem Treffer etwas zurück
        else if (hit != null && Attacking && attackTimer >= hit.lungeStart && attackTimer < hit.activeEnd + LungeExtra)
        {
            float lungeSpeed = hit.lungeSpeed * (IsFinisher ? finisherLungeScale : 1f);
            target = (!lungeBlocked && lungeEnabled) ? facing * lungeSpeed : 0f;     // Satz nach vorne
            if (target != 0f) target *= CarryEnemies(lungeSpeed);                  // Gegner mitschieben, Abstand halten
            // am Boden gleiten, nicht hochhüpfen (z. B. wenn sie den Gegner streift)
            if (grounded && rb.linearVelocity.y > 0f) rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            if (target != 0f) target *= FrontGapFactor();                          // nie in einen Gegner reinrennen
            if (lungeBlocked) target = 0f;                                          // Gegner steckt an einer Wand fest
            postDashGrace = Mathf.Max(postDashGrace, 0.1f);                         // während des Satzes keine Berührungs-Schäden
        }
        else if (Attacking && grounded)
        {
            target *= 0.3f;                                                 // beim Schlagen langsamer
            if (target * facing > 0f) target *= FrontGapFactor();          // und nicht in den Gegner reinlaufen
        }

        if (!Attacking) frontGapSmooth = 1f;                                // neuer Angriff startet frei

        // Satz vorbei: mitgenommene Gegner sanft loslassen (kurz weitergleiten statt wegfliegen)
        bool lunging = hit != null && Attacking && attackTimer < hit.activeEnd + LungeExtra;
        if (!lunging && carried.Count > 0) ReleaseCarried();
        if (wasLunging && !lunging) postDashGrace = Mathf.Max(postDashGrace, carryDamageGrace); // nach dem Satz kurz sicher
        wasLunging = lunging;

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
        if (pogoFloat && vy < -pogoApexSpeed) pogoFloat = false; // Schweben vorbei, normal fallen

        if (pogoFloat && Mathf.Abs(vy) < pogoApexSpeed)
        {
            pogoFloatTime += Time.fixedDeltaTime;
            if (pogoFloatTime > pogoFloatMaxTime) pogoFloat = false; // nicht ewig schweben
        }
        if (pogoFloat && Mathf.Abs(vy) < pogoApexSpeed) rb.gravityScale = baseGravity * pogoApexGravity;
        else if (vy < 0f) rb.gravityScale = baseGravity * fallGravityMultiplier;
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

        // Während des Dashs wird nicht gesprungen: der Druck bleibt gemerkt und kommt direkt danach
        if (Dashing) return;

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

        // In der Luft: Springen = Doppelsprung
        // (S + Leertaste auf der Tastatur ist der Sturzflug, kein Doppelsprung)
        if (!jumpWithDown && airJumpsLeft > 0)
        {
            jumpBufferTimer = 0f;
            airJumpsLeft--;
            usedDoubleJump = true;
            straightJump = Mathf.Abs(moveInput) < 0.1f;
            DoJump(doubleJumpForce, false);
            if (doubleJumpSound != null && doubleJumpSound.HasClip) SoundFX.Play(doubleJumpSound);
            else SoundFX.Play(jumpSound, 1.2f);
            doubleJumpAnimTimer = 0.3f;
            lastDoubleJumpTime = Time.time;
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
        pogoFloat = false;
        pogoCamActive = false;
        bounceLaunch = false; // neuer Sprung: wieder normale Sprunghöhe je nach Tastendruck
        CancelAttack();
        windingUp = false;
        grounded = false;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, force);
        airAnimProgress = 0f;
        squash = new Vector2(0.7f, 1.3f);
        if (jumpDust) jumpDust.Play();
    }

    // Steht/landet die Ente gerade auf einem Sprungblatt? (etwas großzügiger als der normale Bodencheck)
    bool TouchingBounceLeaf()
    {
        if (groundCheck == null) return false;
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = groundLayer, useTriggers = false };
        int n = Physics2D.OverlapBox(groundCheck.position, groundCheckSize + new Vector2(0.2f, 0.4f), 0f, filter, groundHits);
        for (int i = 0; i < n; i++)
            if (groundHits[i] && groundHits[i].GetComponentInParent<BounceLeaf>()) return true;
        return false;
    }

    // Von außen (z. B. Sprungblatt, Panzer): Ente hochschleudern, in der Luft ist danach alles wieder frei
    public void Bounce(float force)
    {
        if (Dashing) return; // der Dash wird durch nichts unterbrochen
        leafAirLook = TouchingBounceLeaf(); // vom Sprungblatt geschleudert? Dann darf sie in der Luft schauen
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
        upDashUsed = false;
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
            // ein zur Seite umgelenkter Dash darf auch beim Lenken nicht nach oben
            if (!dashMayGoUp && wish.y > 0f) wish = new Vector2(wish.x, 0f).normalized;
            if (dashInWater && wish.y < 0f) wish = new Vector2(wish.x, 0f).normalized;
            if (dashSteerSpeed > 0f && wish != Vector2.zero)
            {
                dashVector = Vector3.RotateTowards(dashVector, wish, dashSteerSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
                dashVector.Normalize();
                if (Mathf.Abs(dashVector.x) > 0.1f) facing = dashVector.x > 0f ? 1 : -1;
            }
            CheckRamHits();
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
        // im Wasser nicht nach unten (sonst schießt sie unten aus dem Wasser raus)
        dashInWater = currentWater != null && transform.position.y < currentWater.SurfaceY + 0.1f;
        if (dashInWater && dir.y < 0f) dir = new Vector2(dir.x, 0f).normalized;
        // nur ein Dash nach oben pro Sprung: weitere werden waagerecht
        if (inAir && oneUpDashPerJump && dir.y > 0.01f)
        {
            if (upDashUsed) dir = new Vector2(dir.x, 0f).normalized;
            else upDashUsed = true;
        }
        dashVector = dir != Vector2.zero ? dir : new Vector2(facing, 0f);
        dashMayGoUp = !(inAir && oneUpDashPerJump) || dir.y > 0.01f;

        dashTimer = 0f;
        ghostTimer = 0f;
        pogoFloat = false;    // Schweben vom Abprall gilt nicht mehr für den Dash danach (sonst ewig in der Luft)
        pogoCamActive = false;
        bounceLaunch = false;
        rammedThisDash.Clear();
        rammedEnemies.Clear();
        jumpBufferTimer = 0f; // alter Sprungdruck von vor dem Dash soll ihn nicht sofort abbrechen
        ramCount = 0;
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
        dashCooldownTimer = raging && rageNoDashCooldown ? 0f : dashCooldown;
        postDashGrace = postDashGraceTime;
        float carry = dashVector.y > 0.3f ? upDashCarry * upDashPower : 0.35f;
        rb.linearVelocity = new Vector2(dashVector.x * moveSpeed, dashVector.y * dashSpeed * carry);
    }

    // Gedrückte Richtung als Vektor (8 Richtungen). allowVertical = false: nur links/rechts
    Vector2 DashInputDirection(bool allowVertical)
    {
        float x = Mathf.Abs(moveInput) > 0.3f ? Mathf.Sign(moveInput) : 0f;
        float y = allowVertical ? verticalInput : 0f;
        Vector2 d = new Vector2(x, y);
        return d == Vector2.zero ? Vector2.zero : d.normalized;
    }

    // Stier-Dash: Gegner im Weg wegstoßen und betäuben (jeden nur einmal pro Dash)
    void CheckRamHits()
    {
        if (!ramEnabled || bodyCollider == null) return;
        Bounds b = bodyCollider.bounds;
        Vector2 center = (Vector2)b.center + dashVector * (ramReach * 0.5f);
        Vector2 size = (Vector2)b.size + new Vector2(ramReach + 0.2f, 0.1f);
        float side = Mathf.Abs(dashVector.x) > 0.2f ? Mathf.Sign(dashVector.x) : facing;

        foreach (var col in Physics2D.OverlapBoxAll(center, size, 0f, enemyLayer))
        {
            if (col.isTrigger || !rammedThisDash.Add(col)) continue;
            var rammable = col.GetComponentInParent<IRammable>();
            var target = col.GetComponentInParent<IHittable>();
            if (rammable == null && target == null) continue;
            if (!rammedEnemies.Add((Object)(rammable as Component) ?? (Component)target)) continue; // derselbe Gegner, anderer Collider

            // Combo: in der Luft zählt es zur Sturzflug-Kette, am Boden zählen die Treffer dieses Dashs
            ramCount++;
            if (!grounded) chainCount++;
            int level = grounded ? ramCount : chainCount;
            int bonus = Mathf.Max(0, level - 1);
            int damage = ramDamage; // Rammen: kein Ketten-Bonus-Schaden (Standard 0 = gar kein Schaden)

            // wie ein Stier: über die Ente hinweg nach HINTEN werfen
            Vector2 throwVel = new Vector2(-side * ramBackSpeed, ramUpSpeed);
            if (rammable != null) rammable.Ram(throwVel, 1f, RageDamage(damage), ramStunTime);
            else target.TakeHit(RageDamage(damage), new Vector2(-side, 1f), ramBackSpeed / 5f);
            // Rammen füllt die Wut-Leiste nicht

            if (ramEffect) Instantiate(ramEffect, col.ClosestPoint(b.center), Quaternion.identity);

            SoundFX.Play(ramSound, 1f + bonus * chainPitchStep);
            if (ramHitStop > 0f) HitStop(ramHitStop + bonus * chainHitStopBonus);
            CameraFollow.Shake(ramShake.x + bonus * chainShakeBonus, ramShake.y);
            ShowChainPopup(level);

            squash = new Vector2(0.8f, 1.2f);
            if (ramRefillsJump && !grounded) airJumpsLeft = Mathf.Max(airJumpsLeft, extraJumps);
        }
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
        sr.sharedMaterial = visualRenderer.sharedMaterial; // gleicher Shader (Pixel-Look)
        sr.color = ghostColor;
        go.AddComponent<DashGhost>().lifetime = ghostLifetime;
    }

    // =====================================================================
    // Sturzflug
    // =====================================================================

    // Darf gerade ein Sturzflug starten? (in der Luft, nicht schon im Sturz, Doppelsprung-Bedingung)
    bool CanStartDownDash()
    {
        if (swimming) return !diving && Time.time - lastWaterDiveTime >= WaterDiveCooldown; // im Wasser: nur kurz eintauchen
        if (InWaterNow()) return false; // steckt noch halb im Wasser (gerade rein/raus): kein Sturzflug
        return !grounded && !swimming && !downDashing && canDownDash
               && (!downDashOnlyAfterDoubleJump || usedDoubleJump);
    }

    // In der Luft S + Leertaste (Tastatur) bzw. unten + X (Controller): Sturzflug
    void HandleDownDashInput()
    {
        // Toleranz: Leertaste kam kurz VOR S (egal ob dabei ein Doppelsprung kam) -> trotzdem Sturzflug
        bool lateDown = downJustPressed && Time.time - lastAirSpaceTime <= downDashLateWindow;
        if (!downDashPressed && !lateDown) return;
        if (swimming && !downDashPressed) return; // im Wasser nur direkt S + Leertaste (sonst springt sie raus)
        if (Dashing || windingUp || hurtTimer > 0f || stompRecoverTimer > 0f || !CanStartDownDash()) return;
        if (lateDown && !downDashPressed)
        {
            // hat die Leertaste dabei einen Doppelsprung ausgelöst, gibt es ihn zurück
            if (Time.time - lastDoubleJumpTime <= downDashLateWindow) airJumpsLeft++;
            lastDoubleJumpTime = -10f;
            lastAirSpaceTime = -10f;
        }
        attackPressed = false;  // kein normaler Schlag ...
        jumpBufferTimer = 0f;   // ... und kein Sprung in diesem Frame
        jumpWithDown = false;
        if (swimming) { StartWaterDive(); return; }
        StartDownDash();
    }

    // Zielhilfe: nächster Gegner unter der Ente (bis Assist Range seitlich daneben), sonst null
    Collider2D FindDownDashTarget()
    {
        float range = pogoCamActive ? Mathf.Max(downDashAssistRange, chainAssistRange) : downDashAssistRange;
        if (range <= 0f) return null;
        Vector2 feet = groundCheck ? (Vector2)groundCheck.position : (Vector2)transform.position;
        const float depth = 12f;
        Vector2 center = feet + new Vector2(0f, -depth * 0.5f);
        Collider2D best = null;
        float bestDx = float.MaxValue;
        foreach (var col in Physics2D.OverlapBoxAll(center, new Vector2(range * 2f, depth), 0f, enemyLayer))
        {
            if (col.isTrigger || col.GetComponentInParent<IHittable>() == null) continue;
            if (col.bounds.max.y > feet.y + 0.1f) continue; // nur Gegner darunter
            float side = col.bounds.center.x - feet.x;
            float dx = Mathf.Abs(side);
            // Gegner in Laufrichtung (gedrückte Richtung) bevorzugen – so springt man flüssig zum NÄCHSTEN Gegner
            if (Mathf.Abs(moveInput) > 0.3f && Mathf.Sign(side) == Mathf.Sign(moveInput)) dx -= range * 0.5f;
            if (dx < bestDx) { bestDx = dx; best = col; }
        }
        return best;
    }

    // Seitliches Tempo beim Abprall: gehaltene Richtung sofort weiterfliegen (flüssige Ketten)
    float PogoVX() => pogoKeepMomentum ? moveInput * moveSpeed : 0f;

    // Seitliche Geschwindigkeit der Zielhilfe: sanft unter den Gegner ziehen
    float DownDashAssistX()
    {
        if (downDashTarget == null || !downDashTarget.enabled) return 0f;
        float dx = downDashTarget.bounds.center.x - rb.position.x;
        if (Mathf.Abs(dx) < 0.05f) return 0f;
        float max = chainDive ? Mathf.Max(downDashAssistSpeed, chainAssistSpeed) : downDashAssistSpeed;
        return Mathf.Clamp(dx / Time.fixedDeltaTime, -max, max);
    }

    // Sturzflug beginnen (kurz in der Luft stehen, dann runterschießen)
    // Sturzflug im Wasser: nur ein kleines Stück eintauchen, dann wieder hochtreiben
    void StartWaterDive()
    {
        lastWaterDiveTime = Time.time;
        diving = true;
        shallowDive = true;
        CancelAttack();
        rb.linearVelocity = new Vector2(rb.linearVelocity.x * 0.5f, -waterDiveSpeed);
        squash = new Vector2(0.75f, 1.3f);
        currentAnim = null;
    }

    // Ist die Ente gerade im Wasser (schwimmt, taucht oder steckt noch drin)?
    bool InWaterNow()
    {
        if (swimming || diving) return true;
        return currentWater != null && transform.position.y < currentWater.SurfaceY + 0.2f;
    }

    // Vibration mit der Gesamtstärke aus dem Inspector
    void Vibrate(Vector3 r) => Rumble.Play(r.x * rumbleStrength, r.y * rumbleStrength, r.z);

    // Sturzflug starten: Ton, Vibration, senkrecht nach unten schießen
    void StartDownDash()
    {
        SoundFX.Play(downDashSound);
        Vibrate(rumbleDownDashStart);
        pogoFloat = false;
        flipTimer = -1f;
        downDashing = true;
        canDownDash = false;
        bool chaining = pogoCamActive; // gerade von einem Gegner abgeprallt und noch in der Luft
        downDashWindupTimer = chaining && chainInstantDive ? 0f : downDashWindup;
        chainDive = chaining;
        downDashAnimTimer = 0f;
        hitThisDash.Clear();
        stompedEnemies.Clear();
        diveSweepValid = false;
        downDashTarget = FindDownDashTarget();
        CancelAttack();
        squash = new Vector2(1.3f, 0.8f);
        currentAnim = null;
    }

    // Während des Sturzflugs: Gegner unter den Füßen treffen, betäuben und wieder hochprallen
    void UpdateDownDash()
    {
        if (downDashWindupTimer > 0f)
        {
            diveSweepValid = false;
            downDashWindupTimer -= Time.deltaTime;
            if (downDashWindupTimer <= 0f) squash = new Vector2(0.65f, 1.45f); // los geht's
            return;
        }

        squash = Vector2.Lerp(squash, new Vector2(0.75f, 1.3f), Time.deltaTime * 20f);
        DownDashHitCheck();
    }

    // Sturzflug-Treffer prüfen (ganze Strecke seit dem letzten Mal). true = Gegner getroffen und abgeprallt
    bool DownDashHitCheck()
    {
        Vector2 feet = groundCheck ? (Vector2)groundCheck.position : (Vector2)transform.position;
        Vector2 point = feet + new Vector2(0f, -downDashHitSize.y * 0.5f);
        bool hitSomething = false;
        float landY = float.MinValue;

        // Die ganze Strecke seit dem letzten Bild prüfen, nicht nur die jetzige Stelle:
        // sonst rutscht die Ente bei hohem Tempo durch dünne Gegner (z. B. Libelle) einfach durch
        // im ersten Bild auch die untere Körperhälfte mit prüfen: beim schnellen Wiederholen steckt die Ente
        // oft noch halb in dem Gegner, von dem sie gerade abgeprallt ist
        float bodyHalf = bodyCollider ? bodyCollider.bounds.extents.y : 0.3f;
        float top = diveSweepValid ? Mathf.Max(diveSweepLastY, feet.y) + 0.05f : feet.y + bodyHalf;
        float bottom = feet.y - downDashHitSize.y;
        Vector2 sweepCenter = new Vector2(point.x, (top + bottom) * 0.5f);
        float bodyWidth = bodyCollider ? bodyCollider.bounds.size.x : downDashHitSize.x;
        Vector2 sweepSize = new Vector2(Mathf.Max(downDashHitSize.x, bodyWidth) + downDashEdgeTolerance, top - bottom); // knapp am Rand zählt auch
        diveSweepLastY = feet.y;
        diveSweepValid = true;

        foreach (var col in Physics2D.OverlapBoxAll(sweepCenter, sweepSize, 0f, enemyLayer))
        {
            if (col.isTrigger) continue; // Trigger (z. B. Sicht-/Angriffsbereiche) sind kein Körper: sonst Abprall mitten in der Luft
            if (!hitThisDash.Add(col)) continue;
            var target = col.GetComponentInParent<IHittable>();
            if (target == null) continue;
            if (!stompedEnemies.Add((Component)target)) continue; // derselbe Gegner, anderer Collider
            hitSomething = true;
            landY = Mathf.Max(landY, col.bounds.max.y);

            // Panzer (z. B. Krebs): nur abfedern, keine Kette, keine Wut, kein Combo-Popup
            var shield = col.GetComponentInParent<IShielded>();
            if (shield != null && shield.IsShielded(Vector2.down))
            {
                target.TakeHit(0, Vector2.down, 1.5f); // spielt dort das "Klong"
                CameraFollow.Shake(downDashHitShake.x * 0.5f, downDashHitShake.y);
                if (hitFeel) hitFeel.PlayShellLanding(new Vector2(point.x, col.bounds.max.y), 1.4f); // Funken auf dem Panzer
                continue;
            }

            // Kette: Schaden bleibt immer gleich (berechenbar), nur Wackeln/Ton/Einfrieren werden stärker
            chainCount++;
            int bonus = chainCount - 1;
            int damage = downDashDamage;
            bool killed = target.TakeHit(RageDamage(damage), Vector2.down, 1.5f);
            AddRage(rageOnDownDash, chainCount);
            if (!killed) col.GetComponentInParent<IStunnable>()?.Stun(downDashStunTime);
            if (hitEffect) Instantiate(hitEffect, col.ClosestPoint(point), Quaternion.identity);
            HitStop((killed ? 0.13f : 0.08f) + bonus * chainHitStopBonus);
            Vibrate(rumbleDownDashImpact);
            CameraFollow.Shake(downDashHitShake.x + bonus * chainShakeBonus, downDashHitShake.y);
            SoundFX.Play(chainHitSound, 1f + bonus * chainPitchStep);
            ShowChainPopup(chainCount);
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
            rb.linearVelocity = new Vector2(PogoVX(), pogoBounce);
            bounceLaunch = true;  // volle Höhe, auch wenn die Sprungtaste nicht gehalten wird
            pogoFloat = true;     // am höchsten Punkt kurz schweben
            pogoCamActive = true; pogoAnchorY = rb.position.y; // Kamera bleibt eher beim Gegner
            pogoFloatTime = 0f;
            pogoGrace = 0.25f;    // kurz nicht vom Gegner abrutschen
            airJumpsLeft = extraJumps; // Belohnung: Doppelsprung wieder frei
            canDownDash = true;
        }
        return hitSomething;
    }

    // Rissigen Boden (BreakableWall mit "Break By Down Dash") unter den Füßen aufbrechen
    bool BreakFloorUnderFeet()
    {
        if (!groundCheck) return false;
        bool broke = false;
        foreach (var col in Physics2D.OverlapBoxAll(groundCheck.position, groundCheckSize * 1.5f + new Vector2(0f, 0.2f), 0f))
        {
            var floor = col.GetComponentInParent<BreakableWall>();
            if (floor != null && floor.BreakFromDownDash()) broke = true;
        }
        return broke;
    }

    // Unter den Füßen ein Gegner mit Panzer? Dann wie ein Treffer abfedern, ohne Stampf-Sound und ohne Kette
    bool LandOnShield()
    {
        if (!groundCheck) return false;
        foreach (var col in Physics2D.OverlapBoxAll(groundCheck.position, groundCheckSize * 1.5f + new Vector2(0f, 0.2f), 0f))
        {
            if (col.isTrigger || col.transform.IsChildOf(transform)) continue;
            var shield = col.GetComponentInParent<IShielded>();
            if (shield == null || !shield.IsShielded(Vector2.down)) continue;
            col.GetComponentInParent<IHittable>()?.TakeHit(0, Vector2.down, 1.5f); // dort kommt der Panzer-Sound
            CameraFollow.Shake(downDashHitShake.x * 0.5f, downDashHitShake.y);
            Vibrate(rumbleDownDashImpact * 0.7f);
            if (hitFeel) hitFeel.PlayShellLanding(new Vector2(groundCheck.position.x, col.bounds.max.y), 1.4f);
            downDashing = false;
            squash = new Vector2(1.4f, 0.65f);
            rb.linearVelocity = new Vector2(PogoVX(), pogoBounce);
            bounceLaunch = true;
            pogoFloat = true;
            pogoFloatTime = 0f;
            pogoCamActive = true; pogoAnchorY = rb.position.y;
            pogoGrace = 0.25f;
            airJumpsLeft = extraJumps;
            canDownDash = true;
            return true;
        }
        return false;
    }

    // Von außen (z. B. Krebs, wenn die Ente normal auf seinen Panzer springt): Funken an dieser Stelle
    public void ShellSparks(Vector2 point)
    {
        if (hitFeel) hitFeel.PlayShellLanding(point, 1f);
    }

    // Ab dem 2. Combo-Treffer "x2!", "x3!" ... über der Ente anzeigen
    void ShowChainPopup(int level)
    {
        if (chainPopup == null || level < 2) return;
        var popup = Instantiate(chainPopup, transform.position + Vector3.up * chainPopupHeight, Quaternion.identity);
        popup.Show("x" + level + "!", level);
    }

    // Aufprall des Sturzflugs auf dem Boden: Schockwelle trifft und betäubt Gegner in der Nähe
    void Stomp()
    {
        // Bei hohem Tempo kann die Ente in einem Physik-Schritt durch einen Gegner bis auf den Boden rutschen:
        // vor dem Aufprall noch einmal die ganze Strecke prüfen
        if (DownDashHitCheck()) return;
        Vibrate(rumbleDownDashImpact); // Aufprall auf dem Boden
        // Rissiger Boden unter den Füßen? Aufbrechen und einfach weiter runterschießen
        if (BreakFloorUnderFeet()) return;
        // Gelandet auf einem Panzer (z. B. Krebs)? Dann kein Stampfen, sondern abfedern (nur dessen Panzer-Sound)
        if (LandOnShield()) return;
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
            if (col.isTrigger) continue;
            var target = col.GetComponentInParent<IHittable>();
            if (target == null) continue;
            hitSomething = true;
            float side = col.transform.position.x >= transform.position.x ? 1f : -1f;
            bool killed = target.TakeHit(RageDamage(stompDamage), new Vector2(side, 0.6f), 1.3f);
            if (!killed && stompStunTime > 0f) col.GetComponentInParent<IStunnable>()?.Stun(stompStunTime);
        }
        if (hitSomething) HitStop(0.06f);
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

        attackTimer += Time.deltaTime * (raging ? rageAttackSpeed : 1f);
        if (attackTimer >= hit.activeStart && attackTimer <= hit.activeEnd)
            CheckHits();
        // nichts getroffen: Luftschlag-Sound (immer der erste)
        if (!attackSoundPlayed && attackTimer >= hit.activeStart)
        {
            bool stillCanHit = attackTimer <= hit.activeEnd && EnemyInDirection(facing, lungeSearchDistance);
            if (!stillCanHit) PlayAttackSound(0);
        }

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
        peckedEnemies.Clear();
        if (carried.Count > 0) ReleaseCarried();

        attackSoundPlayed = false; // Sound kommt beim Treffer (1, 2, 3) oder als Luftschlag (1) am Ende der Trefferzeit

        bool finisher = comboIndex == combo.Length - 1;
        squash = finisher ? new Vector2(0.85f, 1.15f) : new Vector2(1.25f, 0.85f);
        currentAnim = null; // Animation neu starten, auch wenn sie schon lief
    }

    // Schlag-Sound: 0 = erster (auch Luftschlag), 1, 2 ... = Combo-Treffer
    void PlayAttackSound(int index)
    {
        attackSoundPlayed = true;
        if (comboSounds == null || comboSounds.Length == 0) return;
        SoundFX.Play(comboSounds[Mathf.Clamp(index, 0, comboSounds.Length - 1)]);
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
            if (peckedEnemies.Contains((Component)target)) continue; // derselbe Gegner, anderer Collider

            // Panzer: Schnabel prallt ab (der Gegner stößt die Ente zurück), zählt nicht für Wut oder Combo
            var shield = col.GetComponentInParent<IShielded>();
            if (shield != null && shield.IsShielded(new Vector2(facing, 0.4f)))
            {
                // erst klongen, wenn der Schnabel wirklich am Panzer ist (sonst schlägt man sichtbar ins Leere)
                if (bodyCollider)
                {
                    var gap = bodyCollider.Distance(col);
                    if (gap.isValid && gap.distance > shellPeckReach) { hitThisAttack.Remove(col); continue; }
                }
                peckedEnemies.Add((Component)target);
                attackSoundPlayed = true; // am Panzer: nur dessen Klong, kein Schlag-Sound
                target.TakeHit(0, new Vector2(facing, 0.4f), hit.knockback);
                HitStop(0.03f);
                if (hitFeel) hitFeel.PlayBlock(col.ClosestPoint(attackPoint.position), new Vector2(facing, 0f));
                lungeBlocked = true;
                continue;
            }

            peckedEnemies.Add((Component)target);
            if (!attackSoundPlayed) PlayAttackSound(comboIndex); // Treffer: Combo-Sound 1, 2, 3
            bool finisher = comboIndex == combo.Length - 1;
            bool carry = carryEnemies && lungeEnabled && !(finisher && finisherKnocksAway);
            // Bremse vom letzten Schieben entfernen, sonst schluckt sie den Knockback dieses Schlags
            if (col.attachedRigidbody)
            {
                var oldBrake = col.attachedRigidbody.GetComponent<GlideBrake>();
                if (oldBrake) { oldBrake.enabled = false; Destroy(oldBrake); }
            }
            bool killed = target.TakeHit(RageDamage(peckDamage), new Vector2(facing, 0.4f), hit.knockback);
            AddRage(rageOnPick, comboIndex + 1);
            ShowChainPopup(comboIndex + 1); // "x2!", "x3!" ab dem 2. Combo-Treffer
            postDashGrace = Mathf.Max(postDashGrace, safeAfterHit); // nach dem Treffer: Berührung tut kurz nicht weh

            // Kopfnuss: Gegner fliegt sicher nach hinten weg (unabhängig vom Knockback am Gegner)
            if (finisher && finisherKnocksAway && !killed && col.attachedRigidbody && col.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic)
                col.attachedRigidbody.linearVelocity = new Vector2(facing * finisherKnockback.x, finisherKnockback.y);

            HitStop(killed ? Mathf.Max(0.13f, hit.hitStop) : hit.hitStop);
            CameraFollow.Shake(killed ? Mathf.Max(0.35f, hit.shake) : hit.shake, killed ? 0.25f : 0.12f + hit.shake * 0.3f);
            squash = new Vector2(1.35f, 0.75f);
            if (hitEffect) Instantiate(hitEffect, col.ClosestPoint(attackPoint.position), Quaternion.identity);
            if (hitFeel) hitFeel.Play(col.ClosestPoint(attackPoint.position), new Vector2(facing, 0.15f), comboIndex,
                                      comboIndex == combo.Length - 1, killed, ((Component)target).transform);

            if (carry && !killed)
            {
                var body = col.attachedRigidbody;
                if (body && body.bodyType != RigidbodyType2D.Static)
                {
                    carried[body] = col; // mitnehmen statt abprallen
                    // nicht hochhüpfen lassen, sondern über den Boden schieben
                    body.linearVelocity = new Vector2(facing * hit.lungeSpeed * carryStrength, Mathf.Min(body.linearVelocity.y, 0f));
                }
            }
            else if (!carryEnemies)
            {
                // altes Verhalten: Treffer stoppt den Satz, Ente prallt etwas zurück
                lungeBlocked = true;
                if (grounded && hitRecoil > 0f) recoilTimer = hitRecoilTime;
            }
            // sonst (Kopfnuss oder Gegner besiegt): Ente geht mit dem Schlag weiter nach vorne durch
        }
    }

    // Kurzes Einfrieren bei Treffern (über Hit Stop Scale insgesamt einstellbar)
    void HitStop(float duration)
    {
        duration *= hitStopScale;
        if (duration > 0.005f) GameFeel.HitStop(duration);
    }

    // Getroffene Gegner beim Satz nach vorne mitschieben (sie fliegen nicht weg, sondern werden vor dem Schnabel hergetrieben).
    // Die Ente hält dabei Abstand (Carry Gap). Rückgabe: Tempo-Faktor für die Ente (1 = voll, 0 = stehen bleiben).
    // Steckt einer an einer Wand fest: Satz sofort stoppen, damit die Ente nicht in ihn reinläuft.
    float CarryEnemies(float speed)
    {
        var wallFilter = new ContactFilter2D { useLayerMask = true, layerMask = groundLayer, useTriggers = false };
        float duckFactor = 1f;
        foreach (var pair in carried)
        {
            var body = pair.Key;
            if (!body) continue;
            if (body.Cast(new Vector2(facing, 0f), wallFilter, carryCastBuffer, 0.08f) > 0)
            {
                // Wand vor dem Gegner: stehen bleiben, kurz zurück, Berührung tut kurz nicht weh
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                lungeBlocked = true;
                carried.Clear();
                postDashGrace = Mathf.Max(postDashGrace, carryDamageGrace);
                if (grounded && hitRecoil > 0f) recoilTimer = hitRecoilTime;
                return 0f;
            }

            // Abstand zwischen Ente und Gegner: zu nah = Gegner schneller wegschieben und Ente bremsen
            var ag = body.GetComponentInParent<IApproachGap>();
            float want = ag != null ? Mathf.Min(carryGap, ag.DuckGap) : carryGap;
            float gap = want;
            if (bodyCollider && pair.Value)
            {
                var d = bodyCollider.Distance(pair.Value);
                if (d.isValid) gap = d.distance;
            }
            // Feder in beide Richtungen: zu nah = Gegner schneller schieben, zu weit weg = Gegner langsamer,
            // damit er nicht vor der Ente davonrutscht und eine Lücke entsteht
            float diff = want - gap;
            float extra = Mathf.Clamp(diff * CarryCatchUp, -speed * 0.6f, CarryCatchUpMax);
            float vx = facing * Mathf.Max(0f, speed * carryStrength + extra);
            body.linearVelocity = new Vector2(vx, Mathf.Min(body.linearVelocity.y, 0f));
            duckFactor = Mathf.Min(duckFactor, Mathf.Clamp01(gap / Mathf.Max(0.01f, want)));
        }
        return duckFactor;
    }

    // Ist vor der Ente ein Gegner näher als Carry Gap? Dann langsamer bis stehen bleiben (1 = frei, 0 = stopp)
    float FrontGapFactor()
    {
        if (!bodyCollider) return 1f;
        Bounds b = bodyCollider.bounds;
        float gapWanted = Mathf.Max(approachGap, carryGap);
        float look = gapWanted + 0.3f;
        Vector2 center = new Vector2(b.center.x + facing * (b.extents.x + look * 0.5f), b.center.y);
        float factor = 1f;
        foreach (var c in Physics2D.OverlapBoxAll(center, new Vector2(look, b.size.y * 0.9f), 0f, enemyLayer))
        {
            if (c.isTrigger) continue;
            if ((c.bounds.center.x - b.center.x) * facing <= 0f) continue; // nur vor der Ente
            var d = bodyCollider.Distance(c);
            if (!d.isValid) continue;
            var sh = c.GetComponentInParent<IShielded>();
            var ag = c.GetComponentInParent<IApproachGap>();
            float g = sh != null && sh.IsShielded(new Vector2(facing, 0f)) ? shellGap      // Panzer: ganz nah ran
                    : ag != null ? ag.DuckGap                                              // Gegner gibt eigenen Abstand vor
                    : gapWanted;
            factor = Mathf.Min(factor, Mathf.Clamp01((d.distance - g * 0.6f) / Mathf.Max(0.01f, g * 0.4f)));
        }
        // bremsen sofort, wieder Gas geben nur weich – sonst springt die Ente vor und zurück,
        // wenn der Gegner sich bewegt, umdreht oder zwischen Panzer und ungeschützt wechselt
        if (factor < frontGapSmooth) frontGapSmooth = factor;
        else frontGapSmooth = Mathf.MoveTowards(frontGapSmooth, factor, GapRecoverSpeed * Time.fixedDeltaTime);
        return frontGapSmooth;
    }

    // Mitgenommene Gegner loslassen: nur noch ein kurzes Stück weitergleiten
    void ReleaseCarried()
    {
        foreach (var body in carried.Keys)
        {
            if (!body) continue;
            // Gegner mit eigenem Abstand (Krebs) bleiben direkt stehen, sonst rutscht er weg und es entsteht eine Lücke
            if (body.GetComponentInParent<IApproachGap>() != null)
            {
                body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
                continue;
            }
            body.linearVelocity = new Vector2(body.linearVelocity.x * carryRelease, body.linearVelocity.y);
            GlideBrake.Apply(body, 0.25f); // kurz ausgleiten, dann stehen
        }
        carried.Clear();
        postDashGrace = Mathf.Max(postDashGrace, carryDamageGrace); // nicht gleich in den Gegner laufen und Schaden nehmen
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
        // nach dem Dash durchlässig bleiben, bis die Ente keinen Gegner mehr berührt (keine Kröte auf dem Kopf)
        if (!passThrough && enemyCollisionOff && TouchingEnemy()) passThrough = true;
        // nie im Krebs stecken bleiben – aber nur, wenn die Kollision gerade aus ist (sonst trennt die Physik selbst
        // und das zusätzliche Rausschieben kämpft dagegen = Hin-und-her-Zittern)
        if (!Dashing && !downDashing && enemyCollisionOff) PushOutOfShields();
        if (passThrough == enemyCollisionOff) return;
        enemyCollisionOff = passThrough;
        SetEnemyCollision(passThrough);
    }

    // Steckt die Ente (z. B. nach einem Dash) in einem Gegner mit Panzer: zur näheren Seite rausschieben
    void PushOutOfShields()
    {
        if (!bodyCollider) return;
        Bounds bb = bodyCollider.bounds;
        foreach (var c in Physics2D.OverlapBoxAll(bb.center, bb.size, 0f, enemyLayer))
        {
            if (c.isTrigger) continue;
            var sh = c.GetComponentInParent<IShielded>(); // Krebs: mit Panzer UND auf dem Rücken
            if (sh == null) continue;
            var d = bodyCollider.Distance(c);
            if (!d.isValid || d.distance >= -0.05f) continue; // nur wenn sie wirklich drinsteckt
            // gerade durchgedasht: in Dash-Richtung weiter raus (durch den Krebs durch), sonst zur näheren Seite
            float dir = postDashGrace > 0f && Mathf.Abs(dashVector.x) > 0.1f
                ? Mathf.Sign(dashVector.x)
                : (transform.position.x >= c.bounds.center.x ? 1f : -1f);
            rb.linearVelocity = new Vector2(dir * shieldPushOutSpeed, Mathf.Max(rb.linearVelocity.y, 0f));
            return;
        }
    }

    // Berührt oder überlappt die Ente gerade einen Gegner?
    bool TouchingEnemy()
    {
        if (bodyCollider == null) return false;
        Bounds bb = bodyCollider.bounds; // etwas größer: auch eine Kröte, die nur auf dem Kopf liegt, zählt
        foreach (var c in Physics2D.OverlapBoxAll(bb.center, bb.size + new Vector3(0.1f, 0.2f, 0f), 0f, enemyLayer))
            if (!c.isTrigger) return true;
        return false;
    }

    // Zusammenstoßen mit Gegnern an/aus – für ALLE Layer, auf denen Collider der Ente liegen
    void SetEnemyCollision(bool ignore)
    {
        var duckLayers = new HashSet<int> { gameObject.layer };
        foreach (var c in GetComponentsInChildren<Collider2D>(true)) duckLayers.Add(c.gameObject.layer);
        foreach (int duckLayer in duckLayers)
        {
            // Sicherheit: nie einen Boden-Layer umschalten, sonst fallen Gegner durch den Boden
            if ((groundLayer.value & (1 << duckLayer)) != 0) continue;
            for (int layer = 0; layer < 32; layer++)
                if ((enemyLayer.value & (1 << layer)) != 0 && layer != duckLayer)
                    Physics2D.IgnoreLayerCollision(duckLayer, layer, ignore);
        }
    }

    // Berührt die Ente einen Gegner, der Schaden macht? Dann Treffer auslösen
    void CheckContactDamage()
    {
        if (bodyCollider == null || invincibleTimer > 0f) return;
        if (postDashGrace > 0f) return; // kurz nach dem Dash: Berührung von Gegnern tut nicht weh
        if (enemyCollisionOff) return;  // noch "durchlässig" nach dem Dash: Gegner tun nicht weh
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
        if (pogoGrace > 0f || rb.linearVelocity.y > 0.5f) return; // gerade abgeprallt / fliegt nach oben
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
    // Von außen (z. B. Schnabel prallt am Panzer ab): Angriff abbrechen und zurückprallen, ohne Schaden
    // Sanft ein Stück zurückschieben (z. B. Schnabel prallt am Panzer ab): rutscht weich aus, kein Hüpfer.
    // distance = wie weit (Einheiten), time = wie lange (Sekunden)
    public void PushBack(Vector2 sourcePosition, float distance, float time)
    {
        if (Dashing || distance <= 0f) return;
        CancelAttack();
        windingUp = false;
        float away = transform.position.x < sourcePosition.x ? -1f : 1f;
        pushBackDuration = Mathf.Max(0.02f, time);
        pushBackSpeed = away * 3f * distance / pushBackDuration; // Tempo fällt quadratisch ab -> Weg = Tempo * Zeit / 3
        pushBackTimer = pushBackDuration;
        squash = new Vector2(0.9f, 1.08f);
    }

    // Von etwas weggeschubst werden (z. B. vom Krebs-Panzer runter): seitlich weg und etwas hoch
    public void Recoil(Vector2 sourcePosition, Vector2 force)
    {
        if (Dashing) return;
        CancelAttack();
        windingUp = false;
        float away = transform.position.x < sourcePosition.x ? -1f : 1f;
        rb.linearVelocity = new Vector2(away * force.x, Mathf.Max(rb.linearVelocity.y, force.y));
        // kurz zurückrutschen lassen, ohne dass die Laufsteuerung das sofort wieder wegbremst
        pushBackSpeed = away * force.x;
        pushBackDuration = pushBackTime;
        pushBackTimer = pushBackTime;
        squash = new Vector2(0.8f, 1.15f);
    }

    // Getroffen werden: Herz abziehen, Rückstoß, Blinken, kurz unverwundbar (oder sterben)
    public void TakeDamage(int amount, Vector2 sourcePosition, float knockbackScale = 1f)
    {
        if (invincibleTimer > 0f) return;
        if (raging && rageInvincible)
        {
            // Wutanfall: Treffer prallt ab, kurzes Zucken, sonst nichts
            if (rageBlockTimer <= 0f)
            {
                SoundFX.Play(rageBlockSound);
                squash = new Vector2(1.15f, 0.9f);
                CameraFollow.Shake(0.08f, 0.08f);
                rageBlockTimer = 0.3f; // nicht jedes Bild neu (Berührung zählt sonst dauernd)
            }
            return;
        }
        if (Dashing && dashInvincible) return; // der Dash wird durch nichts unterbrochen
        SoundFX.Play(hurtSound);

        if (!immortal) hearts -= amount;
        if (!raging) rage = Mathf.Max(0f, rage - rageLossOnHurt);
        chainCount = 0;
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
            rb.linearVelocity = new Vector2(away * waterHurtKnockback.x, waterHurtKnockback.y) * knockbackScale;
        }
        else
        {
            rb.gravityScale = baseGravity;
            rb.linearVelocity = new Vector2(away * hurtKnockback.x, hurtKnockback.y) * knockbackScale; // manche Gegner stoßen schwächer
        }

        hurtTimer = hurtTime;
        invincibleTimer = invincibleTime;
        Vibrate(rumbleHurt);
        hitFxTimer = 0f;
        squash = new Vector2(0.75f, 1.25f);
        currentAnim = null;
        HitStop(0.08f);
        CameraFollow.Shake(0.25f, 0.2f);

        if (hearts <= 0)
        {
            // gibt es in dieser Szene einen Game-Over-Bildschirm (z. B. Bosskampf)? Dann den statt Respawn
            if (GameOverScreen.Exists) GameOverScreen.Show();
            else Respawn();
        }
    }

    // Neuer Startpunkt (z. B. für Checkpoints)
    public void SetSpawnPoint(Vector3 position) => spawnPosition = position;

    // Vom Hecht geschnappt o. Ä.: Herzen abziehen und am letzten Checkpoint weitermachen.
    // Sind dabei alle Herzen weg, ist es wie ein normaler Tod (volle Herzen, Checkpoint – oder Game Over, falls es einen gibt).
    public void RespawnAtCheckpoint(int heartsLost)
    {
        bool died = false;
        if (!immortal) { hearts -= heartsLost; died = hearts <= 0; }
        if (died && GameOverScreen.Exists) { GameOverScreen.Show(); return; } // Game-Over-Bildschirm statt Respawn
        int left = hearts;
        currentWater = null; // nicht mehr im Wasser
        swimming = false;
        Respawn(); // Position = Checkpoint, Herzen voll
        if (!died && !immortal) hearts = left; // nicht gestorben: die übrigen Herzen behalten
        chainCount = 0;
        dashTimer = -1f;
        downDashing = false;
        windingUp = false;
        CancelAttack();
    }

    // Alle Herzen weg: am Startpunkt neu beginnen (nur ohne Game-Over-Bildschirm in der Szene)
    void Respawn()
    {
        respawnBlinkTimer = respawnBlinkTime;
        if (raging) EndRage();
        rage = 0f;
        hitFxTimer = -1f;
        hearts = maxHearts;
        transform.position = spawnPosition;
        rb.linearVelocity = Vector2.zero;
        hurtTimer = 0f;
        invincibleTimer = invincibleTime;
    }

    // =====================================================================
    // Zorn
    // =====================================================================

    // Wut von außen geben (z. B. vom Boss, wenn man ihn trifft)
    public void GiveRage(float amount) => AddRage(amount, 1);

    // Zorn füllen; comboLevel = wievielter Treffer in Folge (gibt Bonus)
    void AddRage(float amount, int comboLevel)
    {
        if (raging || amount <= 0f) return;
        bool wasReady = rage >= rageMax;
        rage = Mathf.Min(rageMax, rage + amount * (1f + Mathf.Max(0, comboLevel - 1) * rageComboBonus));
        rageIdleTimer = 0f;
        if (!wasReady && rage >= rageMax)
        {
            SoundFX.Play(rageReadySound);
            TutorialHint.Raise("WutVoll");
        }
    }

    // Schaden im Wutanfall verstärken
    int RageDamage(int damage) => raging ? Mathf.RoundToInt(damage * rageDamageMultiplier) : damage;

    // Leiste langsam leeren, Wutanfall auslösen und ablaufen lassen
    void UpdateRage()
    {
        // Test: immer bereit, Taste startet das Losbrechen jedes Mal neu
        if (testRageAlwaysReady && ragePressed && hurtTimer <= 0f)
        {
            if (raging && rageSteam) rageSteam.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // Puff neu starten
            rage = rageMax;
            StartRage();
            return;
        }

        if (raging)
        {
            if (!testEndlessRage) rageTimer -= Time.deltaTime;
            rage = rageMax * Mathf.Clamp01(rageTimer / Mathf.Max(rageDuration, 0.01f));
            if (rageTimer <= 0f) EndRage();
            return;
        }

        if (testRageAlwaysReady) rage = rageMax;
        rageIdleTimer += Time.deltaTime;
        if (rageIdleTimer > rageDecayDelay && rage < rageMax)
            rage = Mathf.Max(0f, rage - rageDecaySpeed * Time.deltaTime);

        if (ragePressed && rage >= rageMax && hurtTimer <= 0f) StartRage();
    }

    // Wutanfall beginnen: Sound, Wackeln, kurzer Stopp, "WUT!" und Dampf
    void StartRage()
    {
        TutorialHint.Raise("WutBenutzt");
        raging = true;
        rageTimer = rageDuration;
        Vibrate(rumbleRage);
        SoundFX.Play(rageStartSound);
        rageBurstTimer = rageBurstTime;
        HitStop(0.12f);
        CameraFollow.Shake(0.4f, 0.3f);
        squash = new Vector2(1.35f, 0.7f);
        if (rageSteam) rageSteam.Play();
        if (chainPopup)
        {
            var popup = Instantiate(chainPopup, transform.position + Vector3.up * chainPopupHeight, Quaternion.identity);
            popup.Show("WUT!", 99); // volle Stufe: größte, wackligste, rote Anzeige
        }
    }

    // Rechtsklick auf die Komponente im Play Mode: sofort den Wutanfall starten
    [ContextMenu("Test: Wut sofort auslösen")]
    void TestStartRage()
    {
        if (!Application.isPlaying) { Debug.Log("Geht nur im Play Mode"); return; }
        if (raging) EndRage();
        rage = rageMax;
        StartRage();
    }

    // Wutanfall vorbei
    void EndRage()
    {
        raging = false;
        rage = 0f;
        rageIdleTimer = 0f;
        SoundFX.Play(rageEndSound);
        if (rageSteam) rageSteam.Stop();
    }

    // =====================================================================
    // Hoch/Runter schauen
    // =====================================================================

    // W/S im Stehen (oder S in der Luft) halten: Ente schaut, die Kamera fährt mit
    void HandleLook()
    {
        bool canLook = (grounded && Mathf.Abs(moveInput) < 0.1f || swimming) && !Attacking && !Dashing && !downDashing
                       && !windingUp && hurtTimer <= 0f && stompRecoverTimer <= 0f; // im Wasser auch beim Schwimmen
        int wish = canLook ? (verticalInput > 0.5f ? 1 : verticalInput < -0.5f ? -1 : 0) : 0;

        // in der Luft schauen NUR nach einem Sprungblatt (sonst nie, auch nicht beim Sturzflug)
        if ((grounded && rb.linearVelocity.y <= 0.5f) || swimming || Dashing || downDashing || hurtTimer > 0f) leafAirLook = false;
        if (leafAirLook && !grounded && !swimming)
            wish = verticalInput > 0.5f ? 1 : verticalInput < -0.5f ? -1 : 0;
        float delay = grounded || swimming ? lookDelay : lookDownAirDelay;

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

    // Sicherheitsnetz: nie unten durchs Wasser fallen (z. B. nach mehreren schnellen Dashs)
    void KeepInsideWater()
    {
        if (Dashing) return;
        float x = transform.position.x, y = transform.position.y;

        // unten aus dem Wasser-Trigger gerutscht: das Wasser darüber wieder als aktuelles nehmen
        if (currentWater == null)
        {
            foreach (var w in WaterZone.All)
                if (w.ContainsX(x) && y < w.SurfaceY - 0.2f && y > w.SurfaceY - 10f) { currentWater = w; break; }
            if (currentWater == null) return;
        }

        float lowest = currentWater.SurfaceY - floatDepth - downDashDiveDepth - 0.3f;
        if (y < lowest)
        {
            rb.position = new Vector2(rb.position.x, lowest);
            transform.position = new Vector3(x, lowest, transform.position.z);
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Max(rb.linearVelocity.y, 0f));
        }
    }

    // Entscheiden, ob die Ente schwimmt; beim Eintauchen Zustände zurücksetzen; Rausspringen
    void UpdateSwim()
    {
        CheckSplash();

        KeepInsideWater();

        bool was = swimming;
        // steht sie auf etwas (z. B. Seerose), schwimmt sie nicht.
        // Neu ins Wasser nur, wenn sie wirklich eintaucht und dabei nicht nach oben fliegt
        bool canSwim = currentWater != null && swimJumpGrace <= 0f && !grounded && !Dashing; // der Dash läuft übers Wasser zu Ende
        float y = transform.position.y;
        // Oberfläche an dieser Stelle MIT Welle (sonst "fällt" sie aus dem Wasser, wenn eine Welle sie hochhebt)
        float surfaceHere = currentWater != null ? currentWater.SurfaceY + currentWater.WaveAt(transform.position.x) * waveBob : 0f;
        swimming = was
            ? canSwim && y < surfaceHere + 0.05f
            : canSwim && y < surfaceHere - 0.1f && rb.linearVelocity.y <= 0.5f;

        if (swimming && !was)
        {
            bool fromDownDash = downDashing; // merken, bevor es unten zurückgesetzt wird
            chainCount = 0;
            CancelAttack();
            dashTimer = -1f;
            downDashing = false;
            windingUp = false;
            flipTimer = -1f;
            stompRecoverTimer = 0f;
            lookDir = 0;
            squash = new Vector2(1.3f, 0.75f);
            currentAnim = null;

            // schnell eingetaucht (z. B. Sturzflug): abbremsen und nicht tief abtauchen,
            // sonst schleudert der Auftrieb die Ente aus dem Wasser
            Vector2 v = rb.linearVelocity;
            // nach einem Sturzflug darf sie tiefer abtauchen
            diving = fromDownDash;
            float maxSink = fromDownDash ? downDashDiveSpeed : 2f;
            rb.linearVelocity = new Vector2(v.x * 0.5f, Mathf.Max(v.y, -maxSink));
            float lowest = surfaceHere - floatDepth - (fromDownDash ? downDashDiveDepth : 0.4f);
            if (rb.position.y < lowest)
            {
                rb.position = new Vector2(rb.position.x, lowest);
                transform.position = new Vector3(transform.position.x, lowest, transform.position.z);
            }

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
        upDashUsed = false;

        // Rausspringen
        if (jumpBufferTimer > 0f && hurtTimer <= 0f && !jumpWithDown) // S + Leertaste = kurz eintauchen, nicht rausspringen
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
        float target = currentWater.SurfaceY + currentWater.WaveAt(transform.position.x) * waveBob - floatDepth;
        float vy = rb.linearVelocity.y;
        vy += ((target - transform.position.y) * buoyancy - vy * waterDrag) * dt;
        if (diving && shallowDive)
        {
            // flaches Eintauchen: nie tiefer als Water Dive Depth unter die Schwimmhöhe
            float bottom = target - waterDiveDepth;
            if (transform.position.y <= bottom && vy < 0f) { vy = 0f; rb.position = new Vector2(rb.position.x, bottom); }
        }
        if (diving && vy >= 0f) { diving = false; shallowDive = false; } // tiefster Punkt erreicht: ab jetzt normal auftauchen
        vy = Mathf.Clamp(vy, diving ? -downDashDiveSpeed : -4f, 4f); // Auftrieb nie zu heftig, egal wie tief sie war

        // nie so weit hochwippen, dass die Beine aus dem Wasser schauen
        float ceiling = target + floatDepth - minSubmerge; // Oberfläche minus Mindesttiefe
        if (transform.position.y >= ceiling && vy > 0f)
        {
            vy = 0f;
            rb.position = new Vector2(rb.position.x, ceiling);
        }
        rb.linearVelocity = new Vector2(vx, vy);
    }

    // Reihenfolge der Ente (schwimmend hinter dem Wasser) und Schwimm-Partikel steuern
    void UpdateSortingAndTrail()
    {
        if (visualRenderer)
        {
            // hinter dem Wasser bleiben, solange die Füße noch im Wasser stecken (auch beim Rausspringen)
            bool inWater = swimming;
            if (!inWater && currentWater != null && !grounded)
            {
                float surface = currentWater.SurfaceY + currentWater.WaveAt(transform.position.x) * waveBob;
                inWater = visualRenderer.bounds.min.y < surface - 0.02f;
            }
            visualRenderer.sortingOrder = inWater ? swimOrderInLayer : normalOrderInLayer;
        }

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
        if (raging)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 10f);
            c = Color.Lerp(visualColor, visualColor * rageTint, pulse);
            c.a = visualColor.a;
        }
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
        // Über eine Nahtstelle im Boden "hoppeln" (z. B. zwischen zwei Boden-Teilen) ist kein Sprung:
        // ganz kurz nicht am Boden + kaum Tempo nach oben/unten = weiter Laufen/Stehen zeigen
        bool tinyBump = Time.time - lastStandTime < 0.1f && rb.linearVelocity.y < 1.5f && rb.linearVelocity.y > -3f;
        if (!Attacking && !grounded && !tinyBump)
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
        // Abstand beim Schlagen (cyan): so nah geht die Ente beim Schlagen höchstens an Gegner ran
        var bc = bodyCollider ? bodyCollider : GetComponent<Collider2D>();
        if (bc)
        {
            Bounds b = bc.bounds;
            int dir = Application.isPlaying ? facing : 1;
            Vector3 front = new Vector3(b.center.x + dir * b.extents.x, b.center.y, 0f);
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(front, front + Vector3.right * dir * approachGap);
            Gizmos.DrawLine(front + new Vector3(dir * approachGap, -0.2f), front + new Vector3(dir * approachGap, 0.2f));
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

// GlideBrake: lässt einen Körper kurz ausgleiten und bremst ihn bis zum Stillstand (für geschobene Gegner).
// Wird per Code angehängt.
public class GlideBrake : MonoBehaviour
{
    Rigidbody2D body;
    float time, t, startVx;

    // An einen Körper hängen (oder neu starten): in time Sekunden vom jetzigen Tempo auf 0 auslaufen
    public static void Apply(Rigidbody2D body, float time)
    {
        var gb = body.GetComponent<GlideBrake>();
        if (!gb) gb = body.gameObject.AddComponent<GlideBrake>();
        gb.body = body;
        gb.time = Mathf.Max(0.01f, time);
        gb.t = 0f;
        gb.startVx = body.linearVelocity.x;
    }

    // Jeden Physik-Schritt etwas bremsen, am Ende sich selbst entfernen
    void FixedUpdate()
    {
        if (!body) { Destroy(this); return; }
        t += Time.fixedDeltaTime;
        float k = Mathf.Clamp01(t / time);
        float vx = startVx * (1f - k) * (1f - k); // sanft auslaufen
        // nur bremsen, nicht gegen eine neue Bewegung (z. B. neuer Treffer) arbeiten
        if (Mathf.Abs(body.linearVelocity.x) > Mathf.Abs(vx) && Mathf.Sign(body.linearVelocity.x) == Mathf.Sign(startVx))
            body.linearVelocity = new Vector2(vx, body.linearVelocity.y);
        if (k >= 1f) Destroy(this);
    }
}

// IApproachGap: Gegner, die beim Schlagen einen eigenen Abstand zur Ente wollen (z. B. Krebs auf dem Rücken: näher ran als beim Frosch)
public interface IApproachGap
{
    float DuckGap { get; }
}