using UnityEngine;

// CameraFollow: Kamera folgt der Ente weich, schaut ein Stück in Laufrichtung voraus,
// fährt beim Hoch-/Runterschauen mit und kann wackeln (Screen Shake).
// Aufbau: auf die Main Camera legen, bei "Target" die Ente eintragen.
public class CameraFollow : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Folgen")]
    public Transform target;
    [Tooltip("An: Kamera springt beim Start sofort zur Ente. Dann sehen die Parallax-Ebenen im Spiel genauso aus wie im Editor, " +
             "wenn die Main Camera im Editor dort steht, wo sie beim Start auf die Ente schaut.\n" +
             "Aus: wie früher (Kamera fährt vom Editor-Platz zur Ente, Parallax-Ebenen verschieben sich dabei).")]
    public bool snapToTargetOnStart = false;
    public Vector2 offset = new Vector2(0f, 1.5f);
    [Tooltip("Je kleiner, desto schneller folgt die Kamera.")]
    public float smoothTimeX = 0.18f;
    public float smoothTimeY = 0.3f;
    [Tooltip("So weit schaut die Kamera in Laufrichtung voraus.")]
    public float lookAhead = 1.5f;
    public float lookAheadSmooth = 0.4f;

    [Header("Senkrecht folgen")]
    [Tooltip("An: Beim Springen bleibt die Kamera unten und fährt erst nach dem Landen hoch.")]
    public bool followOnlyWhenGrounded = true;
    [Tooltip("So weit darf die Ente über die Kamera-Höhe springen, bevor sie trotzdem mitgeht.")]
    public float jumpHeadroom = 2.5f;
    [Tooltip("So weit darf die Ente nach unten fallen, bevor die Kamera mitgeht.")]
    public float fallMargin = 0f;
    [Tooltip("Wie weich die Kamera beim Fallen nach unten folgt. Größer = weicher, aber die Ente kann unten aus dem Bild rutschen.")]
    public float fallSmoothTime = 0.2f;
    [Tooltip("Beim Abprallen von Gegnern (Sturzflug-Kette): Kamera bleibt eher unten beim Gegner, statt der Ente nach oben zu folgen.\n" +
             "So weit (Einheiten) darf sie höchstens über den Gegner hochgehen. Die Ente bleibt trotzdem immer im Bild.")]
    public float pogoMaxRise = 1f;
    [Range(0f, 1f), Tooltip("Steigt die Ente beim Abprallen höher als Pogo Max Rise, geht die Kamera um diesen Anteil weich mit (0 = gar nicht, 1 = voll).")]
    public float pogoFollow = 0.3f;
    [Tooltip("Beim Sturzflug (S + Sprung) in der Luft: so weit geht die Kamera ein kleines Stück mit nach unten (0 = gar nicht).")]
    public float downDashLookDown = 0.6f;
    [Tooltip("Wie weich die Kamera beim Abprallen nachgeht (größer = ruhiger, weniger Wackeln).")]
    public float pogoSmoothTime = 0.4f;
    [Tooltip("Am Boden reagiert die Kamera erst ab diesem Höhenunterschied. Verhindert Zittern beim Landen.")]
    public float groundDeadZone = 0.3f;

    [Header("Vorausschau beim Springen und Fallen")]
    [Tooltip("Je schneller die Ente nach oben fliegt, desto weiter schaut die Kamera nach oben (Einheiten pro Geschwindigkeit). 0 = aus.")]
    public float riseLookAhead = 0.12f;
    [Tooltip("Höchstens so weit nach oben vorausschauen.")]
    public float maxRiseLookAhead = 2.5f;
    [Tooltip("Ab dieser Steiggeschwindigkeit schaut die Kamera voraus (normale Sprünge bleiben ruhig).")]
    public float riseLookAheadMinSpeed = 15f;
    [Tooltip("Beim schnellen Fallen nach unten vorausschauen.")]
    public float fallLookAhead = 0.08f;
    [Tooltip("Höchstens so weit nach unten vorausschauen.")]
    public float maxFallLookAhead = 2f;
    [Tooltip("Ab dieser Fallgeschwindigkeit schaut die Kamera nach unten voraus.")]
    public float fallLookAheadMinSpeed = 12f;
    [Tooltip("Wie weich die Vorausschau mitgeht.")]
    public float verticalLookAheadSmooth = 0.25f;

    [Header("Hoch/Runter schauen")]
    [Tooltip("So weit fährt die Kamera hoch, wenn die Ente nach oben schaut.")]
    public float lookUpDistance = 2.5f;
    [Tooltip("So weit fährt die Kamera mindestens runter, wenn die Ente nach unten schaut.")]
    public float lookDownDistance = 3f;
    [Tooltip("Auf hohen Stellen: so weit höchstens.")]
    public float maxLookDownDistance = 7f;
    [Tooltip("Im Wasser (beim Schwimmen): so weit fährt die Kamera beim Runterschauen runter.")]
    public float lookDownInWater = 1.5f;
    [Tooltip("Steht die Ente auf einer Decke mit Hohlraum darunter (z. B. Höhle unter einem Block): durchschauen bis zum Boden darunter.")]
    public bool lookThroughHollowGround = true;
    [Tooltip("So hoch muss der Hohlraum unter dem Block mindestens sein, damit durchgeschaut wird (Einheiten).")]
    public float minHollowHeight = 1f;
    [Tooltip("Bezugshöhe für 'hoch oben', z. B. die WaterLineFront. Je höher die Ente darüber ist, desto weiter schaut sie runter. Leer = immer Look Down Distance.")]
    public Transform lookDownBase;
    [Tooltip("An: Beim Runterschauen genau so weit runterfahren, dass der Boden (oder das Wasser) unter bzw. vor der Ente zu sehen ist.")]
    public bool lookDownToGround = true;
    [Tooltip("Was als Boden zählt (deine Boden-Layer).")]
    public LayerMask groundLayers = ~0;
    [Tooltip("So weit vor der Ente (in Blickrichtung) wird nach dem Boden gesucht.")]
    public float lookDownAheadX = 1.5f;
    [Tooltip("So weit über dem unteren Bildrand soll der Boden dann zu sehen sein (Einheiten).")]
    public float groundScreenMargin = 1.5f;
    [Tooltip("Wie weich die Kamera dabei fährt (größer = langsamer).")]
    public float lookVerticalSmooth = 0.35f;

    [Header("Grenzen des Levels (optional)")]
    public bool useBounds;
    public Vector2 minPosition = new Vector2(-10f, -5f);
    public Vector2 maxPosition = new Vector2(50f, 10f);

    [Header("Wackeln")]
    [Tooltip("Verstärkt bzw. schwächt jedes Bildschirmwackeln im ganzen Spiel (1 = normal, 0 = aus).")]
    public float shakeMultiplier = 1f;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static CameraFollow instance;

    // Aktuelles Wackeln (für Parallax: die Ebenen sollen das Wackeln nicht ausgleichen)
    public static Vector3 CurrentShake { get; private set; }
    DuckController duck;
    Rigidbody2D targetBody;
    Camera cam;
    Vector3 basePos;                 // Kamera-Position ohne Wackeln
    float velX, velY, look, lookVel; // Folgen und Vorausschau in Laufrichtung
    float focusY;                    // Höhe, auf die die Kamera gerade schaut
    float lookY, lookYVel;           // Hoch/Runter schauen
    float ySmoothNow = -1f;          // aktuelle Glätte senkrecht (wechselt weich statt ruckartig)
    float vLook, vLookVel;           // Vorausschau beim Steigen/Fallen
    bool airLookActive; int airLookDir; float airLookY; // Schauen in der Luft (nach Sprungblatt)
    // Wackeln ist statisch: funktioniert auch, wenn es (aus Versehen) mehrere CameraFollow gibt
    static float shakeTime, shakeDuration, shakeStrength;
    static int shakeFrame = -1;
    static Vector3 frameShake;

    // =====================================================================
    // Unity
    // =====================================================================

    // Sich als aktive Kamera merken (für Shake), ggf. sofort auf die Ente springen
    void Awake()
    {
        cam = GetComponent<Camera>();
        if (instance != null && instance != this)
            Debug.LogWarning("Es gibt mehr als ein CameraFollow: " + instance.name + " und " + name + ". Eins davon entfernen!", this);
        instance = this;
        basePos = transform.position;
        // sofort auf die Ente springen, damit Parallax beim Start schon die richtige Kamera-Position kennt
        if (target && snapToTargetOnStart)
        {
            basePos = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
            transform.position = basePos;
        }
    }

    // Ente holen und Kamera direkt auf sie setzen
    void Start()
    {
        if (!target) return;
        duck = target.GetComponent<DuckController>();
        targetBody = target.GetComponent<Rigidbody2D>();
        basePos = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
        focusY = target.position.y;
    }

    // Wieder eingeschaltet: wieder die aktive Kamera sein
    void OnEnable() { instance = this; }

    // Nach allen Bewegungen: Zielposition berechnen, weich hinfahren, Wackeln draufrechnen
    void LateUpdate()
    {
        if (!target) return;

        // waagerecht: Ente plus Vorausschau in Laufrichtung
        float facing = duck ? duck.Facing : 1f;
        look = Mathf.SmoothDamp(look, facing * lookAhead, ref lookVel, lookAheadSmooth);
        float x = Mathf.SmoothDamp(basePos.x, target.position.x + offset.x + look, ref velX, smoothTimeX);

        // senkrecht: Höhe, Schauen und Vorausschau
        UpdateFocusY();
        int lookDir = duck ? duck.LookDirection : 0;
        // In der Luft schauen (nur nach Sprungblatt): Kamera bleibt RUHIG an einer festen Höhe stehen,
        // statt mit dem Sprung hoch und runter zu wackeln. Die Höhe wird einmal beim Drücken festgelegt.
        bool airLook = duck && lookDir != 0 && !duck.IsGroundedNow && !duck.IsSwimming;
        if (airLook && (!airLookActive || lookDir != airLookDir))
        {
            airLookActive = true;
            airLookDir = lookDir;
            airLookY = AirLookY(lookDir);
        }
        if (!airLook) airLookActive = false;

        float wantLook = airLook ? 0f : lookDir > 0 ? LookUpAmount() : lookDir < 0 ? -LookDownAmount() : 0f;
        lookY = Mathf.SmoothDamp(lookY, wantLook, ref lookYVel, lookVerticalSmooth);
        vLook = Mathf.SmoothDamp(vLook, VerticalLookAhead(), ref vLookVel, verticalLookAheadSmooth);

        float targetY = focusY + offset.y + lookY + vLook;
        if (airLook)
        {
            targetY = airLookY;
            // Ente trotzdem immer im Bild
            float half = HalfHeight();
            targetY = Mathf.Clamp(targetY, target.position.y - half + 1f, target.position.y + half - 1f);
        }
        // Abprall-Kette (auch die Sturzflüge dazwischen): immer gleich ruhig folgen, sonst wippt die Kamera bei jedem Sturz mit
        bool pogo = duck && duck.PogoBouncing;
        float ySmooth = pogo ? pogoSmoothTime : targetY < basePos.y ? fallSmoothTime : smoothTimeY;
        if (airLook) ySmooth = lookVerticalSmooth;
        // Glätte weich wechseln (ein Sprung von 0.4 auf 0.2 lässt die Kamera sonst ruckeln)
        ySmoothNow = ySmoothNow < 0f ? ySmooth : Mathf.MoveTowards(ySmoothNow, ySmooth, Time.deltaTime * 1.5f);
        float y = Mathf.SmoothDamp(basePos.y, targetY, ref velY, ySmoothNow);

        if (useBounds)
        {
            x = Mathf.Clamp(x, minPosition.x, maxPosition.x);
            y = Mathf.Clamp(y, minPosition.y, maxPosition.y);
        }
        basePos = new Vector3(x, y, transform.position.z);
        CurrentShake = ShakeOffset();
        transform.position = basePos + CurrentShake;
    }

    // =====================================================================
    // Senkrecht folgen
    // =====================================================================

    // Höhe, der die Kamera folgt: beim Springen nicht sofort mitgehen, am Boden kleine Federn ignorieren
    void UpdateFocusY()
    {
        float duckY = target.position.y;
        if (!followOnlyWhenGrounded || duck == null)
            focusY = duckY;
        else if (duck.IsGrounded)
        {
            if (Mathf.Abs(duckY - focusY) > groundDeadZone) focusY = duckY;
        }
        else
        {
            if (duckY > focusY + jumpHeadroom) focusY = duckY - jumpHeadroom;
            if (duckY < focusY - Mathf.Max(fallMargin, groundDeadZone)) focusY = duckY + fallMargin;

            // Abprall-Kette: Kamera bleibt ruhig auf Höhe des Gegners, die Ente hüpft im Bild hoch und runter.
            // Nur wenn sie weit höher steigt, geht die Kamera ein Stück mit – und sie bleibt immer im Bild
            if (duck.PogoBouncing)
            {
                float rise = Mathf.Max(0f, duckY - duck.PogoAnchorY - pogoMaxRise); // so weit über der erlaubten Höhe
                focusY = duck.PogoAnchorY + rise * pogoFollow;
                float half = HalfHeight();
                focusY = Mathf.Clamp(focusY, duckY - offset.y - (half - 0.8f), duckY - offset.y + (half - 1.2f));
            }
        }
    }

    // Vorausschau: bei schnellem Steigen nach oben, bei schnellem Fallen nach unten
    float VerticalLookAhead()
    {
        if (!targetBody || !duck || duck.IsGrounded) return 0f;
        // Sturzflug: nur ein kleines Stück mit nach unten, beim Abprallen gar nicht vorausschauen
        if (duck.PogoBouncing) return 0f;   // Kette: gar nicht vorausschauen (auch nicht beim Sturz dazwischen)
        if (duck.IsDownDashing) return -downDashLookDown;
        float vy = targetBody.linearVelocity.y;
        if (vy > riseLookAheadMinSpeed)
            return Mathf.Min((vy - riseLookAheadMinSpeed * 0.5f) * riseLookAhead, maxRiseLookAhead);
        if (vy < -fallLookAheadMinSpeed)
            return -Mathf.Min((-vy - fallLookAheadMinSpeed * 0.5f) * fallLookAhead, maxFallLookAhead);
        return 0f;
    }

    // Hochschauen: am Boden Look Up Distance. In der Luft (nur nach einem Sprungblatt möglich)
    // so weit, dass man über der Ente die Plattform darüber sieht
    float LookUpAmount()
    {
        if (duck && !duck.IsGroundedNow)
            return Mathf.Max(lookUpDistance, target.position.y + lookUpDistance - focusY - offset.y);
        return lookUpDistance;
    }

    // Feste Kamerahöhe fürs Schauen in der Luft
    float AirLookY(int dir)
    {
        float half = HalfHeight();
        float y = target.position.y;
        if (dir > 0)
        {
            // höchsten Punkt des Sprungs vorausberechnen und darüber schauen
            float vy = targetBody ? Mathf.Max(0f, targetBody.linearVelocity.y) : 0f;
            float g = targetBody ? Mathf.Abs(Physics2D.gravity.y * targetBody.gravityScale) : 9.81f;
            float apex = y + (g > 0.01f ? vy * vy / (2f * g) : 0f);
            return apex + lookUpDistance;
        }
        // runter: so, dass der Boden/das Wasser darunter unten im Bild ist
        float floorY = y - DistanceToGroundBelow();
        return Mathf.Max(floorY + half - groundScreenMargin, y - maxLookDownDistance);
    }

    // Wie weit runterschauen: so weit, dass der Boden unter der Plattform sicher im Bild ist
    float LookDownAmount()
    {
        if (duck && duck.IsSwimming) return lookDownInWater; // im Wasser nicht bis zum Teichgrund schauen
        if (lookDownToGround)
        {
            float d = DistanceToGroundBelow();
            float halfH = HalfHeight();
            // so weit runter, dass der Boden Ground Screen Margin über dem unteren Bildrand liegt
            // (gerechnet ab der echten Kamerahöhe, nicht ab der Ente – sonst fehlt manchmal ein Stück)
            float floorY = target.position.y - d;
            float need = focusY + offset.y - halfH + groundScreenMargin - floorY;
            return Mathf.Clamp(need, lookDownDistance, maxLookDownDistance);
        }
        if (!lookDownBase) return lookDownDistance;
        float height = target.position.y - lookDownBase.position.y;
        return Mathf.Clamp(height, lookDownDistance, maxLookDownDistance);
    }

    // Abstand von der Ente nach unten bis zum nächsten echten BODEN darunter (oder Wasser).
    // Steht sie auf einer Plattform, einem Blatt oder einer Höhlendecke, wird DURCH diese hindurch
    // bis zur nächsten Fläche darunter geschaut, auf der man stehen kann.
    // Geprüft wird direkt unter der Ente und ein Stück vor ihr; das, was weiter runter geht, zählt
    // (so sieht man von der Kante aus auch den Boden unten vor sich).
    float DistanceToGroundBelow()
    {
        float facing = duck ? duck.Facing : 1f;
        float maxDist = maxLookDownDistance + 20f;
        Vector2 from = target.position;

        float best = 0f;
        float feet = FeetY();
        foreach (float dx in new[] { 0f, -facing * 0.25f, facing * 0.25f, facing * lookDownAheadX })
        {
            Vector2 start = new Vector2(from.x + dx, feet + 0.1f); // knapp über den Füßen
            if (dx != 0f && InsideGround(start)) continue; // Strahl steckt in einer Wand: ignorieren
            float d = FloorBelow(start, maxDist, out bool floorFound) + (from.y - feet);  // Abstand ab Ente (Pivot) gerechnet
            // Wasser zählt auch als "Boden": wenn es näher ist als der Boden darunter –
            // oder wenn unter dem Blatt/der Plattform gar kein Boden kommt (Blatt über dem Teich)
            float water = float.MaxValue;
            foreach (var w in WaterZone.All)
                if (w && w.ContainsX(start.x) && w.SurfaceY < from.y - 0.3f)
                    water = Mathf.Min(water, from.y - w.SurfaceY);
            if (water < float.MaxValue) d = floorFound ? Mathf.Min(d, water) : water;
            best = Mathf.Max(best, d);
        }
        return best;
    }

    // Nächste Fläche UNTER dem, worauf die Ente steht – Schritt für Schritt nach unten durch alle Collider:
    // Oberseite (Boden) -> durch das Material -> Unterseite (z. B. Höhlendecke) -> Luft -> nächste Oberseite = Boden darunter.
    // Funktioniert mit Box-/Polygon-Collidern, Tilemaps (Composite: Polygons UND Outlines) und Blättern (Edge Collider).
    // Ohne Boden darunter (massiv bis ganz unten): Abstand zur eigenen Standfläche.
    float FloorBelow(Vector2 start, float maxDist, out bool floorFound)
    {
        floorFound = false;
        float limit = start.y - maxDist;
        float y = start.y;
        var insideOutline = new System.Collections.Generic.HashSet<Collider2D>();
        bool standingFound = false;
        float standD = 0f, airTop = start.y;

        for (int guard = 0; guard < 32; guard++)
        {
            if (!NextHit(start.x, y, y - limit, out var h))
            {
                if (!standingFound) return maxDist; // gar nichts darunter (Abgrund)
                // Unter der eigenen Standfläche kommt nichts mehr (z. B. Unterkante vom normalen Boden):
                // das ist kein Hohlraum zum Reinschauen -> nur normal runterschauen
                return standD;
            }
            var col = h.collider;
            float q = h.point.y;
            bool outline = col is CompositeCollider2D cc && cc.geometryType == CompositeCollider2D.GeometryType.Outlines;
            bool edge = col is EdgeCollider2D;
            bool wasInAir = insideOutline.Count == 0;

            // Outline-Collider bestehen nur aus Kanten: 1. Treffer = Oberseite (rein), 2. Treffer = Unterseite (raus)
            bool isTop = true;
            if (outline)
            {
                if (insideOutline.Contains(col)) { insideOutline.Remove(col); isTop = false; }
                else insideOutline.Add(col);
            }

            if (isTop && wasInAir)
            {
                if (!standingFound)
                {
                    standingFound = true;
                    standD = start.y - q;
                    if (standD > 0.5f) { floorFound = true; return standD; } // vor/unter ihr liegt schon eine tiefere Fläche
                    if (!lookThroughHollowGround) { floorFound = true; return standD; }
                }
                else if (airTop - q >= minHollowHeight) { floorFound = true; return start.y - q; } // echter Hohlraum darüber: das ist der Boden
            }

            // weiter nach unten
            if (outline || edge)
            {
                y = q - 0.02f;
                if (edge && insideOutline.Count == 0) airTop = q;          // unter einem Blatt ist sofort Luft
                if (outline && !isTop && insideOutline.Count == 0) airTop = q; // Unterseite: ab hier Luft
            }
            else
            {
                // massiver Collider: durchlaufen, bis wieder Luft kommt
                float yy = q - 0.05f;
                while (yy > limit && InsideGround(new Vector2(start.x, yy))) yy -= 0.1f;
                if (yy <= limit) { floorFound = true; return standD; } // massiv bis ganz unten
                y = yy;
                if (insideOutline.Count == 0) airTop = yy;
            }
        }
        return standD;
    }

    // Nächster Treffer unterhalb von y (Start-Treffer im eigenen Collider überspringen)
    bool NextHit(float x, float y, float dist, out RaycastHit2D result)
    {
        result = default;
        if (dist <= 0f) return false;
        foreach (var h in Physics2D.RaycastAll(new Vector2(x, y), Vector2.down, dist, groundLayers))
        {
            if (h.collider.isTrigger || h.collider.transform.IsChildOf(target) || Moving(h.collider)) continue;
            if (h.distance <= 0.001f) continue;
            result = h;
            return true;
        }
        return false;
    }

    // Liegt dieser Punkt in einem (massiven) Boden-Collider?
    bool InsideGround(Vector2 p)
    {
        foreach (var c in Physics2D.OverlapPointAll(p, groundLayers))
            if (!c.isTrigger && !c.transform.IsChildOf(target) && !Moving(c)) return true;
        return false;
    }

    // Halbe Bildhöhe der Kamera in Einheiten
    float HalfHeight() => cam && cam.orthographic ? cam.orthographicSize : 5f;

    // Gegner, Kisten usw. (Dynamic Rigidbody) sind kein Boden
    static bool Moving(Collider2D c) => c.attachedRigidbody && c.attachedRigidbody.bodyType == RigidbodyType2D.Dynamic;

    // Unterkante der Ente (Füße), egal wo ihr Pivot liegt
    float FeetY()
    {
        float y = float.MaxValue;
        foreach (var c in target.GetComponentsInChildren<Collider2D>())
            if (c.enabled && !c.isTrigger) y = Mathf.Min(y, c.bounds.min.y);
        return y == float.MaxValue ? target.position.y : y;
    }

    // =====================================================================
    // Wackeln
    // =====================================================================

    // Von überall aufrufbar: Bildschirm wackeln lassen (stärkeres Wackeln ersetzt schwächeres)
    public static void Shake(float strength, float duration)
    {
        if (instance != null) strength *= instance.shakeMultiplier;
        if (strength <= 0f || duration <= 0f) return;
        float current = shakeTime > 0f && shakeDuration > 0f
            ? shakeStrength * (shakeTime / shakeDuration)
            : 0f;
        if (strength < current) return;
        shakeStrength = strength;
        shakeDuration = duration;
        shakeTime = duration;
    }

    // Aktuelle Verschiebung durchs Wackeln (einmal pro Bild berechnet, läuft auch im Hit-Stop weiter)
    static Vector3 ShakeOffset()
    {
        if (shakeFrame == Time.frameCount) return frameShake;
        shakeFrame = Time.frameCount;
        if (shakeTime <= 0f) { frameShake = Vector3.zero; return frameShake; }
        shakeTime -= Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(shakeTime / shakeDuration);
        frameShake = (Vector3)(Random.insideUnitCircle * shakeStrength * k);
        return frameShake;
    }
}