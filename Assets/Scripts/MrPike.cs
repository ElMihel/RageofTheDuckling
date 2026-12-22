using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// MrPike: Boss-Kampf gegen den Hecht. Im Wasser ist er unverwundbar – treffen kann man ihn nur,
// wenn er sich in einen Steg verbissen hat. Danach reißt er das Stück raus und nimmt es mit.
// Angriffe: Steg-Biss (springt auf die Ente, bleibt im Steg stecken), Großer Sprung (quer durchs Bild),
// Wasserstrahl (taucht unter der Ente auf und spuckt nach oben), Schnapp (schießt senkrecht hoch, z. B. auf Seerosen).
// Zu Beginn schießt er in der Mitte eine riesige Fontäne nach oben, danach regnet es Wasserbrocken, während er weiter angreift.
// Aufbau: Objekt "MrPike" (Layer wie die Gegner, Capsule/Box Collider 2D mit "Is Trigger") + dieses Skript.
//         Kind "Visual" mit Sprite Renderer + Animator (Zustände: Swim, Jump, WaterSpray, StraightBite, BiteBridge, Hurt, SwimAway).
//         Bei "Left Pier" / "Right Pier" die Stege eintragen: Kinder "Fest" und "Stueck_1" (außen) bis "Stueck_3" (innen),
//         jedes mit eigenem Box Collider 2D. Wasser (WaterZone) und Ente werden automatisch gefunden.
// Testen: "Test Attack" wählen = er macht immer diesen Angriff. Mit "Show Gizmos" siehst du Maul und Biss-Stellen.
[RequireComponent(typeof(Rigidbody2D))]
public class MrPike : MonoBehaviour, IHittable, IDamageSource, IStunnable, IShielded
{
    // Welcher Angriff (für den Test-Modus)
    public enum Attack { Zufall, StegBiss, GrosserSprung, Wasserstrahl, Schnapp, Fontaene, BlattBiss, Hochsprung, BlattFressen }

    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Teile")]
    [Tooltip("Animator am Kind \"Visual\". Leer = wird automatisch gesucht")]
    public Animator animator;
    [Tooltip("Sprite Renderer am Kind \"Visual\". Leer = wird automatisch gesucht")]
    public SpriteRenderer body;
    [Tooltip("Die beiden Stege (Kinder: \"Fest\" und \"Stueck_1\" bis \"Stueck_3\")")]
    public Transform leftPier;
    public Transform rightPier;
    [Tooltip("Wasser der Arena. Leer = das Wasser unter dem Hecht wird gesucht")]
    public WaterZone water;
    [Tooltip("Wasserlinie für den Hecht verschieben (negativ = tiefer). Damit sie genau an der Kante des sichtbaren Wassers liegt – " +
             "in der Scene als hellblaue Linie zu sehen, wenn MrPike ausgewählt ist")]
    public float surfaceOffset = 0f;

    [Header("Animationen (Zustände im Animator)")]
    [Tooltip("Welcher Animator-Zustand wird wann gespielt. Ist ein Bild unten abgeschnitten gezeichnet, " +
             "hier für Situationen, in denen er ganz aus dem Wasser kommt, einen anderen Zustand eintragen")]
    public string animSwim = "Swim";
    [Tooltip("Großer Sprung")]
    public string animJump = "Jump";
    [Tooltip("Schnapp von unten (bleibt mit dem unteren Rand im Wasser)")]
    public string animSnap = "StraightBite";
    [Tooltip("Hochkommen und Ausholen vor dem Steg-Biss (kommt ganz aus dem Wasser)")]
    public string animBiteRise = "Jump";
    [Tooltip("Feststecken im Steg")]
    public string animBiteStuck = "BiteBridge";
    [Tooltip("Rausreißen und Wegschwimmen")]
    public string animTear = "SwimAway";
    [Tooltip("Hängt in einer Seerose/Plattform fest (nach dem Schnapp oder dem Blatt-Biss)")]
    public string animLilyHang = "OutofWater";
    [Tooltip("Blatt-Biss: aus dem Wasser hochspringen und von oben ins Blatt beißen")]
    public string animLeafBite = "OutofWater";
    [Tooltip("Wasserstrahl / Fontäne")]
    public string animSpray = "WaterSpray";
    [Tooltip("Hochsprung-Serie: senkrecht hochschießen und zurückfallen (ganzer Körper sichtbar)")]
    public string animLeap = "OutofWater";
    [Tooltip("Getroffen am Steg, runterfallen vom Steg, besiegt")]
    public string animHurt = "Hurt";

    [Header("Leben")]
    [Tooltip("So viele Treffer hält er aus (ein Combo-Schlag = 1, je nach Ente auch mehr)")]
    public int maxHealth = 60;
    [Tooltip("So viele Herzen kostet eine Berührung")]
    public int contactDamage = 1;

    [Header("Schwimmen")]
    [Tooltip("Zwischen den Angriffen schwimmt er so tief (Mitte unter der Oberfläche) hin und her – klein = obere Hälfte schaut raus")]
    public float lurkDepth = 0.4f;
    [Tooltip("Vor jedem Angriff taucht er so tief ab (Einheiten)")]
    public float swimDepth = 2.5f;
    [Tooltip("So lange dauert das Abtauchen")]
    public float diveTime = 0.25f;
    [Tooltip("Schwimm-Tempo (Einheiten pro Sekunde)")]
    public float swimSpeed = 7f;
    [Tooltip("Er schwimmt ruhig von einem Ende der Bühne zum anderen: so schnell (Einheiten pro Sekunde)")]
    public float patrolSpeed = 8f;
    [Tooltip("So sanft beschleunigt und bremst er (kleiner = gemächlicher)")]
    public float patrolAccel = 5f;
    [Tooltip("So früh vor dem Ende bremst er zum Umdrehen ab (Einheiten)")]
    public float patrolTurnDistance = 2.5f;
    [Tooltip("So weit vor dem Bühnenrand dreht er um (Einheiten)")]
    public float patrolMargin = 1f;
    [Tooltip("Beim Schwimmen spritzt es hinten an der Schwanzflosse: Tropfen pro Sekunde (bei vollem Tempo, 0 = aus)")]
    public float tailSplashRate = 14f;
    [Tooltip("Wo die Schwanzflosse ist, gemessen von seiner Mitte (wenn er nach links schaut, X also nach rechts)")]
    public Vector2 tailOffset = new Vector2(1.6f, 0f);
    [Tooltip("So hoch spritzen die Tropfen (Einheiten, min/max)")]
    public Vector2 tailSplashHeight = new Vector2(0.1f, 0.4f);
    [Tooltip("Beim Schwimmen schlängelt er sich leicht: so stark (Grad) und so schnell (mehr Tempo = schneller)")]
    public float swimWiggle = 3f;
    public float swimWiggleSpeed = 7f;
    [Range(0f, 0.4f), Tooltip("Jeder Angriff ist zufällig etwas schneller oder langsamer (0.1 = ±10 %) – wirkt weniger wie eine Maschine")]
    public float tempoVariation = 0.1f;
    [Tooltip("Hochsprung: so stark lehnt er sich beim Hoch- und Runterkommen in Laufrichtung (Grad)")]
    public float leapLean = 8f;
    [Tooltip("Nur im Test (Taste 5): so lange schwimmt er hin und her")]
    public Vector2 lurkTime = new Vector2(2f, 3f);

    [Header("Angriffs-Rhythmus")]
    [Tooltip("Pause zwischen zwei Angriffen (Sekunden, min/max) – da schwimmt er schnell hin und her")]
    public Vector2 attackCooldown = new Vector2(0.15f, 0.45f);
    [Tooltip("So viele Angriffe am Anfang des Kampfs (und nach dem Wütendwerden) kommen ohne Trefferfenster (kein Steg-/Blatt-Biss)")]
    public int noWindowAtStart = 2;
    [Tooltip("Hängt ein Angriff länger als so viele Sekunden (oder steht er so lange still), fängt er sicherheitshalber neu an")]
    public float stuckTimeout = 35f;
    [Range(0f, 1f), Tooltip("So oft hängt er direkt den nächsten Angriff dran (ganz ohne Pause)")]
    public float comboChance = 0.45f;
    [Range(0f, 1f), Tooltip("Schnapp, Strahl, Blatt-Biss: so genau setzt er unter der Ente an (0 = da, wo er gerade ist, 1 = genau unter ihr)")]
    public float aimAtDuck = 0.8f;
    [Tooltip("Etwas Zufall beim Ansetzen (Einheiten), damit man nicht stehen bleiben kann")]
    public float aimSpread = 1f;
    [Tooltip("So schnell schießt er unter Wasser zur Angriffsstelle (sein Schatten zeigt, wohin)")]
    public float rushSpeed = 16f;
    [Tooltip("Nach so vielen anderen Angriffen kommt ein Steg-Biss (min/max, nur wenn die Ente auf dem Steg steht)")]
    public Vector2Int biteEvery = new Vector2Int(3, 4);
    [Range(0f, 1f), Tooltip("Unter so viel Leben (Anteil) wird er wütend: alles schneller, kürzere Pausen")]
    public float angryBelow = 0.5f;
    [Tooltip("So viel schneller ist er dann (1.25 = 25 % schneller)")]
    public float angrySpeed = 1.25f;
    [Tooltip("So oft schnappt er hintereinander (min/max), jedes Mal an einer neuen Stelle")]
    public Vector2Int snapsInRow = new Vector2Int(2, 3);
    [Range(0f, 1f), Tooltip("Hochsprung-Serie: so oft fängt er auf der Seite an, die von der Ente WEG ist (läuft dann auf sie zu)")]
    public float leapFromFarSide = 0.3f;

    [Header("Schatten unter Wasser (wie beim Teich-Hecht)")]
    [Tooltip("Größe des Schattens: Breite und Höhe (Einheiten). Kleines Y = flach")]
    public Vector2 shadowSize = new Vector2(3f, 0.5f);
    [Range(3, 128), Tooltip("Wie viele Pixel breit der Schatten ist (klein = große Pixel, groß = viele feine Pixel)")]
    public int shadowPixels = 10;
    [Tooltip("Ab dieser Tiefe (Mitte unter der Oberfläche) ist der Schatten ganz da. Er blendet weich ein, " +
             "während der Hecht abtaucht – an der Oberfläche (Lurk Depth) ist er noch unsichtbar")]
    public float shadowShowDepth = 1f;
    [Tooltip("Höchstens so tief unter der Oberfläche (taucht er tiefer, bleibt der Schatten trotzdem sichtbar)")]
    public float shadowMaxDepth = 1.2f;
    [Range(0f, 1f), Tooltip("Wie deckend der Schatten ist")]
    public float shadowAlpha = 0.85f;
    [Range(0f, 1f), Tooltip("1 = bewegt sich genau wie die Wellen des Wassers, 0 = gar nicht")]
    public float shadowWaveFollow = 1f;
    [Tooltip("Schatten verschieben (Einheiten, wenn er nach links schaut)")]
    public Vector2 shadowOffset = Vector2.zero;
    [Tooltip("Schwimm-Welle: Der Schatten schlängelt sich wie ein schwimmender Fisch (Pixel hoch/runter, 0 = aus) und so schnell")]
    public float shadowSwimWave = 1f;
    public float shadowSwimSpeed = 7f;
    [Tooltip("Wabern wie unter Wasser: Zeilen verschieben sich seitlich (Pixel, 0 = aus) und so schnell")]
    public float shadowWobble = 1f;
    public float shadowWobbleSpeed = 4f;
    [Range(0f, 0.3f), Tooltip("Atmen: Der Schatten wird leicht größer und kleiner (0 = aus)")]
    public float shadowPulse = 0.05f;
    [Tooltip("Farbtöne von außen nach innen (wie beim PikeHazard)")]
    public ShadowTone[] shadowTones =
    {
        new ShadowTone { radius = 1f,    color = new Color(0.12f, 0.32f, 0.45f, 0.4f) },
        new ShadowTone { radius = 0.75f, color = new Color(0.06f, 0.2f, 0.33f, 0.65f) },
        new ShadowTone { radius = 0.45f, color = new Color(0.02f, 0.1f, 0.2f, 0.9f) },
    };

    [Header("Ente fällt ins Wasser")]
    [Tooltip("Fällt die Ente ins Wasser, taucht er ab, verschwindet und taucht unter ihr wieder auf. Vorwarnung vor diesem Schnapp " +
             "(der Schatten blendet unter ihr ein)")]
    public float waterSnapWarnTime = 1.3f;

    [Header("Angriff: Steg-Biss")]
    [Tooltip("Vorwarnung: so lange blubbert es vor dem Sprung")]
    public float biteWarnTime = 0.45f;
    [Tooltip("So lange braucht er aus dem Wasser bis zum höchsten Punkt (Animation StraightBite)")]
    public float biteRiseTime = 0.35f;
    [Tooltip("Ausholen: so hoch über der Biss-Stelle ist der höchste Punkt (Einheiten)")]
    public float biteWindUp = 1.2f;
    [Tooltip("So weit vor dem Steg (Richtung See) kommt er hoch (Einheiten)")]
    public float biteRiseDistance = 0.6f;
    [Tooltip("So lange bleibt er oben, bevor er zubeißt")]
    public float biteWindUpPause = 0.08f;
    [Tooltip("So schnell beißt er von oben zu (Sekunden)")]
    public float biteSnapTime = 0.12f;
    [Tooltip("So lange hängt er am Steg fest (= Zeit zum Draufhauen), danach reißt er das Stück ab")]
    public float stuckTime = 4.5f;
    [Tooltip("So oft muss man ihn am Steg treffen, damit er runterfällt (dann reißt er nichts ab). " +
             "Jeder Treffer davor zeigt kurz Hurt und macht einen Teil des Schadens")]
    public int pierHitsToDrop = 3;
    [Tooltip("So tief beißt er unter die Oberkante des Bretts")]
    public float biteDepth = 0.15f;
    [Tooltip("Lage des Hechts beim Feststecken und Rausreißen verschieben (Einheiten, X zum Steg hin, Y = höher/tiefer)")]
    public Vector2 biteBodyOffset = Vector2.zero;
    [Tooltip("Schaut er beim Steg-Biss in die falsche Richtung (weil die Bilder andersrum gezeichnet sind)? Dann anhaken")]
    public bool flipBiteFacing = false;
    [Tooltip("Wo sein Maul ist, gemessen von seiner Mitte, wenn er nach LINKS schaut (Einheiten). Mit \"Show Gizmos\" einstellen")]
    public Vector2 mouthOffset = new Vector2(-2.2f, 0.3f);
    [Tooltip("Nur so hoch über dem Steg zählt die Ente als \"auf dem Steg\" (darüber, z. B. auf den Blättern, beißt er nicht)")]
    public float pierReachHeight = 2.5f;
    [Tooltip("So lange er nach dem Rausreißen braucht, um abzutauchen")]
    public float tearTime = 0.7f;

    [Header("Angriff: Großer Sprung")]
    [Tooltip("Vorwarnung vor dem Sprung (es spritzt die ganze Zeit an der Absprungstelle)")]
    public float jumpWarnTime = 0.9f;
    [Tooltip("Dauer des Sprungs von einer Seite zur anderen")]
    public float jumpTime = 1.9f;
    [Tooltip("Höhe über dem Wasser: flacher Sprung (min, zum Drüberspringen) und hoher Sprung (max, zum Drunter-durch) – in einer Reihe abwechselnd")]
    public Vector2 jumpHeights = new Vector2(3f, 7f);
    [Tooltip("So weit bleiben Absprung und Landung von den Rändern der Bühne weg")]
    public float jumpMargin = 2f;
    [Range(0f, 1f), Tooltip("Wie stark sich Weite und Höhe nach der Ente richten (0 = gar nicht, 1 = höchster Punkt genau über ihr)")]
    public float jumpAim = 0.2f;
    [Tooltip("So weit springt er mindestens (Einheiten)")]
    public float jumpMinDistance = 6f;
    [Range(0f, 1f), Tooltip("Wie stark er sich im Flug in die Flugrichtung dreht (0 = bleibt flach liegen – dann kann man gut auf ihm landen)")]
    public float flightTilt = 0.25f;

    [Header("Angriff: Hochsprung-Serie (senkrecht hoch und runter, quer über die ganze Bühne)")]
    [Tooltip("Abstand zwischen zwei Hochsprüngen (Einheiten) – er springt so von der Seite der Ente bis ganz zur anderen Seite")]
    public float leapSpacing = 2.2f;
    [Tooltip("So hoch springt er (Einheiten über dem Wasser, nie aus dem Bild)")]
    public float leapHeight = 6f;
    [Tooltip("So lange dauert ein Sprung hoch und wieder runter (Sekunden)")]
    public float leapTime = 0.7f;
    [Tooltip("Vorwarnung vor dem ersten Sprung und vor jedem weiteren (Spritzer an der Stelle)")]
    public float leapWarnTime = 1f;
    public float leapNextWarnTime = 0.15f;
    [Tooltip("Beim Sprung treibt er so weit in Laufrichtung mit (Einheiten) – wirkt wie ein Delfin, der durchs Wasser hüpft")]
    public float leapDrift = 0.8f;
    [Tooltip("Eigene Sprungstellen: ein leeres Objekt mit leeren Kind-Objekten – an jedem Kind kommt er hoch (nur x zählt). " +
             "Er fängt an der Seite der Ente an und geht sie der Reihe nach durch. Leer = automatisch im Abstand Leap Spacing")]
    public Transform leapPoints;
    [Tooltip("So weit vom Bühnenrand fängt die Serie an bzw. hört auf (Einheiten). Steht dort ein Steg, springt er direkt daneben")]
    public float leapMargin = 0.5f;

    [Header("Zweite Hälfte (heftiger)")]
    [Range(0f, 1f), Tooltip("Ab so viel Leben (Anteil) wird er heftiger: er brüllt einmal, dann kommen Wellen, Strahl-Wischer, " +
                            "Blatt-Fressen und schnellerer Regen (0 = nie)")]
    public float phase2At = 0.5f;
    [Tooltip("Beim Wechsel: so lange tobt er (Wackeln, rot, Maul auf), dieser Brüll-Sound und diese Animation (Maul offen)")]
    public float roarTime = 1.2f;
    public Sfx roarSound;
    public string animRoar = "StraightBite";
    [Range(0f, 1f), Tooltip("Zweite Hälfte: so oft schnappt er direkt nach einem Großen Sprung noch unter der Ente zu (Combo)")]
    public float jumpSnapCombo = 0.4f;
    [Tooltip("Wellen-Platscher: wenn er zum Großen Sprung aus dem Wasser schießt, rollen zwei Wellen nach links und rechts über das Wasser")]
    public bool phase2Waves = true;
    [Tooltip("Tempo, Höhe und Breite der Wellen (Einheiten, Breite = da tut sie weh) – drüberspringen!")]
    public float waveSpeed = 5f;
    public float waveHeight = 1.2f;
    public float waveWidth = 0.8f;
    [Tooltip("So breit ist der Wasserberg im echten Wasser (braucht WaterRipple am Wasser – das Wasser selbst hebt sich)")]
    public float waveBodyWidth = 1.5f;
    [Range(0f, 1f), Tooltip("Strahl-Wischer: so oft wandert der Wasserstrahl quer über die Bühne, statt der Ente zu folgen")]
    public float sweepChance = 0.6f;
    [Tooltip("So schnell wandert er dabei (Einheiten pro Sekunde)")]
    public float sweepSpeed = 3f;
    [Tooltip("Blatt-Fressen: er reißt ein zufälliges Blatt ab, es fällt ins Wasser und ist weg. So viele bleiben mindestens übrig")]
    public int minLeavesLeft = 2;
    [Tooltip("So lange fällt er mit dem Blatt zurück ins Wasser")]
    public float leafEatFallTime = 0.7f;
    [Tooltip("Wasserstrahl: so viel länger spuckt er und so viel dichter folgt er der Ente (1.2 = 20 %)")]
    public float phase2SprayBoost = 1.2f;
    [Tooltip("Regen: so viel öfter und schneller fällt er (1.4 = 40 %), an denselben Stellen")]
    public float phase2RainSpeed = 1.4f;

    [Header("Angriff: Wasserstrahl")]
    [Tooltip("Vorwarnung: Schatten und Blasen unter der Ente")]
    public float sprayWarnTime = 0.5f;
    [Tooltip("So lange spuckt er")]
    public float sprayLength = 4.2f;
    [Tooltip("So träge wechselt er die Richtung, wenn er der Ente folgt (Sekunden bis Vollgas – größer = schießt weiter über sie hinaus, fairer)")]
    public float sprayFollowLag = 0.28f;
    [Tooltip("Höchsttempo beim Verfolgen (Einheiten pro Sekunde)")]
    public float sprayMaxSpeed = 10f;
    [Tooltip("Er bleibt nur ungefähr bei der Ente: so weit daneben zielt er höchstens (Einheiten)")]
    public float sprayAimOffset = 0.4f;
    [Tooltip("So oft wechselt dieser Versatz (Sekunden)")]
    public float sprayRetarget = 0.9f;
    [Tooltip("Auch die Spritzer der Fontäne tun weh (nicht nur die Säule)")]
    public bool jetSprayHurts = true;
    [Range(0.1f, 1f), Tooltip("Wie groß die Ente für die Spritzer ist (0.5 = nur die Mitte der Ente zählt, kleiner = leichter auszuweichen)")]
    public float jetSprayHitbox = 0.5f;
    [Tooltip("Mit dem Dash kommt man durch den Strahl und die Spritzer, ohne Schaden")]
    public bool dashThroughJet = true;
    [Tooltip("So hoch taucht er zum Spucken auf (Mitte über der Oberfläche)")]
    public float sprayRise = 0.5f;
    [Tooltip("Wo der Strahl rauskommt, gemessen von seiner Mitte (nach links schauend)")]
    public Vector2 jetOffset = new Vector2(0f, 1.2f);
    [Tooltip("So hoch ist die Fontäne (Einheiten)")]
    public float jetHeight = 10f;
    [Tooltip("So breit ist die Säule (Einheiten, auch die Trefferzone)")]
    public float jetWidth = 0.8f;
    [Tooltip("So schnell schießt das Wasser in der Säule hoch")]
    public float jetRiseSpeed = 22f;
    [Tooltip("Tropfen pro Sekunde (mehr = dichtere Säule)")]
    public float jetParticlesPerSecond = 220f;
    [Tooltip("Größe der Tropfen in der Säule und im Spritzer oben (Einheiten, min/max)")]
    public Vector2 jetColumnSize = new Vector2(0.35f, 0.6f);
    public Vector2 jetSpraySize = new Vector2(0.12f, 0.3f);
    [Tooltip("Spritzer oben: so weit zur Seite und so hoch fliegen die Tropfen (Einheiten pro Sekunde)")]
    public float jetSprayFan = 3.5f;
    public float jetSprayUp = 3f;
    [Tooltip("Schwerkraft der Spritzer-Tropfen")]
    public float jetGravity = 25f;
    [Tooltip("Spritzer fallen gerade runter, dicht neben der Säule, und wandern mit ihr mit (gut zum Durchdashen). Aus = fliegen frei zur Seite")]
    public bool jetSprayStraight = true;
    [Tooltip("So weit neben der Säulenmitte fallen die Tropfen dann (Einheiten)")]
    public float jetSprayWidth = 0.5f;
    [Tooltip("Farben der Tropfen (zufällig gemischt, z. B. Schaum, hellblau, dunkelblau wie dein Spritzer)")]
    public Color[] jetColors =
    {
        new Color(0.9f, 0.98f, 1f, 0.95f),
        new Color(0.48f, 0.75f, 0.84f, 0.95f),
        new Color(0.05f, 0.58f, 0.75f, 0.9f),
    };

    [Header("Angriff: Schnapp von unten")]
    [Tooltip("Vorwarnung: Schatten unter der Ente")]
    public float snapWarnTime = 0.45f;
    [Tooltip("So hoch schießt er über das Wasser")]
    public float snapHeight = 3f;
    [Tooltip("Dauer: hoch und wieder runter")]
    public float snapTime = 0.7f;

    [Header("Ganzer Kampf")]
    [Tooltip("Tempo des ganzen Kampfes (1 = normal, 1.2 = alles 20 % schneller)")]
    public float fightSpeed = 1f;
    [Tooltip("So oft springt er beim Großen Sprung hintereinander hin und her (min/max, jedes Mal zufällig)")]
    public Vector2Int jumpsInRow = new Vector2Int(1, 3);
    [Tooltip("So oft liegt der Große Sprung im Angriffs-Stapel (2 = doppelt so oft wie die anderen Angriffe)")]
    public int jumpBagCount = 2;
    [Tooltip("So viele Wasserstrahlen hintereinander (min/max)")]
    public Vector2Int spraysInRow = new Vector2Int(1, 2);

    [Header("Fontäne am Anfang und Wasser-Regen")]
    [Tooltip("Am Anfang des Kampfes schwimmt er in die Mitte und schießt eine riesige Fontäne nach oben, danach regnet es Wasserbrocken")]
    public bool openingFountain = true;
    [Tooltip("So lange spuckt er die große Fontäne und so viel höher ist sie als normal")]
    public float openingFountainTime = 1.5f;
    public float openingFountainHeight = 1.5f;
    [Tooltip("So lange regnet es danach (Sekunden). 0 = den ganzen Kampf lang. Er greift dabei weiter an")]
    public float rainTime = 20f;
    [Tooltip("So lange nach dem Ende des Regens macht er die Fontäne wieder (Sekunden, er schwimmt dafür in die Mitte)")]
    public float fountainAgainAfter = 4f;
    [Tooltip("Abstand zwischen zwei Brocken (Sekunden, min/max)")]
    public Vector2 rainInterval = new Vector2(0.6f, 1.4f);
    [Tooltip("Größe der Brocken (Einheiten, min/max) und wie schnell sie fallen (Schwerkraft)")]
    public Vector2 rainSize = new Vector2(0.4f, 0.7f);
    public float rainGravity = 10f;
    [Range(0f, 1f), Tooltip("So oft fällt ein Brocken in die Nähe der Ente (sonst irgendwo auf der Bühne)")]
    public float rainAim = 0.4f;
    [Tooltip("Eigene Regen-Stellen: ein leeres Objekt mit leeren Kind-Objekten – Tropfen fallen nur dort (nur x zählt). " +
             "Rain Aim wählt dann öfter die Stelle, die der Ente am nächsten ist. Leer = überall auf der Bühne")]
    public Transform rainPoints;
    [Tooltip("So weit streuen die Tropfen um eine Regen-Stelle (Einheiten)")]
    public float rainPointSpread = 0.3f;
    [Tooltip("Muster: der Regen wandert immer von links nach rechts (dann wieder von links). " +
             "Mit Regen-Stellen eine Stelle nach der anderen, sonst in Schritten über die Bühne. Rain Aim zählt dann nicht")]
    public bool rainLeftToRight = true;
    [Tooltip("Ohne Regen-Stellen: so weit rückt der Regen pro Brocken nach rechts (Einheiten)")]
    public float rainStep = 1.5f;
    [Tooltip("Statt einzelner großer Brocken fallen kleine Gruppen von Tropfen wie bei der Fontäne (Größe wie Jet Spray Size)")]
    public bool rainLikeJetSpray = false;
    [Tooltip("So viele Tropfen pro Gruppe (min/max) und so weit verteilt (Einheiten)")]
    public Vector2Int rainClusterCount = new Vector2Int(3, 6);
    public float rainClusterSpread = 0.4f;

    [Header("Treffer")]
    [Tooltip("Verwundbar ist er nur, wenn er im Steg festhängt oder in einem Blatt/einer Seerose zappelt. " +
             "Ein Treffer zieht ihn sofort unter Wasser und kostet ihn Max Health / diese Zahl – so viele Steg-Treffer braucht man")]
    public int windowsToWin = 7;
    [Range(0.1f, 1f), Tooltip("Ein Treffer im Blatt/in der Seerose bringt nur diesen Anteil davon")]
    public float smallWindowScale = 0.5f;
    [Tooltip("Die Ente kann nicht in ihn reinlaufen (z. B. durch den Satz nach vorne beim Picken) – sie wird sanft rausgeschoben")]
    public bool keepDuckOut = true;
    [Tooltip("Schnabel-Hiebe treffen etwas großzügiger als deine Collider: so viel Rand rundherum (Einheiten). " +
             "Nur zum Treffen – Schaden an der Ente machen weiter nur deine Collider")]
    public float hitPadding = 0.3f;
    [Tooltip("Am Steg festgebissen: so weit nach oben reicht die Trefffläche über ihn hinaus, damit man ihn vom Steg aus picken kann")]
    public float pierHitReachUp = 1.2f;
    [Tooltip("Auf den Kopf springen, während er festhängt: so stark prallt die Ente ab")]
    public float stompBounce = 12f;
    [Tooltip("Nach einem Treffer: so schnell zieht er sich unter Wasser (Sekunden)")]
    public float hitDropTime = 0.3f;
    [Tooltip("So viel Wut bekommt die Ente pro Treffer am Hecht (zusätzlich zur normalen Wut vom Picken; Wut-Leiste geht bis 100). " +
             "Braucht GiveRage im DuckController")]
    public float rageOnHit = 25f;
    [Tooltip("Auch wenn er NICHT festhängt, kann man ihn treffen, sobald er aus dem Wasser schaut – ganz normal wie jeden Gegner " +
             "(Schaden wie bei der Ente eingestellt: Pick, Sturzflug, Wut)")]
    public bool freeHits = true;
    [Tooltip("So lange zeigt er Hurt nach einem Treffer am Steg (auch kurz, bevor er mit Swim Away abzieht)")]
    public float hurtAnimTime = 0.35f;

    [Header("Verbeißen in Seerosen und Blättern")]
    [Range(0f, 1f), Tooltip("Schnapp unter einer Seerose/Plattform: so wahrscheinlich verbeißt er sich darin und hängt fest")]
    public float snapStickChance = 0.8f;
    [Tooltip("Wo sein Maul beim Schnapp ist (gemessen von seiner Mitte, Animation StraightBite)")]
    public Vector2 snapMouthOffset = new Vector2(0f, 1.5f);
    [Tooltip("StraightBite ist unten abgeschnitten: so viel vom unteren Bildrand bleibt beim Schnapp immer unter Wasser (Einheiten)")]
    public float straightBiteCut = 0.5f;
    [Tooltip("So lange hängt er in der Seerose bzw. im Blatt fest")]
    public float smallStuckTime = 2.5f;
    [Tooltip("Beim Hängen zappelt er: so stark (Grad) und so schnell")]
    public float hangWiggle = 2f;
    public float hangWiggleSpeed = 8f;
    [Tooltip("Das Blatt/die Seerose wackelt mit: so stark (Grad) und so schnell; beim Reinbeißen gibt es kurz nach")]
    public float leafWiggle = 1.5f;
    public float leafWiggleSpeed = 6f;
    public float leafDip = 0.06f;
    [Tooltip("Nur ein Sturzflug (Down-Dash) auf ihn zählt als Treffer – normales Draufspringen nicht")]
    public bool stompNeedsDownDash = true;
    [Tooltip("Während er zappelt, kann man ihn von oben anspringen: nach so vielen Bouncern fällt er ab (jeder Bouncer macht einen Teil des Schadens)")]
    public int hangBouncesToDrop = 3;
    [Tooltip("Beim Zappeln zählt auch das Landen auf dem Blatt direkt über ihm als Bouncer: so viel breiter als er ist dieser Bereich (Einheiten)")]
    public float hangStompWidth = 0.6f;

    [Header("Angriff: Blatt-Biss (springt hoch und beißt sich in Seerose/Blatt fest)")]
    [Tooltip("So hoch darf das Blatt höchstens über dem Wasser sein (Einheiten)")]
    public float leafMaxHeight = 7f;
    [Tooltip("So weit springt er über das Blatt hinaus, bevor er sich im Runterkommen festbeißt (Einheiten)")]
    public float leafJumpOver = 1f;
    [Tooltip("Vorwarnung, Dauer des Hochspringens und des Runterkommens")]
    public float leafWarnTime = 0.45f;
    public float leafRiseTime = 0.45f;
    public float leafDropTime = 0.2f;
    [Tooltip("Wo sein Maul in der OutofWater-Animation ist (gemessen von seiner Mitte, nach links schauend)")]
    public Vector2 leafMouthOffset = new Vector2(-0.6f, 1.3f);
    [Range(0.1f, 1f), Tooltip("In welchem Bereich des Blatts er zubeißt (0.4 = nur die mittleren 40 %, 1 = überall)")]
    public float leafBiteArea = 0.5f;
    [Tooltip("Weißes Aufblitzen bei Treffern (braucht das Material mit _FlashAmount wie bei der Kröte, sonst rotes Aufleuchten)")]
    public float flashTime = 0.12f;

    [Header("Steg-Stücke")]
    [Tooltip("Holzsplitter beim Rausreißen (leer = einfache braune Stückchen)")]
    public Sprite[] splinterSprites;
    public int splinterCount = 8;
    [Tooltip("Ausgefranstes Brett-Ende, das an die Bruchstelle gesetzt wird (leer = keins)")]
    public Sprite brokenEdgeSprite;
    [Tooltip("Verschiebung der Bruchkante (Einheiten)")]
    public Vector2 brokenEdgeOffset = Vector2.zero;
    [Tooltip("Spuckt das Brett unter Wasser im hohen Bogen wieder aus")]
    public bool spitPlank = true;

    [Header("Effekte")]
    [Tooltip("Spritzer-Effekt beim Ein- und Auftauchen (z. B. derselbe wie an der WaterZone). Leer = nur Wellen")]
    public GameObject splashEffect;
    [Tooltip("Tropfen, die beim Raus- und Reinspringen um ihn herum spritzen (bei vollem Platsch)")]
    public int splashDrops = 16;
    [Tooltip("Größe der Tropfen (Einheiten, min/max) und wie schnell sie hochfliegen (min/max)")]
    public Vector2 splashDropSize = new Vector2(0.1f, 0.28f);
    public Vector2 splashDropSpeed = new Vector2(4f, 10f);
    [Tooltip("Wellen an der vorderen Wasserkante auslösen, wenn er rein- oder rausspringt (aus = Kante bleibt ruhig, " +
             "weil er ja mitten im See springt)")]
    public bool makeWaves = false;
    [Range(2, 16), Tooltip("Tropfen, Spritzer und Blasen als Pixel: so viele Pixel breit (klein = pixeliger)")]
    public int dropPixels = 3;
    [Range(0.3f, 1.5f), Tooltip("Tempo aller Spritzer und Regen-Tropfen (1 = normal, 0.7 = langsamer, wie leicht in Zeitlupe – gleich hoch)")]
    public float dropSpeed = 0.75f;

    [Header("Spritzer vor dem Angriff (Vorwarnung, bevor er hochkommt)")]
    [Tooltip("So lange vor dem Hochkommen spritzt es (Sekunden, höchstens so lang wie die Vorwarnung des Angriffs, " +
             "z. B. Bite Warn Time)")]
    public float warnSplashTime = 0.45f;
    [Tooltip("Wie heftig es je nach Angriff vorher spritzt (1 = normal, 2 = doppelt so viele und hohe Spritzer)")]
    public float warnSnap = 0.8f;
    public float warnSpray = 1f;
    public float warnLeaf = 1.2f;
    public float warnBite = 1.3f;
    public float warnLeap = 1.6f;
    public float warnBigJump = 2f;
    [Tooltip("Tropfen pro Sekunde am Anfang und kurz vor dem Hochkommen (wird immer mehr)")]
    public Vector2 warnSplashRate = new Vector2(8f, 30f);
    [Tooltip("Verschieben (Einheiten): X seitlich, Y hoch/runter von der Wasserlinie")]
    public Vector2 warnSplashOffset = Vector2.zero;
    [Tooltip("Breite der Fläche, auf der es spritzt (Einheiten)")]
    public float warnSplashSpread = 1.6f;
    [Tooltip("So hoch fliegen die Tropfen (Einheiten über dem Wasser, min/max)")]
    public Vector2 warnSplashHeight = new Vector2(0.2f, 0.6f);
    [Tooltip("So weit fliegen sie zur Seite (Einheiten pro Sekunde)")]
    public float warnSplashSideways = 1.2f;
    [Tooltip("Schwerkraft der Tropfen (höher = fallen schneller zurück)")]
    public float warnSplashGravity = 20f;
    [Tooltip("Größe der Tropfen (Einheiten, min/max)")]
    public Vector2 warnSplashSize = new Vector2(0.08f, 0.2f);
    [Tooltip("Farben der Tropfen (zufällig gemischt, Alpha = Deckkraft)")]
    public Color[] warnSplashColors =
    {
        new Color(0.9f, 1f, 1f, 0.95f),
        new Color(0.6f, 0.85f, 0.95f, 0.9f),
        new Color(0.2f, 0.6f, 0.8f, 0.85f),
    };

    [Header("Lebensleiste")]
    public string bossName = "MR. PIKE";
    [Tooltip("Schrift. Leer = Standard-Schrift von TextMeshPro")]
    public TMP_FontAsset font;
    [Tooltip("Rahmen/Hintergrund und Füllung (leer = einfache Balken)")]
    public Sprite barBackground;
    public Sprite barFill;
    [Tooltip("Farbe hinter der Leiste, wenn kein Hintergrund-Bild drin ist (Alpha 0 = unsichtbar)")]
    public Color barBackColor = new Color(0f, 0f, 0f, 0f);
    [Tooltip("Farbe der Füllung, wenn kein eigenes Bild drin ist (mit eigenem Bild bleibt es in seinen Farben)")]
    public Color barColor = new Color(0.85f, 0.2f, 0.2f);
    [Tooltip("Größe und Abstand von oben (Pixel bei 1920x1080)")]
    public Vector2 barSize = new Vector2(900f, 28f);
    public float barTop = 70f;

    [Header("Ablauf")]
    [Tooltip("Beim Start läuft die Ente so lange von selbst nach rechts in die Arena (0 = aus). " +
             "Sie läuft aber mindestens, bis sie an der Entrance Wall vorbei ist")]
    public float entranceWalkTime = 0.8f;
    [Tooltip("Hier startet die Ente beim Reinlaufen (leeres Objekt links außerhalb des Bildes). " +
             "In der Szene bleibt die Ente da stehen, wo sie ist – sie wird erst beim Start hierher gesetzt")]
    public Transform entranceStart;
    [Tooltip("Unsichtbare Wand am linken Rand: ist beim Reinlaufen aus und geht an, sobald die Ente drin ist (dann kann sie nicht mehr raus)")]
    public Collider2D entranceWall;
    [Tooltip("Danach dauert es so lange, bis er angreift")]
    public float startDelay = 1.2f;
    [Tooltip("Nur wenn Exit After Win leer ist: diese Szene wird nach dem Sieg automatisch geladen. Leer = hierbleiben")]
    public string nextSceneName = "";
    [Tooltip("Großer Text in der Bildschirmmitte nach dem Sieg")]
    public string defeatText = "Mr. Pike wurde besiegt!";
    [Tooltip("Schrift, Größe, Farbe und Umriss des Sieg-Texts (Schrift leer = Schrift der Lebensleiste)")]
    public TMP_FontAsset defeatFont;
    public float defeatTextSize = 96f;
    public Color defeatTextColor = Color.white;
    [Range(0f, 1f)] public float defeatOutline = 0.2f;
    public Color defeatOutlineColor = Color.black;
    [Tooltip("Feines Verschieben des Sieg-Texts (Pixel bei 1920x1080, + = nach oben)")]
    public float defeatTextOffsetY = 80f;
    [Tooltip("So lange bleibt der Sieg-Text stehen, dann blendet er aus (Sekunden)")]
    public float defeatShowTime = 8f;
    [Tooltip("Wackeln des Sieg-Texts: Kippen (Grad), Pulsieren (0.04 = 4 %) und Tempo")]
    public float defeatWobbleAngle = 3f;
    public float defeatWobbleScale = 0.04f;
    public float defeatWobbleSpeed = 1.5f;
    [Tooltip("Danach kommt dieser Hinweis als kleine Meldung an der Seite (ohne Bild)")]
    public string continueText = "Gehe rechts weiter für Bewertung und Upgrades  >";
    [Tooltip("Ausgang: dein LevelEnd-Objekt (Walk Direction 1 = rechts, Next Scene Name = Upgrade-Szene) außerhalb des Bildes. " +
             "Ist bis zum Sieg aus, danach geht die Exit Wall auf und die Ente kann dort rauslaufen")]
    public GameObject exitAfterWin;
    [Tooltip("Unsichtbare Wand auf der Ausgangs-Seite (z. B. rechts): geht nach dem Sieg auf")]
    public Collider2D exitWall;
    [Tooltip("So lange treibt er nach dem Sieg auf dem Wasser, bevor der Sieg-Text kommt")]
    public float deathTime = 3f;
    [Tooltip("Besiegt: so lange zappelt er noch an der Stelle, bevor er untergeht")]
    public float deathWobbleTime = 1.2f;
    [Tooltip("Danach treibt er mit dem Bauch nach oben – so tief liegt er im Wasser (Einheiten, klein = mehr Bauch schaut raus)")]
    public float floatDepth = 0.25f;
    [Tooltip("So stark schaukelt und treibt er dann im Wasser (0 = liegt still, 1 = normal, 2 = stark)")]
    public float floatSway = 1f;

    [Header("Sounds")]
    [Tooltip("Kurz bevor er hochkommt (nicht schon beim ersten Blubbern) – so viele Sekunden vorher")]
    public Sfx warnSound;
    public float warnSoundLead = 0.25f;
    public Sfx jumpSound;
    public Sfx splashSound;
    public Sfx biteSound;
    public Sfx tearSound;
    public Sfx hitSound;
    public Sfx spraySound;
    public Sfx snapSound;
    [Tooltip("Beim Start der großen Fontäne")]
    public Sfx fountainSound;
    public Sfx deathSound;

    [Header("Musik nach dem Sieg")]
    [Tooltip("Läuft, sobald der Sieg-Text kommt (in Schleife). Die Kampfmusik hört schon beim Sieg sofort auf")]
    public AudioClip victoryMusic;
    [Range(0f, 1f), Tooltip("Lautstärke (mal der Musik-Lautstärke aus den Einstellungen) und Einblenden (Sekunden)")]
    public float victoryVolume = 0.6f;
    public float victoryFadeIn = 1f;
    [Tooltip("So lange blendet sie aus, wenn die Ente in den nächsten Raum läuft")]
    public float victoryFadeOut = 1.5f;

    [Header("Vibration (links, rechts, Sekunden)")]
    public Vector3 rumbleBite = new Vector3(0.6f, 0.3f, 0.2f);
    public Vector3 rumbleTear = new Vector3(0.8f, 0.5f, 0.3f);
    public Vector3 rumbleDeath = new Vector3(1f, 0.8f, 0.8f);

    [Header("Bühne")]
    [Tooltip("Er bleibt immer im Kamerabild: so viel Abstand hält er zu den Bildrändern (Einheiten)")]
    public float stageMargin = 1f;
    [Tooltip("Optional: eigene Grenzen (leere Objekte). Er schwimmt und springt nie links/rechts darüber hinaus")]
    public Transform stageLeftMarker;
    public Transform stageRightMarker;

    [Header("Test")]
    [Range(0.1f, 1f), Tooltip("Zeitlupe für das ganze Spiel (nur zum Testen, 1 = normal)")]
    public float testSlowMotion = 1f;
    [Tooltip("Nur auf Tastendruck: 1 = Steg-Biss, 2 = Großer Sprung, 3 = Wasserstrahl, 4 = Schnapp, 0 = Zufall,\n" +
             "5 = hin und her schwimmen, 6 = abtauchen und wieder hoch, 7 = Fontäne mit Regen, 8 = Blatt-Biss. Dazwischen wartet er an der Oberfläche")]
    public bool testManual = false;
    [Tooltip("Unten links anzeigen, was er gerade macht, Phase, Leben und Feststeck-Zeit")]
    public bool testShowInfo = false;
    [Tooltip("Immer diesen Angriff machen (Zufall = normaler Kampf)")]
    public Attack testAttack = Attack.Zufall;
    [Tooltip("Verliert kein Leben")]
    public bool immortal = false;
    [Tooltip("Maul, Strahl-Ursprung und Biss-Stellen in der Scene anzeigen")]
    public bool showGizmos = true;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    // Ein Steg: festes Stück + abbrechbare Stücke
    class Pier
    {
        public Transform root, fixedPiece;
        public readonly List<Transform> pieces = new List<Transform>(); // Stueck_1 (außen) zuerst
        public int side;                                                  // -1 = linker Steg, +1 = rechter
    }

    // Ein fliegendes Teilchen (Splitter, ausgespucktes Brett)
    class Debris
    {
        public Transform t;
        public SpriteRenderer sr;
        public Vector2 velocity;
        public float spin, life, age;
        public float gravity = 25f;
        public bool sinkInWater;   // fällt ins Wasser: Platsch und weg
        public float waterY = float.NaN; // eigene Wasserhöhe (sonst die des Hechts)
    }

    static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    Rigidbody2D rb;
    DuckController duck;
    Collider2D duckCollider;
    Transform visual, mouth;
    Vector3 visualScale = Vector3.one;
    readonly List<Pier> piers = new List<Pier>();
    readonly List<Debris> debris = new List<Debris>();
    MaterialPropertyBlock block;
    Sprite pixelSprite, circleSprite, dropSprite;
    int madeDropPixels;

    int health;
    bool dead, openingDone;
    bool vulnerable;           // steckt fest: kann getroffen werden
    bool dangerous;            // Berührung tut der Ente weh
    float stuckTimer, flashTimer;
    int facing = -1;           // -1 = schaut nach links (wie im Bild)
    int attacksSinceBite;
    int nextBiteAfter = 3;     // nach so vielen anderen Angriffen ist der Steg-Biss dran
    int attackStreak;          // so oft kam lastAttack gerade hintereinander
    bool windowThisAttack;     // im laufenden Angriff gab es ein Trefferfenster (Steg, Blatt, Seerose)
    bool lastHadWindow;        // im letzten Angriff gab es eins – dann jetzt keins (kein Fenster direkt nach dem anderen)
    float warnLead;            // so lange vor dem Hochkommen spritzt die Vorwarnung
    float warnStrength = 1f;   // wie heftig die Vorwarn-Spritzer sind (je nach Angriff)
    bool bigJumping;           // gerade im Großen Sprung (eigene, kleinere Schadensfläche)
    readonly List<Attack> attackBag = new List<Attack>();
    Attack lastAttack;
    string baseAnim = "Swim", shownAnim;
    readonly HashSet<string> missingAnims = new HashSet<string>();

    // Vorwarnung
    float warnX, warnTimer, warnSpawn;

    // Ein Wassertropfen der Fontäne: erst in der Säule hoch, oben als Spritzer weg
    class JetDrop
    {
        public SpriteRenderer sr;
        public Vector2 pos, velocity;
        public float size, offsetX;     // offsetX: Abstand zur Säulenmitte
        public bool active, spraying;
    }

    // Wasserstrahl
    readonly List<JetDrop> jetDrops = new List<JetDrop>();
    BoxCollider2D jetCollider;
    bool jetOn;                // spuckt gerade
    float jetOnTime;           // so lange spuckt er schon
    float jetSpawn;            // angesammelte Tropfen fürs nächste Bild
    float jetColumn;           // aktuelle Höhe der Säule

    // Unter Wasser: Maske ab der Oberfläche (dort ist der Hecht unsichtbar) + Pixel-Schatten
    SpriteMask waterMask;
    SpriteRenderer pikeShadow;
    Texture2D shadowTex;
    Color32[] shadowBuf;
    int shadowW, shadowH, shadowPad, madePixels;
    float madeRoundness, shadowAlphaNow;
    int ShadowSub = 6;         // feine Unterteilung pro grobem Pixel (für Wellen und das Abschneiden an der Wasserlinie)

    // Durch die Oberfläche gekommen? (für automatische Spritzer)
    bool wasAbove;
    float lastY;

    // Fontäne am Anfang und Wasser-Regen
    class RainDrop { public SpriteRenderer sr; public Vector2 pos, velocity; public float size; }
    class Wave { public float x, dir, y, t; }
    WaterRipple ripple;        // das Wasser, das sich bei den Wellen wirklich hebt
    readonly List<Wave> waves = new List<Wave>();
    bool phase2Started;        // Wechsel in die zweite Hälfte schon passiert (Brüllen)
    Transform eatenLeaf;       // Blatt, das er gerade abreißt (wird bei Abbruch sofort weggemacht)
    int windowBlock;           // so viele Angriffe noch ohne Trefferfenster (Anfang des Kampfs / nach dem Brüllen)
    bool leafEatNext;          // nach dem Brüllen kommt zuerst das Blatt-Fressen …
    bool jumpNext;             // … und dann gleich ein Großer Sprung mit Wellen
    float attackStart = -1f;   // seit wann der aktuelle Angriff läuft (-1 = keiner)
    float stillTimer;          // so lange bewegt er sich schon nicht
    Vector3 lastPos;
    readonly List<RainDrop> rain = new List<RainDrop>();
    float rainTimer, rainNext, sinceRainEnd;
    int rainSweepIndex = -1;          // Muster links → rechts: zuletzt benutzte Regen-Stelle
    float rainSweepX = float.MinValue; // Muster ohne Regen-Stellen: zuletzt benutzte Stelle
    float jetHeightMul = 1f;
    Vector2 jetAnchor;         // wo die Säule zuletzt war (die Tropfen bleiben dort, wenn er wegschwimmt)
    bool jetToSky;             // große Fontäne: Säule geht oben aus dem Bild, oben spritzt nichts zurück

    // Sprung auf den Kopf (die Collider des Hechts sind Trigger, die prüft die Ente beim Landen nicht)
    Collider2D[] myColliders;  // Körper-Collider (deine eigenen, ohne den Strahl)
    float lastDuckBottom;
    Rigidbody2D duckBody;
    float stompCooldown;
    float leafKick;            // 1 = Blatt federt gerade voll nach unten, 0 = ruhig
    bool windowHit;            // im letzten Trefferfenster getroffen: zieht sich sofort unter Wasser (gilt nur fürs Fenster selbst)
    bool pullingUnder;         // taucht gerade nach einem Treffer ab (tut dann nicht weh)
    int pierHits;              // so oft am Steg in diesem Biss getroffen
    float hurtTimer, hitCooldown;
    float lastHitTime = -10f;  // wann er zuletzt Schaden bekam (damit ein Sturzflug nicht doppelt zählt)
    bool hanging;              // Fenster im Blatt/in der Seerose (da zählen Bouncer einzeln)
    BoxCollider2D hitArea;     // etwas größere Fläche nur für Schnabel-Hiebe (macht keinen Schaden)
    int windowDamage, hangBounces;
    Collider2D hangLeaf;       // Blatt/Seerose, in dem er gerade hängt
    float lastDuckVy;
    bool lastDownDash;         // war die Ente im letzten Bild noch im Sturzflug? (beim Aufkommen endet er schon)
    int windowCapNow;          // Schadens-Grenze des aktuellen Trefferfensters

    // Hin und her schwimmen
    int patrolDir = -1;
    float patrolVel, tailSpawn;
    float wigglePhase;         // Schlängeln beim Schwimmen
    float tempo = 1f;          // zufälliges Tempo des aktuellen Angriffs (Tempo Variation)
    float fightStartTime;      // für die Bewertung
    int heartsAtStart;
    bool hideShadow;           // Schatten ausblenden (beim Verschwinden vor dem Schnapp auf die Ente)

    // Ente im Wasser
    Coroutine fightRoutine;
    bool tearing;              // reißt gerade ein Steg-Stück raus (nicht unterbrechen, Brett hängt im Maul)
    bool grabbing;
    float grabCooldown;


    // Test
    int heldKey = -1;          // gerade gehaltene Test-Taste (für die Erkennung des Drückens)
    int queuedKey = -1;        // gedrückte Taste, die noch nicht ausgeführt wurde
    TextMeshProUGUI infoLabel;
    string action = "";
    bool slowApplied;

    // Lebensleiste
    CanvasGroup barGroup;
    RectTransform barFillRect, barTrailRect;
    float barShown = 1f, barTrail = 1f, barAlpha;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Steckt er gerade fest (kann getroffen werden)?
    public bool IsVulnerable => vulnerable;

    // Ist er besiegt?
    public bool IsDead => dead;

    // IDamageSource: Berührung tut weh, wenn er angreift, festhängt oder ganz draußen ist
    // (beim normalen Schwimmen und beim Abtauchen nach einem Treffer nie)
    public bool CanDamagePlayer => !dead && !pullingUnder && (vulnerable || dangerous || OutOfWater) && !(jetOn && dashThroughJet && duck && duck.IsDashing) // durch den Strahl dashen
                                    && !(bigJumping && DuckLandsOnMe());                     // beim Großen Sprung kann man auf ihm landen
    public int ContactDamage => contactDamage;

    // IShielded: außer beim Festhängen prallt alles ab
    public bool IsShielded(Vector2 hitDirection) => dead || (vulnerable ? windowHit : !CanFreeHit);

    // Kann man ihn gerade außerhalb eines Trefferfensters treffen? (draußen, nicht gerade abtauchend)
    bool CanFreeHit => freeHits && !vulnerable && !dead && !pullingUnder && !grabbing && Exposed;

    // IHittable: Treffer nur beim Festhängen. Am Steg: kurz Hurt, nach Pier Hits To Drop fällt er runter.
    // Im Blatt/in der Seerose: lässt sofort los und zieht sich unter Wasser
    public bool TakeHit(int damage, Vector2 direction, float force)
    {
        if (dead || damage <= 0) return false;
        if (!vulnerable)
        {
            // freier Treffer: ganz normaler Schaden (wie die Ente zuschlägt), aufblitzen, er macht einfach weiter
            if (!CanFreeHit) return false;
            return Damage(damage);
        }
        if (hitCooldown > 0f) return false;
        if (vulnerable && windowHit) return false;           // dieses Fenster ist schon vorbei (er zieht sich gerade weg)
        hitCooldown = 0.2f;                                   // ein Hieb zählt nur einmal
        if (!hanging)
        {
            pierHits++;
            int needed = Mathf.Max(1, pierHitsToDrop);
            hurtTimer = hurtAnimTime;
            shownAnim = null;                                 // Hurt bei jedem Treffer von vorne
            if (pierHits < needed) return Damage(Mathf.Min(Mathf.Max(1, windowCapNow / needed), windowCapNow - windowDamage - 1));
        }
        windowHit = true;
        stuckTimer = 0f;
        return Damage(windowCapNow - windowDamage);
    }

    // Von oben angesprungen: am Steg ein normaler Treffer, beim Zappeln ein Bouncer (nach Hang Bounces To Drop fällt er ab)
    void StompHit()
    {
        if (!hanging) { TakeHit(1, Vector2.down, 1f); return; }
        hangBounces++;
        int needed = Mathf.Max(1, hangBouncesToDrop);
        if (hangBounces >= needed) { TakeHit(1, Vector2.down, 1f); return; }
        Damage(Mathf.Min(Mathf.Max(1, windowCapNow / needed), windowCapNow - windowDamage));
        leafKick = 1f;                                        // Blatt und Hecht federn kurz runter
    }

    // Schaden abziehen, Aufblitzen, Sound; true = besiegt
    bool Damage(int dmg)
    {
        if (dmg <= 0) return false;
        lastHitTime = Time.time;
        windowDamage += dmg;
        if (!immortal) health -= dmg;
        if (duck && rageOnHit > 0f) duck.GiveRage(rageOnHit);   // Treffer sind beim Boss selten: dafür gibt es mehr Wut
        SoundFX.Play(hitSound);
        flashTimer = flashTime;
        CameraFollow.Shake(0.15f, 0.15f);
        GameFeel.HitStop(0.06f);

        if (health <= 0)
        {
            StopAllCoroutines();
            StartCoroutine(Die());
            return true;
        }
        return false;
    }

    // IStunnable: Sturzflug auf ihn zählt wie ein normaler Treffer (über Check Stomp)
    public void Stun(float duration) { }

    // =====================================================================
    // Unity
    // =====================================================================

    // Teile suchen, Stege einlesen, Effekte und Lebensleiste bauen
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        if (!animator) animator = GetComponentInChildren<Animator>();
        if (!body) body = GetComponentInChildren<SpriteRenderer>();
        visual = body ? body.transform : transform;
        visualScale = new Vector3(Mathf.Abs(visual.localScale.x), visual.localScale.y, visual.localScale.z);
        block = new MaterialPropertyBlock();
        health = maxHealth;

        pixelSprite = MakeSprite(4, 4, (x, y) => Color.white);
        dropSprite = MakeDropSprite(dropPixels);
        circleSprite = MakeSprite(32, 32, (x, y) =>
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16f, 16f));
            return new Color(1f, 1f, 1f, Mathf.Clamp01(16f - d));
        });

        mouth = new GameObject("Maul").transform;
        mouth.SetParent(visual, false);

        if (!leftPier) { var go = GameObject.Find("Steg_Links"); if (go) leftPier = go.transform; }
        if (!rightPier) { var go = GameObject.Find("Steg_Rechts"); if (go) rightPier = go.transform; }
        AddPier(leftPier);
        AddPier(rightPier);
        if (piers.Count == 0) Debug.LogWarning(name + ": Kein Steg eingetragen (Left Pier / Right Pier) – der Steg-Biss geht so nicht.", this);
        BuildEffects();
        BuildBar();
    }

    // Ente und Wasser suchen, Einlauf starten
    void Start()
    {
        duck = FindFirstObjectByType<DuckController>();
        if (exitAfterWin) exitAfterWin.SetActive(false);          // Ausgang erst nach dem Sieg (sonst löst das Reinlaufen ihn aus)
        if (duck) { duckCollider = duck.GetComponent<Collider2D>(); duckBody = duck.GetComponent<Rigidbody2D>(); }
        var own = new List<Collider2D>();
        foreach (var c in GetComponentsInChildren<Collider2D>(true)) if (c != jetCollider && c != hitArea) own.Add(c);
        myColliders = own.ToArray();
        CheckColliderLayers();
        if (!water) water = FindWater();
        ripple = water ? water.GetComponent<WaterRipple>() : null;
        if (!water) Debug.LogWarning(name + ": Kein Wasser (WaterZone) gefunden.", this);
        if (testAttack != Attack.Zufall)
            Debug.LogWarning(name + ": Test Attack steht auf \"" + testAttack + "\" – er macht NUR diesen Angriff. Für den normalen Kampf auf \"Zufall\" stellen.", this);
        if (openingFountain)
        {
            // versteckt unter Wasser in der Mitte – kommt erst zur Fontäne hoch
            transform.position = new Vector3((StageLeft + StageRight) * 0.5f, SurfaceY - swimDepth - 0.6f, transform.position.z);
            hideShadow = true;
        }
        else transform.position = new Vector3(transform.position.x, SurfaceY - lurkDepth, transform.position.z);
        StartCoroutine(Entrance());
    }

    // Nach allen Bewegungen: Blickrichtung, Animation, Farbe, Effekte, Lebensleiste
    void LateUpdate()
    {
        float dt = Time.deltaTime;
        Watchdog(dt);
        visual.localScale = new Vector3(visualScale.x * (facing < 0 ? 1f : -1f), visualScale.y, visualScale.z);
        mouth.localPosition = new Vector3(mouthOffset.x / Mathf.Max(visualScale.x, 0.001f), mouthOffset.y / Mathf.Max(visualScale.y, 0.001f), 0f);

        if (hurtTimer > 0f) hurtTimer -= dt;
        if (hitCooldown > 0f) hitCooldown -= dt;
        PlayAnim(hurtTimer > 0f && !dead ? animHurt : baseAnim);
        if (animator) animator.speed = dead ? animator.speed : Speed;

        UpdateColor(dt);
        CheckSurfaceCrossing(dt);
        UpdateUnderwater();
        CheckDuckInWater(dt);
        UpdateWarning(dt);
        UpdateJet(dt);
        UpdateDebris(dt);
        UpdateRain(dt);
        UpdateWaves(dt);
        PushDuckOut();
        UpdateHitArea();
        if (rb) { rb.linearVelocity = Vector2.zero; rb.angularVelocity = 0f; } // Schläge der Ente dürfen ihn nicht verschieben
        CheckStomp(dt);
        UpdateBar(dt);
        UpdateTest();
    }

    // Zeitlupe beim Verlassen zurücksetzen
    void OnDisable()
    {
        if (slowApplied) Time.timeScale = 1f;
        slowApplied = false;
    }

    // =====================================================================
    // Ablauf
    // =====================================================================

    // Ente läuft in die Arena, Lebensleiste erscheint, dann geht der Kampf los
    IEnumerator Entrance()
    {
        if (duck && entranceWalkTime > 0f)
        {
            if (entranceWall) entranceWall.enabled = false;  // Tür auf
            if (entranceStart)
            {
                yield return null;                            // ein Bild warten, bis alle anderen Skripte gestartet sind
                // erst jetzt nach draußen setzen (Kamera und Hintergrund haben sich da schon eingerichtet)
                Vector3 p = duck.transform.position;
                duck.transform.position = new Vector3(entranceStart.position.x, entranceStart.position.y, p.z);
                if (duckBody) { duckBody.position = entranceStart.position; duckBody.linearVelocity = Vector2.zero; }
            }
            duck.SetInputLocked(true);
            duck.SetAutoWalk(1);
            yield return new WaitForSeconds(entranceWalkTime);
            // weiterlaufen, bis sie ganz rechts von der Wand ist
            float wallRight = entranceWall ? entranceWall.bounds.max.x : float.MinValue;
            for (float extra = 0f; duckCollider && duckCollider.bounds.min.x < wallRight + 0.1f && extra < 3f; extra += Time.deltaTime)
                yield return null;
            duck.SetAutoWalk(0);
            duck.SetInputLocked(false);
        }
        if (entranceWall) entranceWall.enabled = true;        // Tür zu
        barAlpha = 1f;
        fightStartTime = Time.time;
        heartsAtStart = duck ? duck.Hearts : 0;
        yield return new WaitForSeconds(startDelay);
        fightRoutine = StartCoroutine(Fight());
    }

    // Endlos: herumschwimmen, Angriff aussuchen, ausführen
    IEnumerator Fight()
    {
        // ganz am Anfang: große Fontäne in der Mitte, danach regnet es
        if (openingFountain && !openingDone)
        {
            windowBlock = noWindowAtStart;                    // die ersten Angriffe ohne Trefferfenster
            yield return OpeningFountain();
        }
        openingDone = true;

        while (!dead)
        {
            Pier pier = null;
            Attack attack = Attack.GrosserSprung;
            if (!phase2Started && phase2At > 0f && health <= maxHealth * phase2At)
            {
                phase2Started = true;
                yield return Phase2Roar();
                FillAttackBag();                              // ab jetzt mit Blatt-Fressen und mehr Sprüngen im Stapel
                leafEatNext = true;
                windowBlock = Mathf.Max(windowBlock, noWindowAtStart);
            }
            if (!testManual)
            {
                // kurze Pause (schnell hin und her schwimmen) – manchmal gar keine: Kombo
                action = "Schwimmt hin und her";
                patrolDir = facing;
                patrolVel = 0f;
                bool combo = testAttack == Attack.Zufall && Random.value < comboChance;
                float cooldown = combo ? 0f : Random.Range(attackCooldown.x, attackCooldown.y) / Speed * (Angry ? 0.6f : 1f);
                bool found = false;
                while (!dead && !found)
                {
                    PatrolStep();
                    cooldown -= Time.deltaTime;
                    if (cooldown <= 0f)
                        found = testAttack != Attack.Zufall ? PickTestAttack(out attack, out pier) : PickNextAttack(out attack, out pier);
                    if (!found) yield return null;
                }
            }
            else
            {
                // Test: an der Oberfläche auf der Stelle warten, bis eine Zahl gedrückt wird
                int key;
                while ((key = TakeQueuedKey()) < 0 && !dead)
                {
                    action = "Wartet auf eine Taste";
                    yield return null;
                    IdleStep();
                }
                if (key == 5) { yield return Lurk(); continue; }
                if (key == 6)
                {
                    action = "Abtauchen und wieder hoch";
                    yield return Dive();
                    yield return Wait(0.5f);
                    yield return MoveOver(new Vector2(transform.position.x, SurfaceY - lurkDepth), 0.5f);
                    continue;
                }
                attack = key == 0 ? RandomAttack() : key == 7 ? Attack.Fontaene : key == 8 ? Attack.BlattBiss : key == 9 ? Attack.Hochsprung : (Attack)key;
                pier = PierUnderDuck();
                if (attack == Attack.StegBiss && pier == null) pier = NearestPier();
            }
            attackStart = Time.time;
            yield return DoAttack(attack, pier);
            attackStart = -1f;
            tempo = 1f;
            lastHadWindow = windowThisAttack;                 // gab es gerade ein Trefferfenster? Dann als Nächstes keins
            windowThisAttack = false;
            if (windowBlock > 0) windowBlock--;
        }
    }

    // Nächster Angriff: der Reihe nach aus einem gemischten Stapel (nie zweimal derselbe hintereinander),
    // alle paar Angriffe ein Steg-Biss, nach dem Regen wieder die Fontäne
    bool PickNextAttack(out Attack attack, out Pier pier)
    {
        attack = Attack.GrosserSprung;
        pier = null;

        // Regen vorbei: Fontäne wieder
        if (openingFountain && rainTime > 0f && rainTimer <= 0f && sinceRainEnd >= fountainAgainAfter) { attack = Attack.Fontaene; return true; }

        // gerade wütend geworden: zuerst ein Blatt abreißen
        if (leafEatNext)
        {
            leafEatNext = false;
            jumpNext = true;                                  // danach gleich die Wellen zeigen
            if (PickLeafToEat()) { attack = Attack.BlattFressen; CountAttack(attack); return true; }
        }
        if (jumpNext)
        {
            jumpNext = false;
            attack = Attack.GrosserSprung;
            CountAttack(attack);
            return true;
        }

        // Steg-Biss, wenn er dran ist und die Ente auf dem Steg steht (nie direkt nach einem anderen Trefferfenster)
        if (attacksSinceBite >= nextBiteAfter && !WindowsBlocked)
        {
            pier = PierUnderDuck();
            if (pier != null)
            {
                attack = Attack.StegBiss;
                nextBiteAfter = Random.Range(biteEvery.x, Mathf.Max(biteEvery.x, biteEvery.y) + 1);
                CountAttack(attack);
                return true;
            }
        }

        // sonst der nächste aus dem Stapel
        for (int tries = 0; tries < 12; tries++)
        {
            if (attackBag.Count == 0) FillAttackBag();
            Attack a = attackBag[0];
            attackBag.RemoveAt(0);
            if (a == Attack.BlattBiss && (WindowsBlocked || float.IsNaN(LeafNearDuck()))) continue; // kein Blatt / gerade kein Fenster erlaubt
            if (a == Attack.BlattFressen && !PickLeafToEat()) continue;                          // kaum noch Blätter übrig
            if (a == Attack.Schnapp && !DuckNearWater()) continue;                              // Ente zu hoch: Karte überspringen (sonst gäbe es dauernd Strahl)
            a = FinalAttack(a);
            // Abwechslung: nie derselbe zweimal hintereinander – nur der Große Sprung (Wellen!) in der zweiten Hälfte bis zu zweimal
            if (a == lastAttack && attackStreak >= (a == Attack.GrosserSprung && Phase2 ? 2 : 1)) continue;
            attack = a;
            CountAttack(a);
            return true;
        }
        attack = FinalAttack(attack);
        CountAttack(attack);
        return true;
    }

    // Was er wirklich macht: Schnapp erreicht die Ente oben auf einer Plattform nicht – dann der Strahl
    Attack FinalAttack(Attack a) => a == Attack.Schnapp && !DuckNearWater() ? Attack.Wasserstrahl : a;

    // Mitzählen, wie oft derselbe Angriff hintereinander kam
    void CountAttack(Attack a)
    {
        attackStreak = a == lastAttack ? attackStreak + 1 : 1;
        lastAttack = a;
    }

    // Stapel neu mischen: Sprung, Strahl, Schnapp, Blatt-Biss, Hochsprung-Serie – der erste ist nie der letzte Angriff
    void FillAttackBag()
    {
        attackBag.Clear();
        for (int i = 0; i < Mathf.Max(1, jumpBagCount) + (Phase2 ? 2 : 0); i++) attackBag.Add(Attack.GrosserSprung); // zweite Hälfte: deutlich öfter (Wellen)
        attackBag.Add(Attack.Wasserstrahl);
        attackBag.Add(Attack.Schnapp);
        attackBag.Add(Attack.BlattBiss);
        attackBag.Add(Attack.Hochsprung);
        if (Phase2) attackBag.Add(Attack.BlattFressen);
        for (int i = attackBag.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (attackBag[i], attackBag[j]) = (attackBag[j], attackBag[i]);
        }
        if (attackBag[0] == lastAttack) { attackBag.RemoveAt(0); attackBag.Add(lastAttack); }
        // nie zweimal derselbe direkt hintereinander (z. B. zwei Sprung-Karten nebeneinander)
        for (int i = 1; i < attackBag.Count; i++)
        {
            if (attackBag[i] != attackBag[i - 1]) continue;
            for (int j = i + 1; j < attackBag.Count; j++)
                if (attackBag[j] != attackBag[i]) { (attackBag[i], attackBag[j]) = (attackBag[j], attackBag[i]); break; }
        }
    }

    // Wo setzt er an? Zwischen seiner Stelle und unter der Ente (Aim At Duck), etwas Zufall
    float AimX()
    {
        float x = Mathf.Lerp(transform.position.x, DuckX, aimAtDuck) + Random.Range(-aimSpread, aimSpread) * 0.5f;
        return BesidePiers(x);
    }

    // Nie unter dem Steg hochkommen – liegt x darunter, dann knapp daneben (auf der Bühne)
    float BesidePiers(float x)
    {
        foreach (var p in piers)
        {
            Bounds b = PierBounds(p);
            if (x <= b.min.x || x >= b.max.x) continue;
            float l = b.min.x - 0.8f, r = b.max.x + 0.8f;
            bool lOk = l >= StageLeft + patrolMargin, rOk = r <= StageRight - patrolMargin;
            x = lOk && (!rOk || x - l < r - x) ? l : r;     // die nähere Seite, die noch auf der Bühne liegt
        }
        return Mathf.Clamp(x, StageLeft + patrolMargin, StageRight - patrolMargin);
    }

    // Blatt/Seerose, das der Ente am nächsten ist (x, an dem eins über dem Wasser hängt), sonst NaN
    float LeafNearDuck()
    {
        float best = float.NaN, bestD = float.MaxValue;
        for (float x = StageLeft + patrolMargin; x <= StageRight - patrolMargin; x += 0.5f)
        {
            float d = Mathf.Abs(x - DuckX);
            if (d < bestD && LeafAbove(x)) { bestD = d; best = x; }
        }
        return best;
    }

    // Unter Wasser zur Angriffsstelle schießen (sein Schatten zeigt, wohin)
    IEnumerator RushTo(float x)
    {
        if (Mathf.Abs(x - transform.position.x) < 0.3f) yield break;
        if (transform.position.y > SurfaceY - swimDepth + 0.2f) yield return Dive();   // schon tief genug: gleich los
        baseAnim = animSwim;
        // anschwimmen, Vollgas, abbremsen (statt gleichmäßig wie eine Maschine), dabei leicht auf und ab
        float from = transform.position.x;
        float dist = Mathf.Abs(x - from);
        facing = x < from ? -1 : 1;
        float dur = dist / Mathf.Max(rushSpeed, 0.1f) * 1.5f + 0.1f;
        for (float t = 0f; t < 1f && !dead;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime * Speed / dur);
            float e = t * t * (3f - 2f * t);                  // weich rein, weich raus
            float bob = Mathf.Sin(t * Mathf.PI) * Mathf.Min(dist * 0.04f, 0.25f);
            transform.position = new Vector3(Mathf.Lerp(from, x, e), SurfaceY - swimDepth - bob, transform.position.z);
            SwimWiggle(Mathf.Sin(t * Mathf.PI) * 1.5f);       // in der Mitte am schnellsten = am meisten Schlängeln
            yield return null;
        }
        visual.localRotation = Quaternion.identity;
    }

    // Leichtes Schlängeln beim Schwimmen (amount 0 = steht, 1 = volles Tempo)
    void SwimWiggle(float amount)
    {
        if (swimWiggle <= 0f) return;
        wigglePhase += Time.deltaTime * swimWiggleSpeed * (0.5f + amount) * Speed;
        visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(wigglePhase) * swimWiggle * Mathf.Clamp01(amount));
    }

    // Test Attack: immer diesen Angriff, sobald die Pause vorbei ist
    bool PickTestAttack(out Attack attack, out Pier pier)
    {
        attack = testAttack;
        pier = PierUnderDuck();
        if (attack == Attack.StegBiss && pier == null) pier = NearestPier();
        if (attack == Attack.BlattBiss) return LeafAbove(transform.position.x); // erst, wenn er unter einem Blatt vorbeischwimmt
        return true;
    }

    // Zufälliger Angriff (Taste 0 im Test)
    Attack RandomAttack() => (Attack)Random.Range(1, 5);

    // Angriff ausführen
    IEnumerator DoAttack(Attack attack, Pier pier)
    {
        tempo = 1f + Random.Range(-tempoVariation, tempoVariation);   // jeder Angriff etwas anders schnell
        visual.localRotation = Quaternion.identity;                    // Schlängeln vom Schwimmen weg
        action = attack == Attack.StegBiss ? "Steg-Biss" : attack == Attack.GrosserSprung ? "Großer Sprung" :
                 attack == Attack.Wasserstrahl ? "Wasserstrahl" : "Schnapp";
        if (attack == Attack.Fontaene)
        {
            yield return OpeningFountain();
            yield break;
        }
        if (attack == Attack.BlattFressen)
        {
            action = "Blatt-Fressen";
            attacksSinceBite++;
            yield return LeafEatAttack();
            yield break;
        }
        if (attack == Attack.Hochsprung)
        {
            action = "Hochsprung-Serie";
            attacksSinceBite++;
            yield return LeapAttack();
            yield break;
        }
        if (attack == Attack.BlattBiss)
        {
            attacksSinceBite++;
            float leafX = testManual ? float.NaN : LeafNearDuck();
            if (!float.IsNaN(leafX)) yield return RushTo(leafX);
            yield return LeafBiteAttack();
            yield break;
        }
        if (attack == Attack.StegBiss && pier == null)
        {
            action = "Steg-Biss geht nicht: kein Steg gefunden (Left Pier / Right Pier eintragen)";
            yield return Wait(1f);
            yield break;
        }
        if (attack == Attack.StegBiss)
        {
            attacksSinceBite = 0;
            yield return BiteAttack(pier);
            yield break;
        }
        attacksSinceBite++;
        // Ente oben auf einer Plattform: Schnapp erreicht sie nicht – dann lieber der Strahl
        if (attack == Attack.Schnapp && !testManual) attack = FinalAttack(attack);
        if (!testManual && (attack == Attack.Schnapp || attack == Attack.Wasserstrahl)) yield return RushTo(AimX());
        if (attack == Attack.Wasserstrahl) yield return SprayAttack(Random.Range(spraysInRow.x, Mathf.Max(spraysInRow.x, spraysInRow.y) + 1));
        else if (attack == Attack.Schnapp)
        {
            int snaps = testManual ? 1 : Random.Range(snapsInRow.x, Mathf.Max(snapsInRow.x, snapsInRow.y) + 1);
            for (int i = 0; i < snaps && !dead; i++)
            {
                if (i > 0) yield return RushTo(AimX());
                yield return SnapAttack();
            }
        }
        else
        {
            yield return JumpAttack(Random.Range(jumpsInRow.x, Mathf.Max(jumpsInRow.x, jumpsInRow.y) + 1));
            // zweite Hälfte: manchmal direkt hinterher unter der Ente zuschnappen
            if (Phase2 && !dead && !testManual && DuckNearWater() && Random.value < jumpSnapCombo)
            {
                action = "Sprung + Schnapp!";
                yield return RushTo(AimX());
                yield return SnapAttack();
            }
        }
    }

    // Test (Taste 5): eine Weile hin und her schwimmen
    IEnumerator Lurk()
    {
        action = "Schwimmt hin und her";
        patrolDir = facing;
        patrolVel = 0f;
        float time = Random.Range(lurkTime.x, lurkTime.y);
        while (time > 0f && !dead)
        {
            time -= Time.deltaTime;
            PatrolStep();
            yield return null;
        }
    }

    // Ein Bild auf der Stelle an der Oberfläche bleiben (wippt mit den Wellen)
    void IdleStep()
    {
        baseAnim = animSwim;
        MoveTowards(new Vector2(transform.position.x, SurfaceY - lurkDepth + WaveHere()), swimSpeed * 0.5f);
    }

    // Ein Bild ruhig hin und her schwimmen: von Ende zu Ende, vor dem Umdrehen sanft abbremsen
    void PatrolStep()
    {
        baseAnim = animSwim;
        float x = transform.position.x;
        float left = StageLeft + patrolMargin, right = StageRight - patrolMargin;
        if (patrolDir > 0 && x >= right - 0.05f) patrolDir = -1;
        else if (patrolDir < 0 && x <= left + 0.05f) patrolDir = 1;
        float edge = patrolDir > 0 ? right : left;
        float slow = Mathf.Clamp(Mathf.Abs(edge - x) / Mathf.Max(patrolTurnDistance, 0.01f), 0.15f, 1f);
        float want = patrolDir * patrolSpeed * slow;
        patrolVel = Mathf.MoveTowards(patrolVel, want, patrolAccel * Speed * Time.deltaTime);
        float nx = Mathf.Clamp(x + patrolVel * Speed * Time.deltaTime, left - 0.1f, right + 0.1f);
        float ny = Mathf.MoveTowards(transform.position.y, SurfaceY - lurkDepth + WaveHere(), 3f * Time.deltaTime);
        transform.position = new Vector3(nx, ny, transform.position.z);
        if (Mathf.Abs(patrolVel) > 0.4f) facing = patrolVel < 0f ? -1 : 1; // erst bei echter Bewegung umdrehen (kein Zappeln)
        float amount = Mathf.Abs(patrolVel) / Mathf.Max(patrolSpeed, 0.01f);
        SwimWiggle(amount);
        TailSplash(amount);
    }

    // Hinten an der Schwanzflosse spritzt es beim Schwimmen (mehr, je schneller er ist)
    void TailSplash(float amount)
    {
        if (tailSplashRate <= 0f || amount <= 0.05f) return;
        tailSpawn += tailSplashRate * amount * Time.deltaTime;
        float surface = SurfaceY;
        while (tailSpawn >= 1f)
        {
            tailSpawn -= 1f;
            float x = transform.position.x + tailOffset.x * -facing + Random.Range(-0.15f, 0.15f);
            float y = surface + WaveAtX(x) + tailOffset.y;
            float h = Random.Range(tailSplashHeight.x, tailSplashHeight.y);
            SpawnDrop(new Vector2(x, y), new Vector2(facing * Random.Range(0.3f, 1.2f), Mathf.Sqrt(2f * 20f * Mathf.Max(h, 0f))),
                      Random.Range(splashDropSize.x, splashDropSize.y) * 0.7f, PickJetColor(), 20f, y);
        }
    }

    // An der Oberfläche schnell hinschwimmen (man sieht ihn), erst dort abtauchen
    IEnumerator ApproachAndDive(float x, float speedFactor)
    {
        yield return SwimTo(new Vector2(x, SurfaceY - lurkDepth), swimSpeed * speedFactor);
        yield return Dive();
    }

    // Vor einem Angriff abtauchen (kleiner Platsch mit dem Schwanz)
    IEnumerator Dive()
    {
        baseAnim = animSwim;
        Splash(transform.position.x, 0.5f);
        yield return MoveOver(new Vector2(transform.position.x, SurfaceY - swimDepth), diveTime);
    }

    // Am Anfang: in die Mitte, riesige Fontäne nach oben, danach regnet es Wasserbrocken
    IEnumerator OpeningFountain()
    {
        // in der Mitte auftauchen und eine riesige Fontäne nach oben schießen
        action = "Große Fontäne";
        float x = (StageLeft + StageRight) * 0.5f;
        if (!openingDone)
        {
            // erster Auftritt: war die ganze Zeit unsichtbar unter Wasser – Schatten taucht auf, es blubbert, dann kommt er hoch
            hideShadow = false;
            yield return RushTo(x);
            yield return Warn(x, 1f, false, 1.5f);
        }
        else yield return ApproachAndDive(x, 2.5f);
        baseAnim = animSpray;
        dangerous = true;
        SoundFX.Play(fountainSound);
        SoundFX.Play(spraySound);
        Rumble.Play(rumbleTear);
        yield return MoveOver(new Vector2(x, SurfaceY + sprayRise), 0.2f);
        jetHeightMul = Mathf.Max(openingFountainHeight, 0.1f);
        jetToSky = true;
        jetOn = true;
        jetOnTime = 0f;
        CameraFollow.Shake(0.25f, openingFountainTime);
        yield return Wait(openingFountainTime);

        // danach regnet es (0 = den ganzen Kampf)
        rainTimer = rainTime > 0f ? rainTime : float.MaxValue;
        rainNext = 0.6f;
        rainSweepIndex = -1; rainSweepX = float.MinValue;   // Muster fängt links an
        jetOn = false;
        yield return Wait(0.6f);                              // letzte Tropfen fliegen noch oben raus
        jetHeightMul = 1f;
        jetToSky = false;
        yield return MoveOver(new Vector2(x, SurfaceY - lurkDepth), 0.25f);
        dangerous = false;
        baseAnim = animSwim;
    }

    // Wasser-Regen: große Brocken fallen von oben; Berührung tut weh, am Boden/Wasser zerplatzen sie
    void UpdateRain(float dt)
    {
        if (rainTimer <= 0f) sinceRainEnd += dt;
        if (rainTimer > 0f && !dead)
        {
            rainTimer -= dt;
            if (rainTimer <= 0f) sinceRainEnd = 0f;
            rainNext -= dt;
            if (rainNext <= 0f)
            {
                rainNext = Random.Range(rainInterval.x, rainInterval.y) / (Phase2 ? Mathf.Max(phase2RainSpeed, 0.1f) : 1f);
                SpawnRainDrop();
            }
        }

        var cam = Camera.main;
        float bottom = cam ? cam.transform.position.y - cam.orthographicSize - 2f : SurfaceY - 10f;
        LayerMask ground = duck ? duck.groundLayer : (LayerMask)0;
        for (int i = rain.Count - 1; i >= 0; i--)
        {
            var r = rain[i];
            r.velocity.y -= rainGravity * Mathf.Clamp(dropSpeed, 0.1f, 2f) * (Phase2 ? phase2RainSpeed : 1f) * dt;
            r.pos += r.velocity * dt;
            r.sr.transform.position = new Vector3(r.pos.x, r.pos.y, 0f);
            // im Fallen leicht in die Länge gezogen
            float stretch = 1f + Mathf.Clamp01(-r.velocity.y / 15f) * 0.4f;
            r.sr.transform.localScale = new Vector3(r.size / stretch, r.size * stretch, 1f) / dropSprite.bounds.size.x;

            bool hitDuck = DuckTouches(r.pos, r.size * 0.45f) && !(dashThroughJet && duck.IsDashing);
            bool hitGround = Physics2D.OverlapCircle(r.pos, r.size * 0.3f, ground);
            bool inWater = r.pos.y < SurfaceY;
            if (hitDuck) duck.TakeDamage(contactDamage, r.pos, 0.8f);
            if (hitDuck || hitGround || inWater || r.pos.y < bottom)
            {
                if (r.pos.y >= bottom) BurstRain(r.pos, r.size, inWater);
                Destroy(r.sr.gameObject);
                rain.RemoveAt(i);
            }
        }
    }

    // Eine der eigenen Regen-Stellen: mit Rain Aim die nächste an der Ente, sonst irgendeine
    float PickRainPoint()
    {
        Transform best = rainPoints.GetChild(Random.Range(0, rainPoints.childCount));
        if (Random.value < rainAim)
        {
            float bestD = float.MaxValue;
            foreach (Transform c in rainPoints)
            {
                float d = Mathf.Abs(c.position.x - DuckX);
                if (d < bestD) { bestD = d; best = c; }
            }
        }
        return best.position.x;
    }

    // Einen Brocken oben über dem Bild starten (oft in der Nähe der Ente)
    void SpawnRainDrop()
    {
        var cam = Camera.main;
        float top = cam ? cam.transform.position.y + cam.orthographicSize + 0.5f : SurfaceY + 12f;
        float x;
        if (rainLeftToRight) x = NextRainSweepX();
        else if (rainPoints && rainPoints.childCount > 0) x = PickRainPoint() + Random.Range(-rainPointSpread, rainPointSpread);
        else
        {
            x = Random.value < rainAim ? DuckX + Random.Range(-3f, 3f) : Random.Range(StageLeft, StageRight);
            x = Mathf.Clamp(x, StageLeft, StageRight);
        }
        int n = rainLikeJetSpray ? Random.Range(rainClusterCount.x, Mathf.Max(rainClusterCount.x, rainClusterCount.y) + 1) : 1;
        for (int i = 0; i < n; i++)
        {
            var sr = new GameObject("Wasserbrocken").AddComponent<SpriteRenderer>();
            sr.sprite = dropSprite;
            sr.color = PickJetColor();
            CopySorting(sr, 3);
            Vector2 pos = new Vector2(x, top);
            float size = Random.Range(rainSize.x, rainSize.y);
            if (rainLikeJetSpray)
            {
                // kleine Tropfen wie aus der Fontäne, etwas verteilt und nacheinander
                pos += new Vector2(Random.Range(-rainClusterSpread, rainClusterSpread), Random.Range(0f, rainClusterSpread * 2f));
                size = Random.Range(jetSpraySize.x, jetSpraySize.y);
            }
            rain.Add(new RainDrop { sr = sr, pos = pos, velocity = Vector2.zero, size = size });
        }
    }

    // Muster links → rechts: nächste Stelle rechts von der letzten, am rechten Rand wieder links anfangen
    float NextRainSweepX()
    {
        bool points = rainPoints && rainPoints.childCount > 0;
        if (points)
        {
            var xs = new List<float>();
            foreach (Transform c in rainPoints) xs.Add(c.position.x);
            xs.Sort();
            rainSweepIndex = (rainSweepIndex + 1) % xs.Count;
            return xs[rainSweepIndex] + Random.Range(-rainPointSpread, rainPointSpread) * 0.5f;
        }
        rainSweepX = rainSweepX < StageLeft || rainSweepX + rainStep > StageRight ? StageLeft + 0.5f : rainSweepX + rainStep;
        return rainSweepX;
    }

    // Brocken zerplatzt in kleine Tropfen (im Wasser zusätzlich ein Platsch)
    void BurstRain(Vector2 p, float size, bool inWater)
    {
        if (inWater) Splash(p.x, 0.5f);
        int n = Mathf.RoundToInt(6 + size * 8f);
        for (int i = 0; i < n; i++)
            SpawnDrop(p, new Vector2(Random.Range(-3f, 3f), Random.Range(2f, 5f)),
                      Random.Range(splashDropSize.x, splashDropSize.y), PickJetColor(), 25f, p.y - 0.4f);
    }

    // Berührt etwas an Stelle p (mit Radius r) die Ente?
    bool DuckTouches(Vector2 p, float r)
    {
        if (!duck || !duckCollider || grabbing || !duck.enabled) return false;
        Bounds b = duckCollider.bounds;
        return p.x > b.min.x - r && p.x < b.max.x + r && p.y > b.min.y - r && p.y < b.max.y + r;
    }

    // Ente nicht in den feststeckenden Hecht reinlaufen lassen: seitlich rausschieben (nicht, wenn sie von oben kommt)
    void PushDuckOut()
    {
        if (!keepDuckOut || !vulnerable || dead || !duck || !duckCollider || !duckBody || myColliders == null) return;
        Bounds d = duckCollider.bounds;
        foreach (var c in myColliders)
        {
            if (!c || !c.enabled) continue;
            Bounds b = c.bounds;
            if (b.max.x <= d.min.x || b.min.x >= d.max.x || b.max.y <= d.min.y || b.min.y >= d.max.y) continue;
            if (d.min.y > b.center.y) continue;                 // steht/fällt von oben drauf: draufspringen erlaubt
            float side = d.center.x < b.center.x ? -1f : 1f;
            float overlap = side < 0f ? d.max.x - b.min.x : b.max.x - d.min.x;
            duckBody.position += new Vector2(side * overlap, 0f);
            var v = duckBody.linearVelocity;
            if (v.x * side < 0f) duckBody.linearVelocity = new Vector2(0f, v.y); // kein weiteres Reinlaufen
        }
    }

    // Liegen seine Collider auf einem Layer, den die Ente als Gegner kennt? Sonst trifft ihr Schnabel sie nicht –
    // dann auf den Layer von Mr. Pike selbst umstellen (nur der Layer, Form und Größe bleiben wie gebaut)
    void CheckColliderLayers()
    {
        if (!duck) return;
        int enemies = duck.enemyLayer.value;
        bool rootIsEnemy = (enemies & (1 << gameObject.layer)) != 0;
        foreach (var c in myColliders)
        {
            if (!c || (enemies & (1 << c.gameObject.layer)) != 0) continue;
            if (rootIsEnemy)
            {
                Debug.LogWarning(name + ": Collider auf \"" + c.gameObject.name + "\" lag auf einem Layer, den die Ente nicht als Gegner kennt – " +
                                 "auf den Layer von Mr. Pike umgestellt. Stell ihn am besten im Inspector selbst um.", c);
                c.gameObject.layer = gameObject.layer;
            }
            else Debug.LogWarning(name + ": Collider auf \"" + c.gameObject.name + "\" liegt nicht auf dem Gegner-Layer der Ente (Enemy Layer) – " +
                                  "so kann sie ihn nicht treffen. Stell Mr. Pike und seine Collider auf deinen Gegner-Layer.", c);
        }
    }

    // Trefffläche = deine Collider zusammen + Rand (am Steg nach oben verlängert), nur wenn er getroffen werden kann
    void UpdateHitArea()
    {
        if (!hitArea || myColliders == null) return;
        bool any = false;
        Bounds b = new Bounds(transform.position, Vector3.zero);
        foreach (var c in myColliders)
        {
            if (!c || !c.enabled) continue;
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        hitArea.enabled = any && !dead && (vulnerable ? !windowHit : CanFreeHit) && hitPadding >= 0f;
        if (!hitArea.enabled) return;
        b.Expand(hitPadding * 2f);
        if (vulnerable && !hanging) b.max = new Vector3(b.max.x, b.max.y + pierHitReachUp, b.max.z); // vom Steg aus erreichbar
        var t = hitArea.transform;
        t.position = new Vector3(b.center.x, b.center.y, transform.position.z);
        t.rotation = Quaternion.identity;
        t.localScale = Vector3.one;
        hitArea.offset = Vector2.zero;
        hitArea.size = new Vector2(b.size.x, b.size.y);
    }

    // Ente springt dem festhängenden Hecht auf den Kopf (normal oder Sturzflug): Treffer, Ente prallt ab
    void CheckStomp(float dt)
    {
        if (stompCooldown > 0f) stompCooldown -= dt;
        if (!duck || !duckCollider) return;
        Bounds d = duckCollider.bounds;
        float prevBottom = lastDuckBottom;
        lastDuckBottom = d.min.y;
        float vy = duckBody ? duckBody.linearVelocity.y : 0f;
        float vyBefore = lastDuckVy;
        lastDuckVy = vy;
        bool downDash = duck.IsDownDashing || lastDownDash;
        lastDownDash = duck.IsDownDashing;
        if (dead || stompCooldown > 0f || myColliders == null || (vulnerable ? windowHit : !CanFreeHit)) return;
        // nur beim Fallen / Sturzflug (auch im Bild, in dem die Ente gerade aufs Blatt aufkommt und schon steht)
        // normal draufspringen zählt nur beim Großen Sprung (sonst braucht es den Sturzflug)
        if (!downDash && ((stompNeedsDownDash && !bigJumping) || Mathf.Min(vy, vyBefore) > -0.5f)) return;
        // auch die Strecke seit dem letzten Bild prüfen (schneller Sturzflug fliegt sonst durch)
        float sweepTop = Mathf.Max(d.max.y, prevBottom + d.size.y);
        bool hit = false;
        foreach (var c in myColliders)
        {
            if (!c || !c.enabled) continue;
            Bounds b = c.bounds;
            if (b.max.x < d.min.x || b.min.x > d.max.x || b.max.y < d.min.y || b.min.y > sweepTop) continue;
            if (prevBottom < b.center.y && d.center.y < b.center.y) continue; // muss von oben kommen
            // ohne Sturzflug (Großer Sprung): nur echtes Landen zählt – die Füße waren im Bild davor über seiner Oberkante
            // und die Ente fällt wirklich. Seitlich gegenlaufen oder er springt von unten in sie rein = kein Treffer
            if (!downDash && (prevBottom < b.max.y - 0.25f || Mathf.Min(vy, vyBefore) > -2f)) continue;
            hit = true;
            break;
        }
        // hängt im Blatt: er ragt kaum raus – Landen auf dem Blatt direkt über ihm zählt auch
        if (!hit && hanging && hangLeaf)
        {
            float left = transform.position.x - hangStompWidth, right = transform.position.x + hangStompWidth;
            foreach (var c in myColliders)
            {
                if (!c || !c.enabled) continue;
                left = Mathf.Min(left, c.bounds.min.x - hangStompWidth);
                right = Mathf.Max(right, c.bounds.max.x + hangStompWidth);
            }
            // das ganze Blatt zählt (aber nicht mehr als ein Stück links und rechts von ihm, falls der Collider riesig ist)
            float px = transform.position.x;
            left = Mathf.Min(left, Mathf.Max(hangLeaf.bounds.min.x, px - 2.5f));
            right = Mathf.Max(right, Mathf.Min(hangLeaf.bounds.max.x, px + 2.5f));
            float top = hangLeaf.bounds.max.y + 0.4f;
            hit = d.max.x > left && d.min.x < right && d.min.y < top && sweepTop > transform.position.y
                  && prevBottom > transform.position.y;
        }
        if (!hit) return;
        stompCooldown = 0.3f;
        if (vulnerable) StompHit();
        else if (Time.time - lastHitTime > 0.15f) TakeHit(duck.downDashDamage, Vector2.down, 1f); // freier Treffer von oben (hat die Ente ihn nicht selbst schon gezählt)
        if (!dead) duck.Bounce(stompBounce);
    }

    // Kommt die Ente gerade von oben auf ihn drauf (fällt, Füße über seiner Mitte)?
    bool DuckLandsOnMe()
    {
        if (!duckCollider || !body) return false;
        Bounds d = duckCollider.bounds, b = body.bounds;
        float vy = duckBody ? duckBody.linearVelocity.y : 0f;
        return vy <= 0.5f && d.min.y > b.center.y && d.max.x > b.min.x && d.min.x < b.max.x;
    }

    // =====================================================================
    // Angriff: Steg-Biss
    // =====================================================================

    // Springt auf die Ente, verbeißt sich im Steg, steckt fest, reißt das Stück raus und taucht ab
    IEnumerator BiteAttack(Pier pier)
    {
        Transform piece = ChoosePiece(pier);
        Bounds b = PieceBounds(piece);
        int toCenter = -pier.side;
        int biteFacing = pier.side * (flipBiteFacing ? -1 : 1);
        facing = biteFacing;                                  // schaut zum Steg
        Vector2 bitePoint = new Vector2(b.center.x, b.max.y - biteDepth);
        Vector2 rootAtBite = bitePoint - MouthWorld(0f) + new Vector2(biteBodyOffset.x * pier.side, biteBodyOffset.y);
        Vector2 start = new Vector2(rootAtBite.x + toCenter * biteRiseDistance, SurfaceY - shadowShowDepth);

        // hinschwimmen und Vorwarnung
        yield return ApproachAndDive(start.x, 2f);
        facing = biteFacing;                                  // nach dem Hinschwimmen wieder zum Steg schauen
        yield return Warn(start.x, biteWarnTime, false, warnBite);

        // aus dem Wasser hoch, oben ausholen, dann von oben zubeißen (gefährlich)
        baseAnim = animBiteRise;
        dangerous = true;
        SoundFX.Play(jumpSound);
        yield return MoveOver(start, 0.15f);
        Vector2 apex = new Vector2(rootAtBite.x + toCenter * biteRiseDistance * 0.5f, rootAtBite.y + biteWindUp);
        for (float r = 0f; r < 1f && !dead;)
        {
            r = Mathf.Min(1f, r + Time.deltaTime * Speed / Mathf.Max(biteRiseTime, 0.01f));
            float q = 1f - Mathf.Pow(1f - r, 3f);               // schnell raus, oben abbremsen
            transform.position = Vector2.Lerp(start, apex, q);
            yield return null;
        }
        yield return Wait(biteWindUpPause);
        for (float r = 0f; r < 1f && !dead;)
        {
            r = Mathf.Min(1f, r + Time.deltaTime * Speed / Mathf.Max(biteSnapTime, 0.01f));
            transform.position = Vector2.Lerp(apex, rootAtBite, r * r); // immer schneller runter
            yield return null;
        }
        visual.localRotation = Quaternion.identity;
        transform.position = rootAtBite;

        // festbeißen
        baseAnim = animBiteStuck;
        SoundFX.Play(biteSound);
        CameraFollow.Shake(0.3f, 0.25f);
        Rumble.Play(rumbleBite);
        yield return Wait(0.12f);                             // der Biss selbst tut noch weh
        yield return StuckWindow(stuckTime, animBiteStuck, false, rootAtBite, biteFacing);
        if (windowHit || dead) yield break;                    // oft genug getroffen: ist runtergefallen, das Stück bleibt dran
        if (pierHits > 0)
        {
            // getroffen, aber nicht oft genug: zeigt sich kurz verletzt, dann reißt er trotzdem ab
            baseAnim = animHurt;
            yield return Wait(hurtAnimTime);
        }

        // rausreißen
        tearing = true;
        baseAnim = animTear;
        SoundFX.Play(tearSound);
        CameraFollow.Shake(0.35f, 0.3f);
        Rumble.Play(rumbleTear);
        Transform carried = null;
        if (piece != pier.fixedPiece)
        {
            carried = piece;
            TearOff(pier, piece, bitePoint);
        }

        // zurück ins Wasser
        Vector2 from = transform.position;
        Vector2 to = new Vector2(from.x + toCenter * 3f, SurfaceY - lurkDepth);
        float t = 0f, dur = tearTime;
        while (t < 1f)
        {
            t += Time.deltaTime * Speed / Mathf.Max(dur, 0.01f);
            float e = t * t;
            Vector2 p = Vector2.Lerp(from, to, e) + Vector2.up * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.8f;
            Vector2 v = p - (Vector2)transform.position;
            transform.position = p;
            facing = biteFacing;                              // beim Rausreißen weiter zum Steg schauen
            TiltAlong(v, 0.5f);
            yield return null;
        }
        visual.localRotation = Quaternion.identity;
        baseAnim = animSwim;

        // Brett wieder ausspucken (oder einfach verschwinden lassen)
        if (carried) ReleasePlank(carried, toCenter);
        tearing = false;
    }

    // =====================================================================
    // Angriff: Großer Sprung
    // =====================================================================

    // Springt im großen Bogen von einer Seite zur anderen (manchmal mehrmals hintereinander hin und her)
    IEnumerator JumpAttack(int count)
    {
        int firstHigh = Random.value < 0.5f ? 1 : 0;           // mal flach, mal hoch anfangen
        for (int i = 0; i < count && !dead; i++)
        {
            // von da, wo er gerade ist, quer rüber zur anderen Seite
            bool fromLeft = transform.position.x < (StageLeft + StageRight) * 0.5f;
            int dir = fromLeft ? 1 : -1;
            float startX = Mathf.Clamp(transform.position.x, StageLeft + jumpMargin, StageRight - jumpMargin);
            float farX = fromLeft ? StageRight - jumpMargin : StageLeft + jumpMargin;
            // Weite: höchster Punkt etwas Richtung Ente (nie über die Bühne hinaus, nie kürzer als das Minimum)
            float apexX = Mathf.Lerp((startX + farX) * 0.5f, DuckX, jumpAim);
            float endX = startX + dir * Mathf.Max(Mathf.Abs(2f * apexX - 2f * startX), jumpMinDistance);
            endX = fromLeft ? Mathf.Min(endX, farX) : Mathf.Max(endX, farX);
            // Höhe: abwechselnd flach (drüber springen) und hoch (drunter durch), nur leicht Richtung Ente,
            // damit er nicht genau auf Höhe der Ente fliegt – ausweichbar, aber man muss sich entscheiden
            bool high = (i + firstHigh) % 2 == 1;
            float baseHeight = (high ? jumpHeights.y : jumpHeights.x) + Random.Range(-0.4f, 0.4f);
            float duckHeight = duck ? duck.transform.position.y - SurfaceY + 1.5f : baseHeight;
            float height = Mathf.Lerp(baseHeight, duckHeight, jumpAim);
            height = Mathf.Min(Mathf.Max(height, jumpHeights.x), MaxJumpHeight());

            yield return SwimTo(new Vector2(startX, transform.position.y), swimSpeed);
            yield return Dive();
            facing = dir;                                     // nach dem Hinschwimmen in Sprungrichtung schauen
            yield return Warn(startX, jumpWarnTime, false, warnBigJump);

            baseAnim = animJump;
            dangerous = true;
            SoundFX.Play(jumpSound);
            if (Phase2 && phase2Waves) SpawnWaves(startX);       // zweite Hälfte: Wellen-Platscher beim Rausspringen
            Vector2 start = new Vector2(startX, SurfaceY - 0.5f);
            Vector2 end = new Vector2(endX, SurfaceY - 0.5f);

            // Bogen fliegen (festbeißen tut er sich nur von unten, beim Schnapp und Blatt-Biss)
            Vector2 control = (start + end) * 0.5f + Vector2.up * height * 2f;
            bigJumping = true;
            for (float t = 0f; t < 1f && !dead;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime * Speed / Mathf.Max(jumpTime, 0.01f));
                Vector2 p = (1f - t) * (1f - t) * start + 2f * (1f - t) * t * control + t * t * end;
                Vector2 v = 2f * (1f - t) * (control - start) + 2f * t * (end - control);
                transform.position = p;
                TiltAlong(v, flightTilt);
                yield return null;
            }
            bigJumping = false;
            visual.localRotation = Quaternion.identity;
            yield return SwimTo(new Vector2(endX, SurfaceY - lurkDepth), swimSpeed * 2f);
            dangerous = false;
            baseAnim = animSwim;
        }
    }

    // =====================================================================
    // Angriff: Hochsprung-Serie
    // =====================================================================

    // Von einem Rand zum anderen: an jeder Stelle senkrecht hochschießen, oben zuschnappen, aufrecht zurückfallen
    IEnumerator LeapAttack()
    {
        // von der Seite, auf der die Ente ist, bis ganz zur anderen Seite
        bool fromLeft = DuckX < (StageLeft + StageRight) * 0.5f;
        if (Random.value < leapFromFarSide) fromLeft = !fromLeft;     // manchmal von der anderen Seite auf die Ente zu
        int dir = fromLeft ? 1 : -1;
        float a = fromLeft ? StageLeft + leapMargin : StageRight - leapMargin;
        float b = fromLeft ? StageRight - leapMargin : StageLeft + leapMargin;
        var spots = OwnLeapSpots(fromLeft) ?? LeapSpots(a, b);

        for (int i = 0; i < spots.Count && !dead; i++)
        {
            float x = spots[i];
            yield return RushTo(x);
            facing = dir;
            if (i == 0) yield return Warn(x, leapWarnTime, false, warnLeap);   // erster Sprung: lange, heftige Ankündigung
            else yield return Warn(x, leapNextWarnTime, true, warnLeap * 0.6f);

            // kurz Anlauf nehmen (etwas tiefer), dann hochschießen und dabei in Laufrichtung treiben
            yield return MoveOver(new Vector2(x, SurfaceY - swimDepth - 0.3f), 0.1f);
            baseAnim = animLeap;
            dangerous = true;
            SoundFX.Play(jumpSound);
            Splash(x, 1f);
            float bottom = SurfaceY - 0.5f;
            float height = Mathf.Min(leapHeight, MaxJumpHeight());
            float x2 = Mathf.Clamp(x + dir * leapDrift, StageLeft, StageRight);
            bool snapped = false;
            for (float t = 0f; t < 1f && !dead;)
            {
                t = Mathf.Min(1f, t + Time.deltaTime * Speed / Mathf.Max(leapTime, 0.05f));
                float h = 4f * t * (1f - t);                  // Parabel: hoch, oben kurz stehen, runter
                transform.position = new Vector3(Mathf.Lerp(x, x2, t), bottom + height * h, transform.position.z);
                // hoch: in Laufrichtung gelehnt, oben gerade, runter: leicht zurück
                visual.localRotation = Quaternion.Euler(0f, 0f, -dir * leapLean * (1f - 2f * t));
                if (!snapped && t >= 0.5f) { snapped = true; SoundFX.Play(snapSound); }
                yield return null;
            }
            Splash(x2, 1f);
            dangerous = false;
            visual.localRotation = Quaternion.identity;
            baseAnim = animSwim;
            yield return MoveOver(new Vector2(x2, SurfaceY - swimDepth), 0.12f);
        }
        baseAnim = animSwim;
        yield return MoveOver(new Vector2(transform.position.x, SurfaceY - lurkDepth), 0.3f);
    }

    // Eigene Sprungstellen (Kinder von Leap Points), von der Seite der Ente aus sortiert; null = keine eingetragen
    List<float> OwnLeapSpots(bool fromLeft)
    {
        if (!leapPoints || leapPoints.childCount == 0) return null;
        var spots = new List<float>();
        foreach (Transform c in leapPoints) spots.Add(c.position.x);
        spots.Sort();
        if (!fromLeft) spots.Reverse();
        return spots;
    }

    // Sprungstellen von a nach b, gleichmäßig im Abstand Leap Spacing. Liegt ein Rand unter dem Steg,
    // fängt bzw. hört er direkt neben dem Steg auf. Jede Stelle ist ein echtes Stück weiter als die davor
    List<float> LeapSpots(float a, float b)
    {
        a = FreeFrom(a, b > a ? 1f : -1f);
        b = FreeFrom(b, a > b ? 1f : -1f);
        var spots = new List<float>();
        float step = Mathf.Max(leapSpacing, 1f);
        float dist = Mathf.Abs(b - a);
        float sign = b >= a ? 1f : -1f;
        int n = Mathf.Max(1, Mathf.RoundToInt(dist / step));
        for (int i = 0; i <= n; i++)
        {
            float jitter = i > 0 && i < n ? Random.Range(-0.25f, 0.25f) * step : 0f;   // nicht ganz gleichmäßig
            float x = BesidePiers(a + sign * (dist * i / n + jitter));  // falls mitten auf der Bühne ein Steg ist
            if (spots.Count > 0 && (x - spots[spots.Count - 1]) * sign < step * 0.6f) continue; // zu nah / zurück
            spots.Add(x);
        }
        return spots;
    }

    // Von x aus in Richtung dir die erste Stelle, die nicht unter einem Steg liegt
    float FreeFrom(float x, float dir)
    {
        for (int guard = 0; guard < 4; guard++)
        {
            bool moved = false;
            foreach (var p in piers)
            {
                Bounds pb = PierBounds(p);
                if (x <= pb.min.x || x >= pb.max.x) continue;
                x = dir > 0f ? pb.max.x + 0.8f : pb.min.x - 0.8f;
                moved = true;
            }
            if (!moved) break;
        }
        return x;
    }

    // =====================================================================
    // Zweite Hälfte: Brüllen, Wellen, Blatt-Fressen
    // =====================================================================

    // Wechsel in die zweite Hälfte: kommt hoch, tobt (Wackeln, rot), dann geht es heftiger weiter
    IEnumerator Phase2Roar()
    {
        action = "WIRD WÜTEND!";
        float x = BesidePiers((StageLeft + StageRight) * 0.5f);
        yield return RushTo(x);
        yield return MoveOver(new Vector2(x, SurfaceY - lurkDepth + 0.3f), 0.25f);
        SoundFX.Play(roarSound);
        baseAnim = animRoar;                                  // Maul auf
        shownAnim = null;
        Splash(x, 1.5f);
        CameraFollow.Shake(0.35f, roarTime);
        Rumble.Play(rumbleDeath);
        Vector2 hold = transform.position;
        for (float t = 0f; t < roarTime && !dead; t += Time.deltaTime)
        {
            flashTimer = flashTime;                           // blinkt die ganze Zeit rot
            visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 40f) * 6f);
            transform.position = hold + new Vector2(Mathf.Sin(t * 53f) * 0.05f, 0f);
            yield return null;
        }
        visual.localRotation = Quaternion.identity;
        baseAnim = animSwim;
        yield return MoveOver(new Vector2(x, SurfaceY - lurkDepth), 0.25f);
    }

    // Zwei Wellen bei x losschicken, nach links und nach rechts
    void SpawnWaves(float x)
    {
        waves.Add(new Wave { x = x, dir = -1f, y = SurfaceY });
        waves.Add(new Wave { x = x, dir = 1f, y = SurfaceY });
    }

    // Wellen rollen über das Wasser (das Wasser selbst hebt sich) und schwappen über die Stege, treffen die Ente, verschwinden am Bühnenrand
    void UpdateWaves(float dt)
    {
        for (int i = waves.Count - 1; i >= 0; i--)
        {
            var w = waves[i];
            w.x += w.dir * waveSpeed * dt;
            if (w.x < StageLeft - 1f || w.x > StageRight + 1f || dead)
            {
                if (ripple) ripple.ClearSurge(w);
                waves.RemoveAt(i);
                continue;
            }
            // über einem Steg schwappt sie auf die Bretter hoch, danach wieder runter aufs Wasser
            float ground = PierTopAt(w.x);
            w.y = Mathf.MoveTowards(w.y, ground, waveSpeed * 2f * dt);

            // das echte Wasser hebt sich zu einem Wellenberg (wächst am Anfang aus dem Wasser, schwappt leicht)
            w.t += dt;
            float grow = Mathf.Clamp01(w.t / 0.3f);
            float crest = waveHeight * grow * (1f + Mathf.Sin(w.t * 14f) * 0.06f);
            if (ripple) ripple.SetSurge(w, w.x, crest, waveBodyWidth, w.dir);

            // trifft die Ente (Dash geht durch)
            if (duckCollider && !(duck.IsDashing))
            {
                Bounds d = duckCollider.bounds;
                bool overlap = d.max.x > w.x - waveWidth * 0.5f && d.min.x < w.x + waveWidth * 0.5f &&
                               d.min.y < w.y + waveHeight * 0.8f && d.max.y > w.y - 0.5f;
                if (overlap) duck.TakeDamage(contactDamage, new Vector2(w.x - w.dir, w.y), 1f);
            }
        }
    }

    // Höhe, auf der eine Welle an Stelle x rollt: Oberkante des Stegs darüber, sonst die Wasseroberfläche
    float PierTopAt(float x)
    {
        float y = SurfaceY;
        foreach (var p in piers)
        {
            Bounds b = PierBounds(p);
            if (x > b.min.x && x < b.max.x) y = Mathf.Max(y, b.max.y);
        }
        return y;
    }

    // Liegt x unter einem Steg?
    bool UnderPier(float x)
    {
        foreach (var p in piers)
        {
            Bounds b = PierBounds(p);
            if (x > b.min.x && x < b.max.x) return true;
        }
        return false;
    }

    // Ein zufälliges Blatt zum Abreißen (nur wenn danach noch genug übrig sind), sonst null
    Collider2D PickLeafToEat()
    {
        var leaves = new List<Collider2D>();
        for (float x = StageLeft + patrolMargin; x <= StageRight - patrolMargin; x += 0.5f)
            if (FindLeafAbove(x, out Collider2D c) && c && c.enabled && !leaves.Contains(c)) leaves.Add(c);
        if (leaves.Count <= Mathf.Max(0, minLeavesLeft)) return null;
        return leaves[Random.Range(0, leaves.Count)];
    }

    // Blatt-Fressen: unter ein zufälliges Blatt, hochschießen, reinbeißen, mit dem Blatt zurück ins Wasser – das Blatt ist weg
    IEnumerator LeafEatAttack()
    {
        Collider2D leaf = PickLeafToEat();
        if (!leaf)
        {
            // keine Blätter mehr übrig: normaler Schnapp – aber unter der Ente, nie unter dem Steg
            yield return RushTo(AimX());
            yield return SnapAttack();
            yield break;
        }
        Bounds lb = leaf.bounds;
        float x = Mathf.Clamp(lb.center.x, StageLeft, StageRight);
        float top = LeafTopAt(leaf, x);
        facing = DuckX < x ? -1 : 1;
        Vector2 mouth = new Vector2(leafMouthOffset.x * (facing < 0 ? 1f : -1f), leafMouthOffset.y);

        yield return RushTo(x);
        yield return Warn(x, leafWarnTime, false, warnLeaf * 1.4f);

        // hoch bis übers Blatt
        baseAnim = animLeafBite;
        dangerous = true;
        SoundFX.Play(jumpSound);
        Splash(x, 1f);
        Vector2 from = transform.position;
        Vector2 apex = new Vector2(x, top + leafJumpOver * 0.5f) - mouth;
        for (float t = 0f; t < 1f && !dead;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime * Speed / Mathf.Max(leafRiseTime, 0.01f));
            transform.position = Vector2.Lerp(from, apex, 1f - (1f - t) * (1f - t) * (1f - t));
            yield return null;
        }
        if (dead) yield break;

        // abreißen: das Blatt ist ab jetzt kein Boden mehr
        Transform leafRoot = WobbleTarget(leaf, new Vector2(x, top));
        if (!leafRoot) leafRoot = leaf.transform;
        eatenLeaf = leafRoot;
        foreach (var c in leafRoot.GetComponentsInChildren<Collider2D>()) c.enabled = false;
        leaf.enabled = false;
        SoundFX.Play(biteSound);
        SoundFX.Play(tearSound);
        CameraFollow.Shake(0.25f, 0.25f);
        Rumble.Play(rumbleBite);

        // mit dem Blatt im Maul zurück ins Wasser, das Blatt dreht sich dabei weg
        Vector3 leafStart = leafRoot.position;
        Quaternion leafRot = leafRoot.rotation;
        Vector2 down = new Vector2(x, SurfaceY - swimDepth);
        float spin = Random.value < 0.5f ? -1f : 1f;
        for (float t = 0f; t < 1f && !dead;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime * Speed / Mathf.Max(leafEatFallTime, 0.01f));
            Vector2 p = Vector2.Lerp(apex, down, t * t);
            transform.position = p;
            leafRoot.position = leafStart + (Vector3)(p - apex);
            leafRoot.rotation = leafRot * Quaternion.Euler(0f, 0f, spin * 60f * t);
            yield return null;
        }
        Splash(x, 1.2f);
        leafRoot.gameObject.SetActive(false);
        eatenLeaf = null;
        dangerous = false;
        baseAnim = animSwim;
        yield return MoveOver(new Vector2(x, SurfaceY - lurkDepth), 0.3f);
    }

    // =====================================================================
    // Angriff: Wasserstrahl
    // =====================================================================

    // Taucht unter der Ente auf und spuckt einen Strahl nach oben, der langsam zur Ente schwenkt
    IEnumerator SprayAttack(int count)
    {
        for (int i = 0; i < count && !dead; i++)
        {
            float x = Mathf.Clamp(transform.position.x, StageLeft, StageRight); // da, wo er gerade ist
            yield return Dive();
            yield return Warn(x, sprayWarnTime, true, warnSpray);

            // auftauchen
            baseAnim = animSpray;
            dangerous = true;
            SoundFX.Play(spraySound);
            yield return MoveOver(new Vector2(x, SurfaceY + sprayRise), 0.2f);

            // spucken und schwenken
            jetOn = true;
            jetOnTime = 0f;
            float t = 0f, retarget = sprayRetarget, followVel = 0f;
            float aim = Random.Range(-sprayAimOffset, sprayAimOffset);
            // zweite Hälfte: manchmal wischt der Strahl quer über die Bühne (Richtung Ente los, am Rand/Steg umkehren)
            bool sweep = Phase2 && Random.value < sweepChance;
            float sweepDir = DuckX < transform.position.x ? -1f : 1f;
            if (sweep) action = "Strahl-Wischer";
            float boost = Phase2 ? Mathf.Max(phase2SprayBoost, 0.1f) : 1f;   // zweite Hälfte: länger und dichter dran
            while (t < sprayLength * boost && !dead)
            {
                t += Time.deltaTime * Speed;
                retarget -= Time.deltaTime;
                if (retarget <= 0f) { retarget = sprayRetarget; aim = Random.Range(-sprayAimOffset, sprayAimOffset); }
                float nx;
                if (sweep)
                {
                    nx = transform.position.x + sweepDir * sweepSpeed * Speed * Time.deltaTime;
                    if (nx < StageLeft + patrolMargin || nx > StageRight - patrolMargin || UnderPier(nx))
                    {
                        sweepDir = -sweepDir;
                        nx = transform.position.x;
                    }
                }
                else
                {
                    // folgt der Ente zügig, aber verzögert, und etwas daneben. Gezielt wird mit der Säule selbst
                    // (sie kommt aus dem Maul, nicht aus der Körpermitte) – sonst bleibt der Strahl kurz vor der Ente stehen
                    float jetShift = jetOffset.x * -facing;
                    float targetX = Mathf.Clamp(DuckX + aim - jetShift, StageLeft, StageRight);
                    // kein weiches Abbremsen kurz vor der Ente: er hält Tempo, schießt etwas drüber hinaus und dreht dann um
                    // (Spray Follow Lag = wie träge er die Richtung wechselt)
                    float dx = targetX - transform.position.x;
                    float maxV = sprayMaxSpeed * Speed * boost;
                    float wantV = Mathf.Abs(dx) > 0.05f ? Mathf.Sign(dx) * maxV : 0f;
                    followVel = Mathf.MoveTowards(followVel, wantV, maxV / Mathf.Max(sprayFollowLag, 0.01f) * Time.deltaTime);
                    nx = Mathf.Clamp(transform.position.x + followVel * Time.deltaTime, StageLeft, StageRight);
                }
                transform.position = new Vector3(nx, SurfaceY + sprayRise + WaveHere(), transform.position.z);
                yield return null;
            }

            // abtauchen (die letzten Tropfen steigen noch hoch und spritzen weg)
            jetOn = false;
            yield return Wait(0.2f);
            yield return MoveOver(new Vector2(transform.position.x, SurfaceY - lurkDepth), 0.25f);
            dangerous = false;
            baseAnim = animSwim;
        }
    }

    // =====================================================================
    // Angriff: Schnapp von unten
    // =====================================================================

    // Schatten unter der Ente, dann schießt er senkrecht hoch und fällt zurück
    IEnumerator SnapAttack()
    {
        yield return SnapAt(Mathf.Clamp(transform.position.x, StageLeft, StageRight), snapWarnTime); // da, wo er gerade ist
    }

    // Abtauchen, kurze Vorwarnung, dann senkrecht hochschnappen bei x
    IEnumerator SnapAt(float x, float warnTime, bool dive = true, bool longWarn = false)
    {
        if (dive) yield return Dive();
        // longWarn: es blubbert die ganze Vorwarnung lang und kräftiger (Ente im Wasser kann sonst kaum reagieren)
        yield return Warn(x, warnTime, !longWarn, longWarn ? Mathf.Max(warnSnap, 1.3f) : warnSnap);

        baseAnim = animSnap;
        dangerous = true;
        SoundFX.Play(snapSound);
        Vector2 low = new Vector2(x, SurfaceY - swimDepth), high = new Vector2(x, SurfaceY + snapHeight);

        // Ist über ihm eine Seerose/Plattform? Dann verbeißt er sich (meistens) darin
        LayerMask ground = duck ? duck.groundLayer : (LayerMask)0;
        var above = Physics2D.Raycast(new Vector2(x, SurfaceY - 0.3f), Vector2.up, snapHeight + snapMouthOffset.y + 0.5f, ground);
        bool stick = above.collider && !IsPierCollider(above.collider) && Random.value < snapStickChance // nie am Steg (der hat den Steg-Biss)
                     && !WindowsBlocked;                                                              // nicht direkt nach einem Trefferfenster
        float stickCenterY = stick ? above.point.y + 0.15f - snapMouthOffset.y : float.MaxValue;
        if (stick) baseAnim = animLilyHang;                    // kommt ganz raus: Bild mit ganzem Körper
        else
        {
            // StraightBite ist unten abgeschnitten gezeichnet: nur so weit hoch, dass die Schnittkante im Wasser bleibt
            float half = body && body.sprite ? body.sprite.bounds.size.y * visualScale.y * 0.5f : 1f;
            high.y = Mathf.Min(high.y, SurfaceY + half - straightBiteCut);
        }

        float t = 0f, dur = Mathf.Max(snapTime, 0.05f);
        while (t < 1f)
        {
            t += Time.deltaTime * Speed / dur;
            float k = Mathf.Clamp01(t);
            // schnell hoch (mit Ausbremsen oben), dann zurückfallen
            float h = k < 0.45f ? 1f - Mathf.Pow(1f - k / 0.45f, 3f) : 1f - Mathf.Pow((k - 0.45f) / 0.55f, 2f);
            Vector2 p = Vector2.LerpUnclamped(low, high, h);
            if (stick && k < 0.45f && p.y >= stickCenterY)
            {
                // festgebissen: hängt unter der Seerose
                Vector2 hold = new Vector2(x, stickCenterY);
                transform.position = hold;
                SoundFX.Play(biteSound);
                CameraFollow.Shake(0.2f, 0.2f);
                action = "Hängt in der Seerose fest!";
                yield return StuckWindow(smallStuckTime, animLilyHang, true, hold, facing, above.collider);
                if (dead) yield break;
                yield return BackIntoWater();
                dangerous = false;
                baseAnim = animSwim;
                yield break;
            }
            transform.position = p;
            yield return null;
        }
        dangerous = false;
        baseAnim = animSwim;
    }

    // =====================================================================
    // Angriff: Blatt-Biss
    // =====================================================================

    // Unter einer Seerose/einem Blatt: abtauchen, hochspringen (etwas höher als das Blatt), im Runterkommen festbeißen
    IEnumerator LeafBiteAttack()
    {
        float x = Mathf.Clamp(transform.position.x, StageLeft, StageRight);
        if (!FindLeafAbove(x, out Collider2D leaf))
        {
            // im Test ohne Blatt drüber: zum nächsten Blatt schwimmen geht nicht – stattdessen normaler Schnapp
            yield return SnapAttack();
            yield break;
        }
        Bounds lb = leaf.bounds;
        // eher in die Mitte des Blatts beißen (an den gebogenen Spitzen sieht es komisch aus)
        float range = lb.size.x * leafBiteArea * 0.5f;
        x = Mathf.Clamp(x, lb.center.x - range, lb.center.x + range);
        float top = LeafTopAt(leaf, x);                       // echte Oberkante genau an dieser Stelle
        facing = DuckX < x ? -1 : 1;
        Vector2 mouth = new Vector2(leafMouthOffset.x * (facing < 0 ? 1f : -1f), leafMouthOffset.y);

        yield return Dive();
        transform.position = new Vector3(x, transform.position.y, transform.position.z);
        yield return Warn(x, leafWarnTime, true, warnLeaf);

        // hoch: Maul ein Stück über das Blatt
        baseAnim = animLeafBite;
        dangerous = true;
        SoundFX.Play(jumpSound);
        Vector2 from = transform.position;
        Vector2 apex = new Vector2(x, top + leafJumpOver) - mouth;
        for (float t = 0f; t < 1f && !dead;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime * Speed / Mathf.Max(leafRiseTime, 0.01f));
            transform.position = Vector2.Lerp(from, apex, 1f - (1f - t) * (1f - t) * (1f - t)); // schnell raus, oben abbremsen
            yield return null;
        }

        // runter und reinbeißen
        Vector2 hold = new Vector2(x, top - biteDepth) - mouth;
        for (float t = 0f; t < 1f && !dead;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime * Speed / Mathf.Max(leafDropTime, 0.01f));
            transform.position = Vector2.Lerp(apex, hold, t * t);
            yield return null;
        }
        SoundFX.Play(biteSound);
        CameraFollow.Shake(0.2f, 0.2f);
        Rumble.Play(rumbleBite);
        action = "Hängt im Blatt fest!";
        yield return StuckWindow(smallStuckTime, animLilyHang, true, hold, facing, leaf);
        if (dead) yield break;
        yield return BackIntoWater();
        dangerous = false;
        baseAnim = animSwim;
    }

    // Oberkante eines Blatts genau an Stelle x (Blätter sind gebogen – die Mitte liegt tiefer als die Spitzen)
    float LeafTopAt(Collider2D leaf, float x)
    {
        LayerMask ground = duck ? duck.groundLayer : (LayerMask)0;
        Bounds b = leaf.bounds;
        var hits = Physics2D.RaycastAll(new Vector2(x, b.max.y + 0.5f), Vector2.down, b.size.y + 1f, ground);
        foreach (var h in hits) if (h.collider == leaf) return h.point.y;
        return b.max.y;
    }

    // Ist über x eine Seerose/ein Blatt (kein Steg) in Reichweite?
    bool LeafAbove(float x) => FindLeafAbove(x, out _);

    // Erste Plattform über x, die nicht zu einem Steg gehört
    bool FindLeafAbove(float x, out Collider2D leaf)
    {
        leaf = null;
        LayerMask ground = duck ? duck.groundLayer : (LayerMask)0;
        var hits = Physics2D.RaycastAll(new Vector2(x, SurfaceY - 0.3f), Vector2.up, leafMaxHeight, ground);
        foreach (var h in hits)
        {
            if (!h.collider || IsPierCollider(h.collider)) continue;
            leaf = h.collider;
            return true;
        }
        return false;
    }

    // Gehört der Collider zu einem Steg?
    bool IsPierCollider(Collider2D c)
    {
        foreach (var p in piers) if (p.root && c.transform.IsChildOf(p.root)) return true;
        // auch Steg-Stücke, die nicht unter Left/Right Pier hängen (am Namen "Steg" oder "Bridge" erkannt)
        for (Transform t = c.transform; t; t = t.parent)
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("steg") || n.Contains("bridge")) return true;
        }
        return false;
    }

    // =====================================================================
    // Bewegung
    // =====================================================================

    // Unter Wasser zu einem Punkt schwimmen (schaut in Schwimmrichtung)
    IEnumerator SwimTo(Vector2 target, float speed)
    {
        baseAnim = animSwim;
        float maxTime = Vector2.Distance(transform.position, target) / Mathf.Max(speed * 0.35f * Speed, 0.1f) + 1f; // nie ewig
        for (float t = 0f; !dead && ((Vector2)transform.position - target).sqrMagnitude > 0.01f && t < maxTime; t += Time.deltaTime)
        {
            MoveTowards(target, speed);
            yield return null;
        }
    }

    // In time Sekunden gleichmäßig zu einem Punkt (z. B. Auftauchen)
    IEnumerator MoveOver(Vector2 target, float time)
    {
        Vector2 from = transform.position;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime * Speed / Mathf.Max(time, 0.01f);
            float k = Mathf.Clamp01(t);
            transform.position = Vector2.Lerp(from, target, k * k * (3f - 2f * k));   // weich anfahren und abbremsen
            yield return null;
        }
    }

    // Ein Stück in Richtung Ziel schwimmen, Blickrichtung anpassen
    void MoveTowards(Vector2 target, float speed)
    {
        Vector2 p = transform.position;
        // kurz vor dem Ziel abbremsen (aber nie ganz langsam), damit er nicht wie auf Schienen ankommt
        float dist = Vector2.Distance(p, target);
        float slow = Mathf.Clamp(dist / 1.2f, 0.35f, 1f);
        Vector2 n = Vector2.MoveTowards(p, target, speed * slow * Speed * Time.deltaTime);
        if (Mathf.Abs(n.x - p.x) > 0.001f) facing = n.x < p.x ? -1 : 1;
        transform.position = new Vector3(n.x, n.y, transform.position.z);
        if (baseAnim == animSwim) SwimWiggle(slow);
    }

    // Bild in Flugrichtung drehen (amount 0 = gar nicht, 1 = genau)
    void TiltAlong(Vector2 v, float amount)
    {
        if (v.sqrMagnitude < 0.0001f) return;
        float angle = facing < 0 ? -Mathf.Atan2(v.y, -v.x) : Mathf.Atan2(v.y, v.x);
        visual.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg * amount);
    }

    // Warten (bei höherem Fight Speed kürzer)
    IEnumerator Wait(float seconds)
    {
        float t = seconds / Speed;
        while (t > 0f) { t -= Time.deltaTime; yield return null; }
    }

    // =====================================================================
    // Steg
    // =====================================================================

    // Steg einlesen: Objekte "Fest" und "Stueck_1..n" (auch tiefer verschachtelt).
    // Gibt es die nicht, zählt jedes Kind mit Collider als Stück – und sonst der ganze Steg als festes Stück
    void AddPier(Transform root)
    {
        if (!root) return;
        var pier = new Pier { root = root };
        var found = new List<(int n, Transform t)>();
        foreach (var c in root.GetComponentsInChildren<Transform>(true))
        {
            if (c == root) continue;
            string n = c.name.ToLowerInvariant().Replace(" ", "");
            if (n.StartsWith("fest")) { if (!pier.fixedPiece) pier.fixedPiece = c; }
            else if (n.StartsWith("stueck") || n.StartsWith("stück") || n.StartsWith("stuck"))
            {
                int.TryParse(System.Text.RegularExpressions.Regex.Match(n, @"\d+").Value, out int num);
                found.Add((num, c));
            }
        }
        found.Sort((a, b) => a.n.CompareTo(b.n));
        foreach (var f in found) pier.pieces.Add(f.t);

        if (!pier.fixedPiece && pier.pieces.Count == 0)
        {
            foreach (Transform c in root) if (c.GetComponentInChildren<Collider2D>()) pier.pieces.Add(c);
            if (pier.pieces.Count == 0) pier.fixedPiece = root;
            Debug.LogWarning(name + ": Im Steg \"" + root.name + "\" gibt es keine Teile \"Fest\" / \"Stueck_1\" ... – " +
                             (pier.pieces.Count > 0 ? "jedes Kind mit Collider zählt jetzt als Stück." : "der ganze Steg zählt als festes Stück (nichts bricht ab)."), root);
        }
        piers.Add(pier);
    }

    // Seiten der Stege festlegen: links = -1, rechts = +1
    void UpdatePierSides()
    {
        if (piers.Count >= 2)
        {
            // zwei Stege: der weiter links liegende ist der linke (egal wie groß das Wasser ist)
            float a = PierBounds(piers[0]).center.x, b = PierBounds(piers[1]).center.x;
            piers[0].side = a <= b ? -1 : 1;
            piers[1].side = -piers[0].side;
            return;
        }
        // nur ein Steg: mit der Mitte der Bühne (Kamerabild) vergleichen
        float mid = (StageLeft + StageRight) * 0.5f;
        foreach (var p in piers) p.side = PierBounds(p).center.x < mid ? -1 : 1;
    }

    // Auf welchem Steg steht die Ente gerade? (null = auf keinem, z. B. oben auf den Blättern)
    Pier PierUnderDuck()
    {
        if (!duck || duck.IsSwimming) return null;
        UpdatePierSides();
        Vector2 d = duck.transform.position;
        foreach (var p in piers)
        {
            Bounds b = PierBounds(p);
            if (d.x > b.min.x - 0.5f && d.x < b.max.x + 0.5f && d.y < b.max.y + pierReachHeight) return p;
        }
        return null;
    }

    // Nächster Steg zur Ente (für den Test-Modus)
    Pier NearestPier()
    {
        UpdatePierSides();
        Pier best = null;
        float bestD = float.MaxValue;
        foreach (var p in piers)
        {
            float dist = Mathf.Abs(PierBounds(p).center.x - DuckX);
            if (dist < bestD) { bestD = dist; best = p; }
        }
        return best;
    }

    // Welches Stück wird gebissen: das zur Seemitte zuerst, das am Bildrand zuletzt (keins mehr übrig = das feste)
    Transform ChoosePiece(Pier pier)
    {
        // immer das Stück zur Seemitte zuerst, das am Bildrand zuletzt – egal wie die Stücke heißen
        Transform best = null;
        float bestX = float.MinValue;
        foreach (var p in pier.pieces)
        {
            if (!p) continue;
            float x = -PieceBounds(p).center.x * pier.side; // linker Steg: weiter rechts zuerst, rechter Steg: weiter links zuerst
            if (x > bestX) { bestX = x; best = p; }
        }
        return best ? best : pier.fixedPiece;
    }

    // Stück aus dem Steg lösen, ans Maul hängen, Splitter fliegen lassen, Bruchkanten setzen
    void TearOff(Pier pier, Transform piece, Vector2 bitePoint)
    {
        Bounds removed = PieceBounds(piece);
        pier.pieces.Remove(piece);
        foreach (var c in piece.GetComponentsInChildren<Collider2D>()) c.enabled = false;
        piece.SetParent(mouth, true);

        // Splitter
        for (int i = 0; i < splinterCount; i++)
        {
            var go = new GameObject("Splitter");
            var sr = go.AddComponent<SpriteRenderer>();
            bool own = splinterSprites != null && splinterSprites.Length > 0;
            sr.sprite = own ? splinterSprites[Random.Range(0, splinterSprites.Length)] : pixelSprite;
            sr.color = own ? Color.white : new Color(0.45f, 0.29f, 0.16f);
            CopySorting(sr, 2);
            go.transform.position = (Vector3)(bitePoint + Random.insideUnitCircle * 0.4f);
            go.transform.localScale = own ? Vector3.one : new Vector3(Random.Range(0.15f, 0.35f), Random.Range(0.06f, 0.12f), 1f);
            debris.Add(new Debris
            {
                t = go.transform,
                sr = sr,
                velocity = new Vector2(Random.Range(-4f, 4f), Random.Range(3f, 8f)),
                spin = Random.Range(-720f, 720f),
                life = Random.Range(0.8f, 1.3f),
                sinkInWater = true,
            });
        }

        // Bruchkanten an den Nachbarn
        if (!brokenEdgeSprite) return;
        var neighbours = new List<Transform>(pier.pieces);
        if (pier.fixedPiece) neighbours.Add(pier.fixedPiece);
        foreach (var n in neighbours)
        {
            Bounds nb = PieceBounds(n);
            float edgeX;
            if (Mathf.Abs(nb.max.x - removed.min.x) < 0.3f) edgeX = nb.max.x;
            else if (Mathf.Abs(nb.min.x - removed.max.x) < 0.3f) edgeX = nb.min.x;
            else continue;
            var old = n.Find("Bruchkante");
            if (old) continue;
            var edge = new GameObject("Bruchkante").AddComponent<SpriteRenderer>();
            edge.sprite = brokenEdgeSprite;
            var src = n.GetComponentInChildren<SpriteRenderer>();
            if (src) { edge.sortingLayerID = src.sortingLayerID; edge.sortingOrder = src.sortingOrder + 1; }
            edge.flipX = edgeX < nb.center.x;
            edge.transform.SetParent(n, true);
            edge.transform.position = new Vector3(edgeX + brokenEdgeOffset.x, nb.center.y + brokenEdgeOffset.y, n.position.z);
        }
    }

    // Brett loslassen: im hohen Bogen ausspucken (fällt ins Wasser) oder gleich weg
    void ReleasePlank(Transform plank, int toCenter)
    {
        plank.SetParent(null, true);
        if (!spitPlank) { Destroy(plank.gameObject); return; }
        plank.position = new Vector3(transform.position.x, SurfaceY, plank.position.z);
        Splash(plank.position.x, 0.8f);
        debris.Add(new Debris
        {
            t = plank,
            sr = plank.GetComponentInChildren<SpriteRenderer>(),
            velocity = new Vector2(toCenter * Random.Range(1.5f, 3f), Random.Range(9f, 11f)),
            spin = Random.Range(-400f, 400f),
            life = 6f,
            sinkInWater = true,
        });
    }

    // Größe eines Steg-Stücks (aus Collidern, sonst aus dem Bild)
    static Bounds PieceBounds(Transform piece)
    {
        bool any = false;
        Bounds b = new Bounds(piece.position, Vector3.zero);
        foreach (var c in piece.GetComponentsInChildren<Collider2D>())
        {
            if (!c.enabled) continue;
            if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds);
        }
        if (any) return b;
        foreach (var r in piece.GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // Größe eines ganzen Stegs (alles, was noch übrig ist)
    static Bounds PierBounds(Pier p)
    {
        bool any = false;
        Bounds b = new Bounds(p.root.position, Vector3.zero);
        var all = new List<Transform>(p.pieces);
        if (p.fixedPiece) all.Add(p.fixedPiece);
        foreach (var t in all)
        {
            if (!t) continue;
            Bounds pb = PieceBounds(t);
            if (!any) { b = pb; any = true; } else b.Encapsulate(pb);
        }
        return b;
    }

    // =====================================================================
    // Sieg
    // =====================================================================

    // Besiegt: zuckt, fällt ins Wasser, treibt mit dem Bauch nach oben, dann geht es weiter
    IEnumerator Die()
    {
        string fallAnim = baseAnim;                           // so, wie er gerade hängt/springt
        dead = true;
        vulnerable = false;
        dangerous = false;
        jetOn = false;
        pullingUnder = false;
        rainTimer = 0f;                                       // kein neuer Regen mehr
        SaveResult();
        SoundFX.Play(deathSound);
        GameFeel.HitStop(0.25f);
        CameraFollow.Shake(0.5f, 0.6f);
        Rumble.Play(rumbleDeath);
        LevelMusic.FadeOutMusic(0.05f);                       // Kampfmusik sofort aus
        flashTimer = flashTime * 4f;
        if (jetCollider) jetCollider.enabled = false;
        if (hitArea) hitArea.enabled = false;
        barAlpha = 0f;

        // 0. hängt er oben (Blatt, Sprung …)? Erst in derselben Animation runter ins Wasser fallen –
        //    das Hurt-Bild ist unten abgeschnitten und darf nur im Wasser gezeigt werden
        visual.localRotation = Quaternion.identity;
        Vector2 water0 = new Vector2(Mathf.Clamp(transform.position.x, StageLeft, StageRight), SurfaceY - lurkDepth);
        if (transform.position.y > water0.y + 0.2f)
        {
            baseAnim = fallAnim;
            yield return new WaitForSeconds(0.3f);            // kurz in der Luft erstarren (Treffer wirkt)
            Vector2 top = transform.position;
            float dur = 0.45f * Mathf.Clamp(Mathf.Sqrt(Mathf.Max(top.y - water0.y, 0.5f) / 3f), 0.6f, 1.8f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
            {
                transform.position = Vector2.Lerp(top, water0, t * t);
                yield return null;
            }
            transform.position = water0;
            Splash(water0.x, 1f);
        }
        baseAnim = animHurt;
        shownAnim = null;

        // 1. zappelt an der Stelle (immer schwächer)
        Vector2 hold = transform.position;
        for (float t = 0f; t < deathWobbleTime; t += Time.deltaTime)
        {
            float k = 1f - t / Mathf.Max(deathWobbleTime, 0.01f);
            visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 35f) * 12f * k);
            transform.position = hold + new Vector2(Mathf.Sin(t * 47f) * 0.06f * k, 0f);
            yield return null;
        }
        visual.localRotation = Quaternion.identity;

        // 2. geht unter
        Splash(transform.position.x, 0.8f);
        Vector2 from = transform.position, deep = new Vector2(transform.position.x, SurfaceY - swimDepth - 0.8f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
        {
            transform.position = Vector2.Lerp(from, deep, t * t);
            yield return null;
        }
        hideShadow = true;
        yield return new WaitForSeconds(0.8f);

        // 3. taucht mit dem Bauch nach oben wieder auf (Schwimm-Bild, steht still)
        baseAnim = animSwim;
        shownAnim = null;
        yield return null;                                    // Animation einmal setzen lassen
        if (animator) animator.speed = 0f;
        if (body) body.flipY = true;
        if (myColliders != null) foreach (var c in myColliders) if (c) c.enabled = false;   // liegt vorne: die Ente geht durch
        Vector2 floatPos = new Vector2(transform.position.x, SurfaceY - floatDepth);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 1.2f)
        {
            float e = 1f - (1f - t) * (1f - t);
            float overshoot = Mathf.Sin(t * Mathf.PI) * 0.15f;  // schießt etwas über die Ruhelage hinaus
            transform.position = Vector2.Lerp(deep, floatPos, e) + Vector2.up * overshoot;
            yield return null;
        }
        Splash(transform.position.x, 0.4f);

        // 4. treibt
        for (float t = 0f; t < deathTime; t += Time.deltaTime)
        {
            FloatStep(floatPos.x, t);
            yield return null;
        }

        // Sieg-Anzeige und -Musik, Ausgang öffnen – er treibt dabei einfach weiter
        StartCoroutine(ShowVictory());
        AudioSource music = StartVictoryMusic();
        if (!exitAfterWin && !string.IsNullOrEmpty(nextSceneName)) { SceneFader.LoadScene(nextSceneName); yield break; }
        if (exitWall) exitWall.enabled = false;
        if (exitAfterWin) exitAfterWin.SetActive(true);
        bool hintHidden = false;
        for (float t = deathTime; ; t += Time.deltaTime)
        {
            FloatStep(floatPos.x, t);
            // Ente läuft raus: Hinweis weg
            bool leaving = duck && (DuckX > StageRight + 0.5f || DuckX < StageLeft - 0.5f);
            if (!hintHidden && leaving) { ScreenNotice.Hide(); hintHidden = true; }
            if (music)
            {
                // reinblenden, beim Rauslaufen wieder ausblenden
                float target = leaving ? 0f : victoryVolume * MusicVolume.Value;
                float speed = leaving ? 1f / Mathf.Max(victoryFadeOut, 0.01f) : 1f / Mathf.Max(victoryFadeIn, 0.01f);
                music.volume = Mathf.MoveTowards(music.volume, target, speed * Mathf.Max(victoryVolume, 0.01f) * Time.unscaledDeltaTime);
            }
            yield return null;
        }
    }

    // Sieg-Musik auf einer eigenen Spur starten (leise, wird dann eingeblendet)
    AudioSource StartVictoryMusic()
    {
        if (!victoryMusic) return null;
        var src = gameObject.AddComponent<AudioSource>();
        src.clip = victoryMusic;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.ignoreListenerPause = true;
        src.volume = 0f;
        src.Play();
        return src;
    }

    // Ergebnis für die nächste Szene merken (Bewertung wird dort angezeigt, siehe BossResult unten)
    void SaveResult()
    {
        int lost = duck ? Mathf.Max(0, heartsAtStart - duck.Hearts) : 0;
        BossResult.Save(bossName, Time.time - fightStartTime, lost);
    }

    // Ein Bild tot treiben: hebt und senkt sich, kippt mit der Welle (Kopf/Schwanz) und treibt leicht hin und her
    void FloatStep(float baseX, float t)
    {
        float x = baseX + Mathf.Sin(t * 0.7f) * 0.25f * floatSway;
        float half = body && body.sprite ? body.sprite.bounds.extents.x * visualScale.x : 1.5f;
        float slope = (WaveAtX(x + half) - WaveAtX(x - half)) / Mathf.Max(half * 2f, 0.1f);
        float y = SurfaceY - floatDepth + WaveAtX(x) + Mathf.Sin(t * 1.9f) * 0.08f * floatSway;
        transform.position = new Vector3(x, y, transform.position.z);
        float angle = Mathf.Atan(slope) * Mathf.Rad2Deg * 2f + Mathf.Sin(t * 1.3f + 1f) * 4f * floatSway;
        visual.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    // Großer Sieg-Text in der Mitte (Defeat Show Time lang), danach kleiner Hinweis an der Seite zum Weitergehen
    IEnumerator ShowVictory()
    {
        var canvasGo = new GameObject("SiegCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 41;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var group = canvasGo.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        var title = NewCenterText("Titel", canvasGo.transform, defeatText, defeatTextSize, defeatTextOffsetY);
        if (defeatFont) title.font = defeatFont;
        title.color = defeatTextColor;
        title.outlineWidth = defeatOutline;
        title.outlineColor = defeatOutlineColor;

        // reinploppen, stehen bleiben, ausblenden
        for (float t = 0f; t < defeatShowTime + 0.6f; t += Time.deltaTime)
        {
            float k = Mathf.Clamp01(t / 0.5f);
            float fade = 1f - Mathf.Clamp01((t - defeatShowTime) / 0.6f);
            group.alpha = k * fade;
            // reinploppen, danach sanft wackeln
            float wob = t * defeatWobbleSpeed * Mathf.PI;
            title.rectTransform.localScale = Vector3.one * (1f + Mathf.Sin(k * Mathf.PI) * 0.15f + Mathf.Sin(wob * 2f + 0.5f) * defeatWobbleScale);
            title.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(wob) * defeatWobbleAngle);
            yield return null;
        }
        Destroy(canvasGo);

        // dann der kleine Hinweis an der Seite
        if (exitAfterWin && !string.IsNullOrEmpty(continueText)) ScreenNotice.Show(continueText, null, true, true);
    }

    // Ein Text in der Bildschirmmitte (y = Abstand nach oben in Pixeln bei 1920x1080)
    TextMeshProUGUI NewCenterText(string name, Transform parent, string text, float size, float y)
    {
        var t = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.transform.SetParent(parent, false);
        if (font) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.outlineWidth = 0.2f;
        t.outlineColor = Color.black;
        var r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = new Vector2(0f, y);
        r.sizeDelta = new Vector2(1600f, size * 1.4f);
        return t;
    }

    // =====================================================================
    // Effekte
    // =====================================================================

    // Schatten, Blasen und Wasserstrahl anlegen (anfangs unsichtbar)
    void BuildEffects()
    {

        // Trefffläche für Schnabel-Hiebe (Trigger, macht selbst keinen Schaden)
        var areaGo = new GameObject("Trefffläche");
        areaGo.transform.SetParent(transform, false);
        areaGo.layer = gameObject.layer;
        hitArea = areaGo.AddComponent<BoxCollider2D>();
        hitArea.isTrigger = true;
        hitArea.enabled = false;
        areaGo.AddComponent<PikeHitArea>();

        // Trefferzone des Strahls (die Tropfen selbst sind nur Optik)
        var jetGo = new GameObject("Wasserstrahl");
        jetGo.transform.SetParent(transform, false);
        jetGo.layer = gameObject.layer;
        jetCollider = jetGo.AddComponent<BoxCollider2D>();
        jetCollider.isTrigger = true;
        jetCollider.enabled = false;

        // Unter Wasser: Maske ab der Oberfläche – dort ist der Hecht unsichtbar, man sieht nur seinen Schatten
        var maskGo = new GameObject("Wasser-Maske");
        maskGo.transform.SetParent(transform, false);
        waterMask = maskGo.AddComponent<SpriteMask>();
        waterMask.sprite = pixelSprite;
        if (body) body.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
        pikeShadow = NewEffect("Schatten", null, -1);
        CreateShadowTexture();
    }

    // Effekt-Sprite als Kind (nicht mitgedreht/gespiegelt, weil es direkt unter dem Hecht hängt)
    SpriteRenderer NewEffect(string effectName, Sprite sprite, int orderOffset)
    {
        var go = new GameObject(effectName);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        CopySorting(sr, orderOffset);
        return sr;
    }

    // Vorwarnung: kurz vor dem Hochkommen spritzt es bei x, immer mehr (der Schatten des Hechts ist ja schon zu sehen)
    IEnumerator Warn(float x, float time, bool shortSplash, float strength = 1f)
    {
        warnStrength = Mathf.Max(strength, 0.1f);
        warnX = x;
        warnTimer = time / Speed;
        bool played = false;
        warnLead = shortSplash ? warnSplashTime : time;     // false: spritzt die ganze Vorwarnung lang
        warnSpawn = 0f;
        // warten; kurz bevor er hochkommt, kommt der Sound
        for (float t = time / Speed; t > 0f; t -= Time.deltaTime)
        {
            if (!played && t <= warnSoundLead) { played = true; SoundFX.Play(warnSound); }
            yield return null;
        }
        if (!played) SoundFX.Play(warnSound);                 // sehr kurze Vorwarnung: trotzdem einmal
        warnTimer = 0f;
    }

    // Vorwarn-Spritzer: Tropfen fliegen mit Schwerkraft hoch und fallen ins Wasser zurück
    void UpdateWarning(float dt)
    {
        if (warnTimer <= 0f || dead) return;
        warnTimer -= dt;
        float lead = Mathf.Max(warnLead / Speed, 0.01f);
        if (warnTimer > lead) return;                           // erst kurz vor dem Hochkommen

        float k = 1f - Mathf.Clamp01(warnTimer / lead);         // 0 = Anfang, 1 = gleich kommt er
        float s = warnStrength;
        warnSpawn += Mathf.Lerp(warnSplashRate.x, warnSplashRate.y, k) * s * dt;
        while (warnSpawn >= 1f)
        {
            warnSpawn -= 1f;
            float x = warnX + warnSplashOffset.x + Random.Range(-0.5f, 0.5f) * warnSplashSpread * Mathf.Sqrt(s);
            float y = SurfaceY + WaveAtX(x) + warnSplashOffset.y;
            var c = PickWarnColor();
            SpawnDrop(new Vector2(x, y),
                      new Vector2(Random.Range(-1f, 1f) * warnSplashSideways,
                                  Mathf.Sqrt(2f * Mathf.Max(warnSplashGravity, 0.1f) * Mathf.Max(Random.Range(warnSplashHeight.x, warnSplashHeight.y) * s, 0f))),
                      Random.Range(warnSplashSize.x, warnSplashSize.y) * Mathf.Lerp(1f, s, 0.3f), c, warnSplashGravity, y);
        }
    }

    // Einen Pixel-Tropfen fliegen lassen (verschwindet, wenn er unter waterY zurückfällt)
    void SpawnDrop(Vector2 pos, Vector2 velocity, float size, Color color, float gravity, float waterY)
    {
        // langsamer fallen lassen, aber gleich hoch spritzen (weniger Schwerkraft, passend weniger Anfangstempo)
        float slow = Mathf.Clamp(dropSpeed, 0.1f, 2f);
        gravity *= slow * slow;
        velocity *= slow;
        var sr = new GameObject("Tropfen").AddComponent<SpriteRenderer>();
        sr.sprite = dropSprite;
        sr.color = color;
        CopySorting(sr, 2);
        sr.transform.localScale = Vector3.one * size / dropSprite.bounds.size.x;
        sr.transform.position = new Vector3(pos.x, pos.y, 0f);
        debris.Add(new Debris
        {
            t = sr.transform,
            sr = sr,
            velocity = velocity,
            gravity = gravity,
            spin = 0f,
            life = 1.5f / slow,
            sinkInWater = true,
            waterY = waterY,
        });
    }

    // Fontäne: Tropfen schießen als dichte Säule hoch, oben spritzen sie in alle Richtungen weg und fallen ins Wasser
    void UpdateJet(float dt)
    {
        bool on = jetOn && !dead;
        Vector2 origin = (Vector2)transform.position + new Vector2(jetOffset.x * -facing, jetOffset.y);
        float surface = SurfaceY;
        // nur solange er spuckt, folgen die Tropfen dem Maul – danach fallen sie da runter, wo sie sind
        if (on) jetAnchor = origin;
        Vector2 anchor = jetAnchor;

        // Säule wächst bis zur vollen Höhe
        if (on)
        {
            jetOnTime += dt;
            float maxColumn = jetHeight * jetHeightMul;
            var cam = Camera.main;
            if (jetToSky && cam) maxColumn = cam.transform.position.y + cam.orthographicSize + 1f - origin.y; // bis über den Bildrand
            jetColumn = Mathf.Min(maxColumn, jetOnTime * jetRiseSpeed);
            jetSpawn += jetParticlesPerSecond * dt;
            while (jetSpawn >= 1f)
            {
                jetSpawn -= 1f;
                var d = FreeJetDrop();
                d.active = true;
                d.sr.enabled = true;
                d.sr.color = PickJetColor();
                if (!jetToSky && Random.value < 0.15f)
                {
                    // ein paar Tropfen spritzen unten an der Oberfläche weg
                    d.spraying = true;
                    d.offsetX = Random.Range(-0.5f, 0.5f) * jetWidth;
                    d.pos = new Vector2(origin.x + d.offsetX, surface);
                    d.velocity = new Vector2(jetSprayStraight ? 0f : Random.Range(-1f, 1f) * jetSprayFan * 0.6f, Random.Range(1f, 3f));
                    d.size = Random.Range(jetSpraySize.x, jetSpraySize.y);
                }
                else
                {
                    d.spraying = false;
                    d.offsetX = Random.Range(-0.5f, 0.5f) * jetWidth * 0.7f;
                    d.pos = origin + new Vector2(d.offsetX, 0f);
                    d.velocity = new Vector2(0f, jetRiseSpeed * Random.Range(0.9f, 1.1f));
                    d.size = Random.Range(jetColumnSize.x, jetColumnSize.y);
                }
            }
        }
        else jetSpawn = 0f;

        // Tropfen bewegen
        foreach (var d in jetDrops)
        {
            if (!d.active) continue;
            if (!d.spraying)
            {
                // Säule: gerade hoch, bleibt über dem Maul, leicht zitternd
                d.pos.y += d.velocity.y * dt;
                d.pos.x = Mathf.Lerp(d.pos.x, anchor.x + d.offsetX + Mathf.Sin(Time.time * 20f + d.offsetX * 30f) * 0.05f, 1f - Mathf.Exp(-12f * dt));
                if (d.pos.y >= anchor.y + jetColumn && jetToSky)
                {
                    d.active = false;                         // große Fontäne: verschwindet oben aus dem Bild, nichts fällt zurück
                    d.sr.enabled = false;
                    continue;
                }
                if (d.pos.y >= anchor.y + jetColumn)
                {
                    // oben: Spritzer
                    d.spraying = true;
                    if (jetSprayStraight)
                    {
                        d.offsetX = Random.Range(-1f, 1f) * jetSprayWidth;
                        d.velocity = new Vector2(0f, Random.Range(0.3f, 1f) * jetSprayUp);
                    }
                    else d.velocity = new Vector2(Random.Range(-1f, 1f) * jetSprayFan, Random.Range(0.3f, 1f) * jetSprayUp);
                    d.size *= Random.Range(0.4f, 0.8f);
                }
            }
            else
            {
                d.velocity.y -= jetGravity * dt;
                d.pos += d.velocity * dt;
                if (jetSprayStraight) d.pos.x = Mathf.Lerp(d.pos.x, anchor.x + d.offsetX, 1f - Mathf.Exp(-10f * dt)); // bleibt an der Säule
                if (d.velocity.y < 0f && d.pos.y < surface) { d.active = false; d.sr.enabled = false; continue; }
                if (jetSprayHurts && SprayHitsDuck(d.pos, d.size)) duck.TakeDamage(contactDamage, d.pos, 0.6f);
            }
            d.sr.transform.position = new Vector3(d.pos.x, d.pos.y, transform.position.z);
            d.sr.transform.localScale = Vector3.one * d.size / dropSprite.bounds.size.x;
            d.sr.transform.rotation = Quaternion.identity;
        }

        // Trefferzone = Säule
        jetCollider.enabled = on && jetColumn > 0.3f;
        if (jetCollider.enabled)
        {
            var ct = jetCollider.transform;
            ct.position = new Vector3(origin.x, origin.y, transform.position.z);
            ct.rotation = Quaternion.identity;
            ct.localScale = Vector3.one;
            jetCollider.offset = new Vector2(0f, jetColumn * 0.5f);
            jetCollider.size = new Vector2(jetWidth, jetColumn);
        }
    }

    // Trifft ein Spritzer-Tropfen die Ente? (die Ente hat danach ohnehin kurz Unverwundbarkeit)
    bool SprayHitsDuck(Vector2 p, float size)
    {
        if (!duck || !duckCollider || grabbing || !duck.enabled) return false;
        if (dashThroughJet && duck.IsDashing) return false;
        Bounds b = duckCollider.bounds;
        Vector2 half = (Vector2)b.extents * jetSprayHitbox;
        return Mathf.Abs(p.x - b.center.x) < half.x && Mathf.Abs(p.y - b.center.y) < half.y;
    }

    // Zufällige Farbe aus den Vorwarn-Spritzer-Farben
    Color PickWarnColor() => warnSplashColors != null && warnSplashColors.Length > 0 ? warnSplashColors[Random.Range(0, warnSplashColors.Length)] : Color.white;

    // Zufällige Farbe aus den Fontänen-Farben
    Color PickJetColor() => jetColors != null && jetColors.Length > 0 ? jetColors[Random.Range(0, jetColors.Length)] : Color.white;

    // Freien Tropfen aus dem Vorrat holen (oder einen neuen anlegen)
    JetDrop FreeJetDrop()
    {
        foreach (var d in jetDrops) if (!d.active) return d;
        var sr = new GameObject("Tropfen").AddComponent<SpriteRenderer>();
        sr.transform.SetParent(transform, false);
        sr.sprite = dropSprite;
        CopySorting(sr, 1);
        var drop = new JetDrop { sr = sr };
        jetDrops.Add(drop);
        return drop;
    }

    // Splitter und ausgespucktes Brett fliegen lassen; fallen sie ins Wasser: Platsch und weg
    void UpdateDebris(float dt)
    {
        for (int i = debris.Count - 1; i >= 0; i--)
        {
            var d = debris[i];
            if (!d.t) { debris.RemoveAt(i); continue; }
            d.age += dt;
            d.velocity += Vector2.down * d.gravity * dt;
            d.t.position += (Vector3)(d.velocity * dt);
            d.t.Rotate(0f, 0f, d.spin * dt);
            float wy = float.IsNaN(d.waterY) ? SurfaceY : d.waterY;
            bool inWater = d.sinkInWater && d.velocity.y < 0f && d.t.position.y < wy;
            if (inWater && d.life > 2f) Splash(d.t.position.x, 0.6f); // nur beim großen Brett ein Platsch
            if (inWater || d.age > d.life)
            {
                Destroy(d.t.gameObject);
                debris.RemoveAt(i);
            }
        }
    }

    // Farbe: bei Treffern weißer (oder roter) Blitz
    void UpdateColor(float dt)
    {
        if (!body) return;
        Color c = Color.white;

        float flash = 0f;
        if (flashTimer > 0f)
        {
            flashTimer -= dt;
            flash = Mathf.Clamp01(flashTimer / Mathf.Max(flashTime, 0.01f));
        }
        var mat = body.sharedMaterial;
        if (mat && mat.HasProperty(FlashAmountId))
        {
            body.GetPropertyBlock(block);
            block.SetFloat(FlashAmountId, flash);
            body.SetPropertyBlock(block);
        }
        else if (flash > 0f) c = Color.Lerp(c, new Color(1f, 0.4f, 0.4f, c.a), flash);
        body.color = c;
    }

    // Unter Wasser: Maske von der Oberfläche nach unten legen (Hecht dort unsichtbar), Schatten zeigt, wo er schwimmt
    void UpdateUnderwater()
    {
        if (!waterMask) return;
        Bounds wb = WaterBounds;
        float surface = SurfaceY;
        float depth = Mathf.Max(wb.size.y, 1f) + 20f;
        waterMask.transform.position = new Vector3(wb.center.x, surface - depth * 0.5f, 0f);
        waterMask.transform.rotation = Quaternion.identity;
        waterMask.transform.localScale = new Vector3(wb.size.x + 20f, depth, 1f);
        UpdateShadow(surface);
    }

    // =====================================================================
    // Schatten unter Wasser
    // =====================================================================

    // Schatten folgt dem Hecht, bleibt aber knapp unter der Oberfläche (sonst sieht man ihn nicht)
    void UpdateShadow(float surface)
    {
        if (!pikeShadow) return;
        float aspect = Mathf.Clamp(shadowSize.y / Mathf.Max(shadowSize.x, 0.01f), 0.05f, 2f);
        if (madePixels != shadowPixels || !Mathf.Approximately(madeRoundness, aspect)) CreateShadowTexture();

        // weich einblenden, während er von der Oberfläche (Lurk Depth) bis Shadow Show Depth abtaucht
        float y = transform.position.y;
        float under = surface - y;                                  // wie tief seine Mitte ist
        float k = Mathf.Clamp01((under - lurkDepth) / Mathf.Max(shadowShowDepth - lurkDepth, 0.05f));
        float target = dead || hideShadow ? 0f : shadowAlpha * k * k * (3f - 2f * k);
        shadowAlphaNow = Mathf.MoveTowards(shadowAlphaNow, target, Time.deltaTime * 4f);
        pikeShadow.enabled = shadowAlphaNow > 0.01f;
        if (!pikeShadow.enabled) return;

        float len = Mathf.Max(shadowSize.x, 0.1f) * (1f + Mathf.Sin(Time.time * 2.5f) * shadowPulse);
        float sy = Mathf.Max(y, surface - shadowMaxDepth) + shadowOffset.y;
        Vector2 stretch = Vector2.one;
        var st = pikeShadow.transform;
        st.position = new Vector3(transform.position.x + shadowOffset.x * -facing, sy, transform.position.z);
        st.rotation = Quaternion.identity;
        st.localScale = new Vector3(len * stretch.x, len * stretch.y, 1f);
        pikeShadow.color = new Color(1f, 1f, 1f, shadowAlphaNow);
        DrawShadow(surface);
    }

    // Textur für den ovalen Schatten anlegen (neu, wenn sich Pixel oder Form ändern)
    void CreateShadowTexture()
    {
        float aspect = Mathf.Clamp(shadowSize.y / Mathf.Max(shadowSize.x, 0.01f), 0.05f, 2f);
        int coarseW = Mathf.Max(3, shadowPixels);
        int coarseH = Mathf.Max(2, Mathf.RoundToInt(coarseW * aspect));
        ShadowSub = Mathf.Clamp(Mathf.CeilToInt(96f / coarseW), 1, 6); // bei vielen Pixeln weniger Unterteilung (bleibt schnell)
        shadowPad = coarseH * ShadowSub / 2;
        shadowW = coarseW * ShadowSub;
        shadowH = coarseH * ShadowSub + shadowPad * 2;
        shadowTex = new Texture2D(shadowW, shadowH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        shadowBuf = new Color32[shadowW * shadowH];
        pikeShadow.sprite = Sprite.Create(shadowTex, new Rect(0, 0, shadowW, shadowH), new Vector2(0.5f, 0.5f), shadowW);
        madePixels = shadowPixels;
        madeRoundness = aspect;
    }

    // Farbe eines groben Pixels mit Abstand r zur Mitte (1 = Rand): innerster Ring, in dem er liegt
    Color ShadowToneAt(float r)
    {
        Color result = new Color(0f, 0f, 0f, 0f);
        float best = float.MaxValue;
        if (shadowTones == null) return result;
        foreach (var tone in shadowTones)
            if (r <= tone.radius && tone.radius < best) { best = tone.radius; result = tone.color; }
        return result;
    }

    // Oval in groben Pixeln zeichnen, jede Spalte mit der Welle verschoben, über der Wasserlinie abgeschnitten
    void DrawShadow(float surface)
    {
        int coarseW = shadowW / ShadowSub, coarseH = (shadowH - shadowPad * 2) / ShadowSub;
        float time = Time.time;
        var cell = new Color[coarseW * coarseH];
        for (int cy = 0; cy < coarseH; cy++)
        {
            // Wabern: jede Zeile etwas seitlich verschoben (ganze Pixel)
            float shiftX = Mathf.Round(Mathf.Sin(time * shadowWobbleSpeed + cy * 0.9f) * shadowWobble);
            float dy = (cy + 0.5f) / coarseH * 2f - 1f;
            for (int cx = 0; cx < coarseW; cx++)
            {
                float dx = (cx - shiftX + 0.5f) / coarseW * 2f - 1f;
                cell[cy * coarseW + cx] = ShadowToneAt(Mathf.Sqrt(dx * dx + dy * dy));
            }
        }

        Vector3 center = pikeShadow.transform.position;
        float sx = pikeShadow.transform.lossyScale.x;
        float texel = pikeShadow.transform.lossyScale.y / shadowW;
        float bottom = center.y - shadowH * 0.5f * texel;
        float clip = surface - 0.05f;
        for (int x = 0; x < shadowW; x++)
        {
            float wx = center.x + ((x + 0.5f) / shadowW - 0.5f) * sx;
            int cx = x / ShadowSub;
            float colX = center.x + ((cx + 0.5f) / coarseW - 0.5f) * sx;
            float waveY = water ? water.WaveAt(colX) * shadowWaveFollow : 0f;
            // Schwimm-Welle: jede grobe Spalte hoch/runter, läuft vom Kopf zum Schwanz (ganze Pixel)
            float swim = Mathf.Round(Mathf.Sin(time * shadowSwimSpeed + cx * 0.7f * facing) * shadowSwimWave
                                     * Mathf.Lerp(0.3f, 1f, Mathf.Abs((cx + 0.5f) / coarseW * 2f - 1f))) * ShadowSub;
            int shift = Mathf.RoundToInt(waveY / Mathf.Max(texel, 0.0001f) + swim);
            float surfaceHere = clip + (water ? water.WaveAt(wx) : 0f);
            for (int y = 0; y < shadowH; y++)
            {
                Color col = new Color(0f, 0f, 0f, 0f);
                int sy = y - shift - shadowPad;
                if (sy >= 0 && sy < coarseH * ShadowSub)
                {
                    col = cell[(sy / ShadowSub) * coarseW + cx];
                    if (bottom + (y + 0.5f) * texel > surfaceHere) col.a = 0f; // über der Wasserlinie: weg
                }
                shadowBuf[y * shadowW + x] = col;
            }
        }
        shadowTex.SetPixels32(shadowBuf);
        shadowTex.Apply();
    }

    // =====================================================================
    // Ente im Wasser
    // =====================================================================

    // Fällt die Ente ins Wasser: sobald er frei ist (unter Wasser, steckt nicht fest), schwimmt er zu ihr
    void CheckDuckInWater(float dt)
    {
        if (grabCooldown > 0f) grabCooldown -= dt;
        if (grabbing || dead || !duck || !water || grabCooldown > 0f || fightRoutine == null) return;
        if (!duck.IsSwimming || !water.ContainsX(duck.transform.position.x)) return;
        bool free = !vulnerable && !tearing && transform.position.y < SurfaceY - 0.3f;
        if (!free) return;
        StopCoroutine(fightRoutine);
        fightRoutine = null;
        ResetAttackState();
        StartCoroutine(ChaseDuck());
    }

    // Trefferfenster: er hängt an holdPos fest und kann getroffen werden; im Blatt zappelt er und das Blatt wackelt mit.
    // Wird er getroffen, zieht er sich sofort unter Wasser (windowHit bleibt danach gesetzt, bis zum nächsten Fenster)
    IEnumerator StuckWindow(float time, string anim, bool small, Vector2 holdPos, int holdFacing, Collider2D leaf = null)
    {
        dangerous = false;
        vulnerable = true;
        windowHit = false;
        windowThisAttack = true;
        hanging = leaf;
        pierHits = 0;
        hangLeaf = leaf;
        windowDamage = 0;
        hangBounces = 0;
        leafKick = 1f;                                        // beim Reinbeißen gibt das Blatt nach
        windowCapNow = small ? Mathf.Max(1, Mathf.RoundToInt(WindowCap * smallWindowScale)) : WindowCap;
        stuckTimer = time;
        baseAnim = anim;

        // Blatt-Bild merken, damit es nach dem Wackeln wieder genau so steht
        Vector2 bitePoint = leaf ? leaf.ClosestPoint(holdPos) : holdPos;
        Transform wobble = leaf ? WobbleTarget(leaf, bitePoint) : null;
        Vector3 leafPos = wobble ? wobble.position : Vector3.zero;
        Quaternion leafRot = wobble ? wobble.rotation : Quaternion.identity;
        Vector2 pivot = wobble ? (Vector2)wobble.position : bitePoint;   // dreht sich um den Pivot des Sprites (am Stiel setzen)
        Vector2 arm = bitePoint - pivot;                      // vom Drehpunkt zur Bissstelle
        float armLen = Mathf.Max(Mathf.Abs(arm.x), 0.3f);
        float downSign = arm.x >= 0f ? -1f : 1f;              // in diese Drehrichtung geht die Bissstelle nach unten
        float t = 0f;
        while (stuckTimer > 0f && !dead)
        {
            t += Time.deltaTime;
            facing = holdFacing;
            stuckTimer -= Time.deltaTime;
            Vector2 pos = holdPos;
            if (leaf)
            {
                // hängt im Blatt: Hecht zappelt, Blatt wackelt, bei Biss und Bouncern federt es nach unten
                leafKick = Mathf.MoveTowards(leafKick, 0f, Time.deltaTime * 2.5f);
                float dip = leafDip * leafKick * Mathf.Cos((1f - leafKick) * 25f);
                visual.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * hangWiggleSpeed) * hangWiggle);
                if (wobble)
                {
                    float angle = Mathf.Sin(t * leafWiggleSpeed) * leafWiggle + downSign * Mathf.Atan2(dip, armLen) * Mathf.Rad2Deg;
                    Quaternion r = Quaternion.Euler(0f, 0f, angle);
                    wobble.position = (Vector3)pivot + r * (leafPos - (Vector3)pivot);
                    wobble.rotation = r * leafRot;
                    pos += (Vector2)(r * (Vector3)arm) - arm;     // Hecht hängt am Blatt und bewegt sich mit
                }
                else pos += Vector2.down * dip;
            }
            transform.position = pos;                         // bleibt fest
            yield return null;
        }
        if (wobble) { wobble.position = leafPos; wobble.rotation = leafRot; }
        visual.localRotation = Quaternion.identity;
        vulnerable = false;
        hanging = false;
        hangLeaf = null;
        if (windowHit && !dead) yield return PullUnder(!leaf);
    }

    // Getroffen: lässt los und zieht sich auf kürzestem Weg unter Wasser (die Hurt-Animation ist unten abgeschnitten,
    // deshalb sieht man ihn nur kurz rot aufblitzen und weg ist er)
    IEnumerator PullUnder(bool hurt)
    {
        action = "Getroffen!";
        if (hurt) { baseAnim = animHurt; hurtTimer = 0f; }    // vom Steg: fällt mit Hurt runter (unten ist eh Wasser)
        tearing = false;
        pullingUnder = true;
        Vector2 from = transform.position;
        Vector2 to = new Vector2(from.x, SurfaceY - swimDepth);
        float dur = Mathf.Max(hitDropTime, 0.05f) * Mathf.Clamp(Mathf.Sqrt(Mathf.Max(from.y - to.y, 0.5f) / 3f), 0.6f, 1.8f);
        for (float t = 0f; t < 1f && !dead;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / dur);
            transform.position = Vector2.Lerp(from, to, t * t);
            yield return null;
        }
        pullingUnder = false;
        baseAnim = animSwim;
    }

    // Welches Bild wackelt mit? Das Blatt selbst, sonst das kleinste Sprite um die Bissstelle (Collider sitzt oft woanders)
    Transform WobbleTarget(Collider2D c, Vector2 at)
    {
        var own = c.GetComponent<SpriteRenderer>();
        Transform best = own ? c.transform : null;
        float bestArea = own ? own.bounds.size.x * own.bounds.size.y : float.MaxValue;
        if (!best)
        {
            Transform root = c.transform.parent ? c.transform.parent : c.transform;
            foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>())
            {
                if (sr.transform == transform || sr.transform.IsChildOf(transform)) continue;
                Bounds b = sr.bounds;
                b.Expand(0.8f);
                if (!b.Contains(new Vector3(at.x, at.y, b.center.z))) continue;
                float area = sr.bounds.size.x * sr.bounds.size.y;
                if (area < bestArea) { bestArea = area; best = sr.transform; }
            }
        }
        if (!best)
        {
            Debug.LogWarning("MrPike: Zum Blatt '" + c.name + "' habe ich kein Bild gefunden, das wackeln kann.");
            return null;
        }
        return LeafRoot(best, bestArea);
    }

    // Vom Blatt-Bild nach oben bis zum Blatt-Prefab gehen (dessen Pivot sitzt am Stiel) –
    // aber nicht weiter, sobald ein Eltern-Objekt deutlich mehr enthält als dieses eine Blatt
    Transform LeafRoot(Transform leaf, float leafArea)
    {
        Transform t = leaf;
        while (t.parent && !transform.IsChildOf(t.parent))
        {
            var renderers = t.parent.GetComponentsInChildren<SpriteRenderer>();
            if (renderers.Length > 4) break;
            Bounds all = renderers.Length > 0 ? renderers[0].bounds : new Bounds(t.parent.position, Vector3.zero);
            foreach (var r in renderers) all.Encapsulate(r.bounds);
            if (all.size.x * all.size.y > leafArea * 2.5f) break;  // da hängen noch andere Sachen dran
            t = t.parent;
        }
        return t;
    }

    // Aus einem Trefferfenster zurück ins Wasser (fällt runter, taucht an der Oberfläche ein)
    IEnumerator BackIntoWater()
    {
        visual.localRotation = Quaternion.identity;
        if (transform.position.y < SurfaceY - 0.3f) { baseAnim = animSwim; yield break; } // schon unter Wasser (getroffen)
        // lässt los und fällt gerade runter – in der Hänge-Animation, erst unter Wasser wird er wieder zum Schwimm-Fisch
        Vector2 from = transform.position;
        Vector2 to = new Vector2(Mathf.Clamp(from.x, StageLeft, StageRight), SurfaceY - swimDepth);
        float dur = 0.45f * Mathf.Clamp(Mathf.Sqrt(Mathf.Max(from.y - to.y, 0.5f) / 3f), 0.6f, 1.8f);
        for (float t = 0f; t < 1f && !dead;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / dur);
            transform.position = Vector2.Lerp(from, to, t * t);
            yield return null;
        }
        baseAnim = animSwim;
        yield return MoveOver(new Vector2(transform.position.x, SurfaceY - lurkDepth), 0.3f);
    }

    // Laufenden Angriff sauber abbrechen
    void ResetAttackState()
    {
        if (eatenLeaf) { eatenLeaf.gameObject.SetActive(false); eatenLeaf = null; }
        bigJumping = false;
        pullingUnder = false;
        jetToSky = false;
        jetHeightMul = 1f;
        dangerous = false;
        jetOn = false;
        warnTimer = 0f;
        visual.localRotation = Quaternion.identity;
        baseAnim = animSwim;
    }

    // Sicherheitsnetz: hängt ein Angriff viel zu lange oder steht er ewig still, fängt der Kampf sauber neu an
    void Watchdog(float dt)
    {
        bool moved = (transform.position - lastPos).sqrMagnitude > 0.0001f;
        lastPos = transform.position;
        bool busyOnPurpose = vulnerable || tearing || jetOn || grabbing || dead || testManual || fightRoutine == null || PauseMenu.IsPaused;
        stillTimer = moved || busyOnPurpose ? 0f : stillTimer + dt;
        bool tooLong = attackStart >= 0f && Time.time - attackStart > stuckTimeout && !vulnerable && !tearing;
        if ((stillTimer > 6f || tooLong) && !dead && fightRoutine != null)
        {
            Debug.LogWarning("MrPike: hing fest (" + action + ") – fange neu an.");
            StopCoroutine(fightRoutine);
            ResetAttackState();
            vulnerable = false;
            hanging = false;
            grabbing = false;
            hideShadow = false;
            attackStart = -1f;
            stillTimer = 0f;
            transform.position = new Vector3(Mathf.Clamp(transform.position.x, StageLeft + patrolMargin, StageRight - patrolMargin),
                                             SurfaceY - lurkDepth, transform.position.z);
            fightRoutine = StartCoroutine(Fight());
        }
    }

    // Ente im Wasser: weich abtauchen, Schatten verschwindet, taucht unter der Ente wieder auf (kurze Vorwarnung) und schnappt
    IEnumerator ChaseDuck()
    {
        grabbing = true;
        action = "Ente im Wasser: Schnapp!";

        // 1. weich abtauchen, dann verschwindet auch der Schatten
        yield return Dive();
        hideShadow = true;
        yield return Wait(0.3f);

        // 2. unsichtbar unter die Ente
        if (!dead && duck.IsSwimming)
        {
            float x = Mathf.Clamp(duck.transform.position.x, StageLeft, StageRight);
            transform.position = new Vector3(x, SurfaceY - swimDepth, transform.position.z);
            grabbing = false;
            hideShadow = false;                               // Schatten blendet unter ihr ein
            yield return SnapAt(x, waterSnapWarnTime, false, true);
        }
        hideShadow = false;
        grabbing = false;
        dangerous = false;
        baseAnim = animSwim;
        grabCooldown = 0.8f;
        if (!dead) fightRoutine = StartCoroutine(Fight());
    }

    // Wellen beim Ein- und Auftauchen, Spritzer-Effekt und Sound
    void Splash(float x, float strength) => Splash(x, strength, SurfaceY);

    // Dasselbe an einer bestimmten Wasserhöhe (z. B. da, wo die Ente schwimmt)
    void Splash(float x, float strength, float waterY)
    {
        if (water && makeWaves) water.Disturb(x, 3f * strength);
        if (splashEffect) Instantiate(splashEffect, new Vector3(x, waterY, 0f), Quaternion.identity);
        SoundFX.Play(splashSound);

        // Tropfen um die Stelle herum
        float surface = waterY + WaveAtX(x);
        int n = Mathf.RoundToInt(splashDrops * Mathf.Clamp(strength, 0.3f, 2f));
        for (int i = 0; i < n; i++)
            SpawnDrop(new Vector2(x + Random.Range(-0.8f, 0.8f), surface),
                      new Vector2(Random.Range(-1f, 1f) * splashDropSpeed.x * 0.6f, Random.Range(splashDropSpeed.x, splashDropSpeed.y) * Mathf.Clamp(strength, 0.5f, 1.5f)),
                      Random.Range(splashDropSize.x, splashDropSize.y), PickJetColor(), 25f, surface);
    }

    // Kommt er durch die Oberfläche (raus oder rein)? Dann spritzt es – stärker, je schneller er ist
    void CheckSurfaceCrossing(float dt)
    {
        float y = transform.position.y;
        float local = SurfaceY + WaveHere();
        float speed = dt > 0f ? Mathf.Abs(y - lastY) / dt : 0f;
        lastY = y;
        bool above = wasAbove ? y > local - 0.15f : y > local + 0.15f; // etwas Spielraum, damit Wellen nicht dauernd spritzen
        if (above != wasAbove && speed > 2f) Splash(transform.position.x, Mathf.Clamp(speed / 8f, 0.6f, 2f));
        wasAbove = above;
    }

    // =====================================================================
    // Lebensleiste
    // =====================================================================

    // Eigener Canvas oben in der Mitte: Name, Hintergrund, roter Rest-Balken (weiß nachziehend)
    void BuildBar()
    {
        var canvasGo = new GameObject("BossBarCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40; // unter dem Pause-Menü
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        barGroup = canvasGo.GetComponent<CanvasGroup>();
        barGroup.alpha = 0f;
        barGroup.blocksRaycasts = false;

        var frame = NewUiImage("Rahmen", canvasGo.transform, barBackground, barBackground ? Color.white : barBackColor);
        var fr = frame.rectTransform;
        fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 1f);
        fr.pivot = new Vector2(0.5f, 1f);
        fr.anchoredPosition = new Vector2(0f, -barTop);
        fr.sizeDelta = barSize + new Vector2(8f, 8f);
        if (barBackground) frame.type = Image.Type.Sliced;

        barTrailRect = NewFill("Nachzug", fr, barFill ? new Color(1f, 1f, 1f, 0.6f) : Color.white);
        barFillRect = NewFill("Leben", fr, barFill ? Color.white : barColor);  // eigenes Bild nicht umfärben

        var label = new GameObject("Name", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(fr, false);
        if (font) label.font = font;
        label.text = bossName;
        label.fontSize = 36f;
        label.alignment = TextAlignmentOptions.Bottom;
        label.raycastTarget = false;
        var lr = label.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 1f);
        lr.pivot = new Vector2(0.5f, 0f);
        lr.anchoredPosition = new Vector2(0f, 6f);
        lr.sizeDelta = new Vector2(barSize.x, 50f);

        // Test-Info unten links
        infoLabel = new GameObject("Test-Info", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        infoLabel.transform.SetParent(canvasGo.transform, false);
        infoLabel.fontSize = 26f;
        infoLabel.alignment = TextAlignmentOptions.BottomLeft;
        infoLabel.raycastTarget = false;
        infoLabel.enabled = false;
        var ir = infoLabel.rectTransform;
        ir.anchorMin = ir.anchorMax = ir.pivot = Vector2.zero;
        ir.anchoredPosition = new Vector2(30f, 30f);
        ir.sizeDelta = new Vector2(1100f, 200f);
    }

    // Ein Balken im Rahmen (links verankert, Breite = Anteil)
    // Füllung: ein Ausschnitt (RectMask2D), der schmaler wird – das Bild darin bleibt immer gleich groß.
    // So wird es nicht gequetscht, wenn er Leben verliert. Hat das Bild Ränder (Sprite Editor → Border), bleiben die Ecken scharf
    RectTransform NewFill(string fillName, RectTransform parent, Color color)
    {
        var cut = new GameObject(fillName, typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
        cut.SetParent(parent, false);
        cut.anchorMin = cut.anchorMax = new Vector2(0f, 0.5f);
        cut.pivot = new Vector2(0f, 0.5f);
        cut.anchoredPosition = new Vector2(4f, 0f);
        cut.sizeDelta = barSize;

        var img = NewUiImage(fillName + " Bild", cut, barFill, color);
        if (barFill && barFill.border != Vector4.zero) img.type = Image.Type.Sliced;
        var r = img.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
        r.pivot = new Vector2(0f, 0.5f);
        r.anchoredPosition = Vector2.zero;
        r.sizeDelta = barSize;
        return cut;
    }

    // Neues UI-Bild ohne Klick-Abfangen
    static Image NewUiImage(string imageName, Transform parent, Sprite sprite, Color color)
    {
        var img = new GameObject(imageName, typeof(RectTransform)).AddComponent<Image>();
        img.transform.SetParent(parent, false);
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // Balken weich auf den aktuellen Stand bringen, ein- und ausblenden
    void UpdateBar(float dt)
    {
        if (!barGroup) return;
        float target = maxHealth > 0 ? Mathf.Clamp01((float)health / maxHealth) : 0f;
        barShown = Mathf.MoveTowards(barShown, target, dt * 3f);
        barTrail = barTrail > barShown ? Mathf.MoveTowards(barTrail, barShown, dt * 0.6f) : barShown;
        barFillRect.sizeDelta = new Vector2(barSize.x * barShown, barSize.y);
        barTrailRect.sizeDelta = new Vector2(barSize.x * barTrail, barSize.y);
        barGroup.alpha = Mathf.MoveTowards(barGroup.alpha, barAlpha, dt * 2f);
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Schaut er gerade aus dem Wasser?
    bool Exposed => !dead && !grabbing && transform.position.y > SurfaceY - lurkDepth - 0.1f;

    // Ist er richtig aus dem Wasser (nicht nur knapp unter der Oberfläche beim Schwimmen)?
    bool OutOfWater => !dead && !grabbing && transform.position.y > SurfaceY + 0.3f;

    // So viel Schaden kann man ihm pro Steg-Biss höchstens machen
    int WindowCap => Mathf.Max(1, Mathf.CeilToInt((float)maxHealth / Mathf.Max(windowsToWin, 1)));

    // Tempo des Kampfes
    float Speed => Mathf.Max(fightSpeed * (Angry ? angrySpeed : 1f) * tempo, 0.1f);

    // Darf gerade kein Trefferfenster kommen? (gerade eins gehabt, oder Anfang des Kampfs / nach dem Brüllen)
    bool WindowsBlocked => lastHadWindow || windowBlock > 0;

    // Zweite Hälfte: heftigere Angriffe (ab Phase 2 At Leben, erst nach dem Brüllen)
    bool Phase2 => phase2Started && !dead;

    // Wütend: unter Angry Below Leben
    bool Angry => !dead && maxHealth > 0 && health <= maxHealth * angryBelow;

    // Höhe der Wasseroberfläche
    float SurfaceY => (water ? water.SurfaceY : 0f) + surfaceOffset;

    // Linker und rechter Rand des Wassers
    float WaterLeft => WaterBounds.min.x;
    float WaterRight => WaterBounds.max.x;
    Bounds WaterBounds
    {
        get
        {
            var c = water ? water.GetComponent<Collider2D>() : null;
            return c ? c.bounds : new Bounds(Vector3.zero, new Vector3(24f, 8f, 0f));
        }
    }

    // Grenzen der Bühne: im Wasser, im Kamerabild (mit Abstand) und innerhalb der optionalen Marker
    float StageLeft
    {
        get
        {
            float x = WaterLeft + 0.5f;
            var cam = Camera.main;
            if (cam && cam.orthographic) x = Mathf.Max(x, cam.transform.position.x - cam.orthographicSize * cam.aspect + stageMargin);
            if (stageLeftMarker) x = Mathf.Max(x, stageLeftMarker.position.x);
            return x;
        }
    }
    float StageRight
    {
        get
        {
            float x = WaterRight - 0.5f;
            var cam = Camera.main;
            if (cam && cam.orthographic) x = Mathf.Min(x, cam.transform.position.x + cam.orthographicSize * cam.aspect - stageMargin);
            if (stageRightMarker) x = Mathf.Min(x, stageRightMarker.position.x);
            return x;
        }
    }

    // So hoch darf ein Sprung höchstens gehen, damit er oben nicht aus dem Bild fliegt
    float MaxJumpHeight()
    {
        var cam = Camera.main;
        if (!cam || !cam.orthographic) return float.MaxValue;
        float top = cam.transform.position.y + cam.orthographicSize - stageMargin;
        float half = body && body.sprite ? body.sprite.bounds.size.y * visualScale.y * 0.5f : 1f;
        return Mathf.Max(0.5f, top - half - (SurfaceY - 0.5f));
    }

    // Wellenhöhe an der Stelle des Hechts bzw. an Stelle x
    float WaveHere() => WaveAtX(transform.position.x);
    float WaveAtX(float x) => water ? water.WaveAt(x) : 0f;

    // X-Position der Ente (keine Ente = Mitte)
    float DuckX => duck ? duck.transform.position.x : (WaterLeft + WaterRight) * 0.5f;

    // Ist die Ente unten nahe am Wasser (z. B. auf einer Seerose)?
    bool DuckNearWater() => duck && duck.transform.position.y < SurfaceY + 1.5f;

    // Maul in der Welt, gemessen von der Mitte (bei Drehung angle Grad)
    Vector2 MouthWorld(float angle)
    {
        Vector2 m = new Vector2(mouthOffset.x * (facing < 0 ? 1f : -1f), mouthOffset.y);
        return Quaternion.Euler(0f, 0f, angle) * m;
    }

    // Wasser suchen, das unter dem Hecht liegt (sonst das erste)
    WaterZone FindWater()
    {
        foreach (var z in WaterZone.All) if (z && z.ContainsX(transform.position.x)) return z;
        return WaterZone.All.Count > 0 ? WaterZone.All[0] : FindFirstObjectByType<WaterZone>();
    }

    // Animator-Zustand abspielen (nur bei Wechsel; fehlt er, einmal warnen)
    void PlayAnim(string state)
    {
        if (!animator || state == shownAnim) return;
        int h = Animator.StringToHash(state);
        if (!animator.HasState(0, h))
        {
            if (missingAnims.Add(state)) Debug.LogWarning(name + ": Im Animator fehlt der Zustand \"" + state + "\".", this);
            shownAnim = state;
            return;
        }
        animator.Play(h, 0, 0f);
        shownAnim = state;
    }

    // Sorting Layer/Order vom Hecht übernehmen (+ Versatz)
    void CopySorting(SpriteRenderer sr, int orderOffset)
    {
        if (!body) return;
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder + orderOffset;
    }

    // Pixel-Tropfen: n × n Pixel, Ecken weg (ab 4 Pixeln), harte Kanten
    static Sprite MakeDropSprite(int n)
    {
        n = Mathf.Clamp(n, 2, 16);
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                bool corner = n >= 4 && (x == 0 || x == n - 1) && (y == 0 || y == n - 1);
                tex.SetPixel(x, y, corner ? new Color(1f, 1f, 1f, 0f) : Color.white);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }

    // Einfaches Sprite aus einer Farb-Funktion bauen
    static Sprite MakeSprite(int w, int h, System.Func<int, int, Color> pixel)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, pixel(x, y));
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), Mathf.Max(w, h));
    }

    // =====================================================================
    // Test
    // =====================================================================

    // Zeitlupe anwenden (nicht im Pause-Menü, nicht während eines Hit-Stops) und Info-Text zeigen
    void UpdateTest()
    {
        // Pixel-Größe der Tropfen live änderbar
        if (madeDropPixels != dropPixels) RebuildDropSprite();

        // Tasten jedes Bild abfragen, auch während eines Angriffs (dann kommt die Aktion direkt danach)
        int k = PressedAttackKey();
        if (testManual && k >= 0) queuedKey = k;

        if (testSlowMotion < 0.999f)
        {
            if (!PauseMenu.IsPaused && Time.timeScale > 0f) { Time.timeScale = testSlowMotion; slowApplied = true; }
        }
        else if (slowApplied)
        {
            if (!PauseMenu.IsPaused) Time.timeScale = 1f;
            slowApplied = false;
        }

        if (!infoLabel) return;
        infoLabel.enabled = testShowInfo;
        if (!testShowInfo) return;
        string info = (dead ? "Besiegt" : action) + "\nLeben " + Mathf.Max(health, 0) + "/" + maxHealth;
        if (vulnerable) info += "\nHängt fest: noch " + stuckTimer.ToString("0.0") + " s"
                              + (hanging ? "   Bouncer " + hangBounces + "/" + hangBouncesToDrop : "   Treffer " + pierHits + "/" + pierHitsToDrop);
        if (testManual) info += "\nTasten: 1 Biss  2 Sprung  3 Strahl  4 Schnapp  7 Fontäne  8 Blatt  9 Hochsprung  0 Zufall  5 Schwimmen  6 Abtauchen";
        infoLabel.text = info;
    }

    // Tropfen-Sprite neu bauen und überall eintragen
    void RebuildDropSprite()
    {
        if (madeDropPixels != 0) dropSprite = MakeDropSprite(dropPixels);
        madeDropPixels = dropPixels;
        foreach (var d in jetDrops) d.sr.sprite = dropSprite;
    }

    // Gemerkte Taste abholen (-1 = keine)
    int TakeQueuedKey()
    {
        int k = queuedKey;
        queuedKey = -1;
        return k;
    }

    // Welche Test-Taste wurde gedrückt? (-1 = keine, 0 = Zufall, 1..4 = Angriff, 5 = schwimmen, 6 = abtauchen)
    // Erkennt das Runterdrücken selbst (gedrückt jetzt, vorher nicht) – so geht auch bei Zeitlupe kein Druck verloren
    int PressedAttackKey()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        int pressed = -1;
        if (kb != null)
        {
            if (kb.digit0Key.isPressed || kb.numpad0Key.isPressed) pressed = 0;
            else if (kb.digit1Key.isPressed || kb.numpad1Key.isPressed) pressed = 1;
            else if (kb.digit2Key.isPressed || kb.numpad2Key.isPressed) pressed = 2;
            else if (kb.digit3Key.isPressed || kb.numpad3Key.isPressed) pressed = 3;
            else if (kb.digit4Key.isPressed || kb.numpad4Key.isPressed) pressed = 4;
            else if (kb.digit5Key.isPressed || kb.numpad5Key.isPressed) pressed = 5;
            else if (kb.digit6Key.isPressed || kb.numpad6Key.isPressed) pressed = 6;
            else if (kb.digit7Key.isPressed || kb.numpad7Key.isPressed) pressed = 7;
            else if (kb.digit8Key.isPressed || kb.numpad8Key.isPressed) pressed = 8;
            else if (kb.digit9Key.isPressed || kb.numpad9Key.isPressed) pressed = 9;
        }
        int result = pressed != heldKey ? pressed : -1;
        heldKey = pressed;
        return result;
    }

    // =====================================================================
    // Editor-Hilfen
    // =====================================================================

    // Maul (rot), Strahl-Ursprung (hellblau), Maul beim Blatt-Biss (orange) und Schnapp (lila), Biss-Stellen der Steg-Stücke (gelb)
    void OnDrawGizmosSelected()
    {
        if (!showGizmos) return;
        int f = Application.isPlaying ? facing : -1;
        Vector3 p = transform.position;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(p + new Vector3(mouthOffset.x * (f < 0 ? 1f : -1f), mouthOffset.y, 0f), 0.2f);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(p + new Vector3(jetOffset.x * -f, jetOffset.y, 0f), 0.15f);
        Gizmos.color = new Color(1f, 0.5f, 0f);                  // orange: Maul in der OutofWater-Animation (Blatt-Biss)
        Gizmos.DrawWireSphere(p + new Vector3(leafMouthOffset.x * (f < 0 ? 1f : -1f), leafMouthOffset.y, 0f), 0.2f);
        if (leapPoints)
        {
            Gizmos.color = new Color(0.3f, 0.6f, 1f);           // blau: eigene Hochsprung-Stellen
            float y = water ? water.SurfaceY : p.y;
            foreach (Transform c in leapPoints)
            {
                Gizmos.DrawLine(new Vector3(c.position.x, y - 1f, 0f), new Vector3(c.position.x, y + leapHeight, 0f));
                Gizmos.DrawWireSphere(new Vector3(c.position.x, y, 0f), 0.3f);
            }
        }
        if (rainPoints)
        {
            Gizmos.color = new Color(0.6f, 0.9f, 1f);           // hellblau: eigene Regen-Stellen (Streuung als Balken)
            float y = water ? water.SurfaceY : p.y;
            foreach (Transform c in rainPoints)
            {
                Gizmos.DrawLine(new Vector3(c.position.x, y, 0f), new Vector3(c.position.x, y + 10f, 0f));
                Gizmos.DrawLine(new Vector3(c.position.x - rainPointSpread, y + 0.2f, 0f), new Vector3(c.position.x + rainPointSpread, y + 0.2f, 0f));
            }
        }
        Gizmos.color = Color.magenta;                            // lila: Maul beim Schnapp (StraightBite)
        Gizmos.DrawWireSphere(p + new Vector3(snapMouthOffset.x, snapMouthOffset.y, 0f), 0.15f);
        // Wasserlinie des Hechts (hellblau)
        var w = water ? water : FindFirstObjectByType<WaterZone>();
        if (w)
        {
            var wc = w.GetComponent<Collider2D>();
            float ly = w.SurfaceY + surfaceOffset;
            float lx0 = wc ? wc.bounds.min.x : p.x - 10f, lx1 = wc ? wc.bounds.max.x : p.x + 10f;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(new Vector3(lx0, ly, 0f), new Vector3(lx1, ly, 0f));
        }

        // Bühnen-Grenzen (grün)
        if (Application.isPlaying)
        {
            Gizmos.color = Color.green;
            float sy = SurfaceY;
            Gizmos.DrawLine(new Vector3(StageLeft, sy - 3f, 0f), new Vector3(StageLeft, sy + 10f, 0f));
            Gizmos.DrawLine(new Vector3(StageRight, sy - 3f, 0f), new Vector3(StageRight, sy + 10f, 0f));
        }
        Gizmos.color = Color.green;
        if (stageLeftMarker) Gizmos.DrawLine(stageLeftMarker.position + Vector3.down * 5f, stageLeftMarker.position + Vector3.up * 10f);
        if (stageRightMarker) Gizmos.DrawLine(stageRightMarker.position + Vector3.down * 5f, stageRightMarker.position + Vector3.up * 10f);

        Gizmos.color = Color.yellow;
        foreach (var pierRoot in new[] { leftPier, rightPier })
        {
            if (!pierRoot) continue;
            foreach (Transform c in pierRoot)
            {
                Bounds b = PieceBounds(c);
                Gizmos.DrawWireSphere(new Vector3(b.center.x, b.max.y - biteDepth, 0f), 0.15f);
            }
        }
    }
}

// BossResult: Ergebnis des letzten Bosskampfs, damit die nächste Szene (z. B. Upgrade) die Bewertung zeigen kann.
// Aufbau: nichts – in der nächsten Szene einfach lesen, z. B. BossResult.HasResult, BossResult.TimeText, BossResult.Grade.
public static class BossResult
{
    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    public static bool HasResult { get; private set; }
    public static string BossName { get; private set; } = "";
    public static float FightTime { get; private set; }
    public static int HeartsLost { get; private set; }

    // Note nach eingesteckten Treffern: S = keiner, A = 1–2, B = 3–4, C = mehr
    public static string Grade => HeartsLost == 0 ? "S" : HeartsLost <= 2 ? "A" : HeartsLost <= 4 ? "B" : "C";

    // Kampfzeit als "2:14"
    public static string TimeText => Mathf.FloorToInt(FightTime / 60f) + ":" + Mathf.FloorToInt(FightTime % 60f).ToString("00");

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Vom Boss beim Sieg aufgerufen
    public static void Save(string bossName, float fightTime, int heartsLost)
    {
        BossName = bossName;
        FightTime = fightTime;
        HeartsLost = heartsLost;
        HasResult = true;
    }

    // Nach dem Anzeigen zurücksetzen (damit es nicht noch einmal erscheint)
    public static void Clear() => HasResult = false;
}

// PikeHitArea: hängt an der Trefffläche von Mr. Pike (legt das Skript selbst an). Sagt der Ente: von hier kommt kein Schaden.
// Aufbau: nichts.
public class PikeHitArea : MonoBehaviour, IDamageSource
{
    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // IDamageSource: die Trefffläche tut nie weh (Schaden machen nur die echten Collider)
    public bool CanDamagePlayer => false;
    public int ContactDamage => 0;
}