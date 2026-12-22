using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// ProgressPanel: Fortschritts-Ansicht. Tab (Tastatur) oder die "Ansicht"-Taste in der Mitte vom Controller drücken = auf, nochmal = zu.
// Zeigt: Level-Name, Levelfortschritt (Ente auf einer Leiste), gefundene Federn, besiegte Gegner, erlernte Skills.
// Maus über ein Skill-Symbol (Controller: Steuerkreuz links/rechts) zeigt ein kleines Fenster mit der Beschreibung.
// Baut sich selbst auf. Im Play-Modus Werte ändern = Ansicht wird sofort neu gebaut.
// Aufbau: leeres Objekt "ProgressPanel" in die Szene, dieses Skript drauf, Bilder eintragen.
public class ProgressPanel : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Header("Text und Sound")]
    [Tooltip("Name oben auf der Tafel")]
    public string levelTitle = "Level 1: Der Teich";
    [Tooltip("Beim Öffnen mit Tab / Ansicht-Taste (beim Schließen kein Sound)")]
    public Sfx toggleSound;

    [Header("Bilder")]
    [Tooltip("Hintergrund der Tafel (mit Rändern im Sprite Editor = Sliced)")]
    public Sprite panelBackground;
    [Tooltip("Leiste für den Levelfortschritt und die Ente darauf")]
    public Sprite barSprite;
    public Sprite duckOnBar;
    [Tooltip("Feder gefunden / noch nicht gefunden (leer = gefundene Feder blass)")]
    public Sprite featherFound;
    public Sprite featherMissing;
    [Tooltip("Hintergrund des kleinen Skill-Fensters")]
    public Sprite tooltipBackground;
    [Tooltip("Schrift. Leer = Standard-Schrift von TextMeshPro")]
    public TMP_FontAsset font;

    [Header("Größen (Pixel bei 1920x1080)")]
    public Vector2 panelSize = new Vector2(900, 830);
    public Vector2 barSize = new Vector2(620, 40);
    public Vector2 duckSize = new Vector2(90, 70);
    public float titleSize = 52f;
    public float textSize = 38f;
    public float featherSize = 80f;
    public float skillSize = 80f;

    [Header("Anordnung")]
    [Tooltip("Höhe des Titels, Spalte der Beschriftungen und der Werte, erste Zeile und Zeilenabstand")]
    public float titleY = 310f;
    public float labelX = -370f;
    public float valueX = -40f;
    public float firstRowY = 190f;
    public float rowSpacing = 125f;
    [Tooltip("Abstand der Leiste unter \"Levelfortschritt\"")]
    public float barGap = 100f;

    [Header("Farben")]
    [Tooltip("Farbe aller Texte")]
    public Color textColor = Color.black;
    [Tooltip("Gegner-Zahl wird so gefärbt, sobald es für die 2. Ente reicht")]
    public Color goldColor = new Color(0.8f, 0.6f, 0.05f);

    [Header("Zum Testen")]
    [Tooltip("Diese Upgrades bekommt die Ente beim Start. Später leer lassen")]
    public UpgradeData[] testSkills;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Ist die Tafel gerade offen? (z. B. für die Musik: dumpf, solange sie offen ist)
    public static bool IsOpen { get; private set; }

    // =====================================================================
    // Interne Werte
    // =====================================================================

    const float PopTime = 0.2f;
    const float PopStartScale = 0.6f;
    const float TooltipWidth = 420f;
    static readonly Color Faded = new Color(0f, 0f, 0f, 0.3f);

    GameObject canvasObject;
    RectTransform canvasRect, panelRect, duckRect, featherRow, skillRow, tooltipRect;
    TextMeshProUGUI titleText, enemyValue, noFeathersText, noSkillsText, tooltipText;
    Image[] featherSlots = new Image[0];
    readonly List<RectTransform> skillIcons = new List<RectTransform>();
    bool open, rebuildNext;
    float popTimer;
    int padSelected = -1;    // mit dem Steuerkreuz gewählter Skill

    // =====================================================================
    // Unity
    // =====================================================================

    // Tafel aufbauen (versteckt)
    void Awake() => Build();

    // Test-Skills lernen (später leer lassen)
    void Start()
    {
        if (testSkills != null)
            foreach (var u in testSkills) if (u && !PlayerUpgrades.Has(u)) PlayerUpgrades.Learn(u);
    }

    // Bei Änderungen am Fortschritt bzw. an den Skills automatisch aktualisieren
    void OnEnable() { LevelProgress.Changed += Refresh; PlayerUpgrades.Changed += RefreshSkills; }
    void OnDisable() { LevelProgress.Changed -= Refresh; PlayerUpgrades.Changed -= RefreshSkills; IsOpen = false; }

    // Im Play Mode im Inspector geändert: Tafel neu bauen
    void OnValidate() { if (Application.isPlaying && canvasObject) rebuildNext = true; }

    // Jedes Bild: Tab / Ansicht-Taste (nicht im Pause-Menü), aufploppen, Ente auf der Leiste, Skill-Fenster
    void Update()
    {
        if (rebuildNext) Rebuild();

        bool pressed = (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame)
                    || (Gamepad.current != null && Gamepad.current.selectButton.wasPressedThisFrame);
        if (PauseMenu.IsPaused) pressed = false; // im Pause-Menü nicht öffnen
        if (GameOverScreen.IsShown) { pressed = false; open = false; IsOpen = false; } // bei Game Over nicht öffnen (und zumachen)
        if (pressed)
        {
            open = !open;
            popTimer = 0f;
            if (open) Refresh();
            if (open) SoundFX.Play(toggleSound); // nur beim Öffnen
            IsOpen = open;
        }

        canvasObject.SetActive(open);
        if (!open) { padSelected = -1; return; }

        // Reinspringen: klein anfangen, kurz zu groß, dann normal
        popTimer += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(popTimer / PopTime);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float e = 1f + c3 * Mathf.Pow(k - 1f, 3f) + c1 * Mathf.Pow(k - 1f, 2f);
        panelRect.localScale = Vector3.one * Mathf.LerpUnclamped(PopStartScale, 1f, e);

        // Ente auf der Leiste (ohne LevelProgress hier, z. B. beim Boss: Stand vom letzten Level)
        var here = CountingHere();
        var last = here ? null : SaveSystem.LastLevelStats;
        if (here || last != null)
        {
            float pos = here ? here.LevelProgress01 : (last.goal ? 1f : 0f);
            duckRect.anchorMin = duckRect.anchorMax = new Vector2(pos, 0.5f);
            duckRect.anchoredPosition = new Vector2(0f, duckSize.y * 0.3f);
        }

        UpdateTooltip();
    }

    // =====================================================================
    // Inhalt
    // =====================================================================

    // Federn, Gegner-Zahl und Skills aus LevelProgress (oder dem gespeicherten letzten Level) / PlayerUpgrades übernehmen
    void Refresh()
    {
        if (canvasObject == null) return;
        // Zählerstände: aus diesem Level, sonst (z. B. beim Boss) der gespeicherte Stand vom letzten Level
        var p = CountingHere();
        var last = p ? null : SaveSystem.LastLevelStats;
        if (!p && last == null) { RefreshSkills(); return; }
        int found = p ? p.FeathersFound : last.feathersFound;
        int total = p ? p.FeathersTotal : last.feathersTotal;
        int defeated = p ? p.EnemiesDefeated : last.enemiesDefeated;
        int enemies = p ? p.EnemiesTotal : last.enemiesTotal;
        bool enemyDuck = p ? p.DuckEnemies : enemies > 0 && defeated >= last.enemiesNeeded;

        if (featherSlots.Length != total) BuildFeatherSlots(total);
        noFeathersText.gameObject.SetActive(total == 0);
        for (int i = 0; i < featherSlots.Length; i++)
        {
            bool has = i < found;
            featherSlots[i].sprite = has || !featherMissing ? featherFound : featherMissing;
            featherSlots[i].color = has || featherMissing ? Color.white : Faded;
        }

        enemyValue.text = $"{defeated} / {enemies}";
        enemyValue.color = enemyDuck ? goldColor : textColor;
        RefreshSkills();
    }

    // Skill-Symbole neu anlegen (goldene bekommen einen goldenen Rand)
    void RefreshSkills()
    {
        if (skillRow == null) return;
        foreach (var r in skillIcons) if (r) Destroy(r.gameObject);
        skillIcons.Clear();

        var list = PlayerUpgrades.Learned;
        noSkillsText.gameObject.SetActive(list.Count == 0);
        for (int i = 0; i < list.Count; i++)
        {
            var img = NewImage("Skill" + (i + 1), skillRow, list[i].icon, Color.white);
            img.preserveAspect = true;
            if (list[i].golden)
            {
                var o = img.gameObject.AddComponent<Outline>();
                o.effectColor = goldColor;
                o.effectDistance = new Vector2(3f, -3f);
            }
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.sizeDelta = new Vector2(skillSize, skillSize);
            r.anchoredPosition = new Vector2(skillSize * 0.5f + i * skillSize * 1.25f, 0f);
            skillIcons.Add(r);
        }
    }

    // Kleines Fenster über dem Skill unter der Maus (oder dem mit dem Steuerkreuz gewählten)
    void UpdateTooltip()
    {
        int index = -1;
        Vector2 screenPos = Vector2.zero;
        if (skillIcons.Count > 0)
        {
            var pad = Gamepad.current;
            if (pad != null && InputDeviceWatcher.UsingGamepad)
            {
                if (pad.dpad.right.wasPressedThisFrame) padSelected++;
                if (pad.dpad.left.wasPressedThisFrame) padSelected--;
                padSelected = Mathf.Clamp(padSelected, 0, skillIcons.Count - 1);
                index = padSelected;
                screenPos = RectTransformUtility.WorldToScreenPoint(null, skillIcons[index].position);
            }
            else if (Mouse.current != null)
            {
                Vector2 mouse = Mouse.current.position.ReadValue();
                for (int i = 0; i < skillIcons.Count; i++)
                    if (RectTransformUtility.RectangleContainsScreenPoint(skillIcons[i], mouse, null)) { index = i; screenPos = mouse; break; }
            }
        }

        for (int i = 0; i < skillIcons.Count; i++)
            skillIcons[i].localScale = Vector3.one * (i == index ? 1.15f : 1f);

        tooltipRect.gameObject.SetActive(index >= 0);
        if (index < 0) return;

        var up = PlayerUpgrades.Learned[index];
        string name = up.golden ? $"<color=#{ColorUtility.ToHtmlStringRGB(goldColor)}>{up.displayName}</color>" : up.displayName;
        tooltipText.text = $"<b>{name}</b>\n<size=80%>{up.description}</size>";
        float h = tooltipText.GetPreferredValues(tooltipText.text, TooltipWidth - 30f, 0f).y;
        tooltipRect.sizeDelta = new Vector2(TooltipWidth, h + 30f);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, null, out Vector2 local);
        tooltipRect.anchoredPosition = local + new Vector2(0f, skillSize * 0.7f);
    }

    // =====================================================================
    // Aufbau
    // =====================================================================

    // Alles wegwerfen und neu bauen (nach Änderungen im Inspector)
    void Rebuild()
    {
        rebuildNext = false;
        Destroy(canvasObject);
        featherSlots = new Image[0];
        skillIcons.Clear();
        Build();
        Refresh();
    }

    // Ganze Tafel bauen: eigener Canvas, Titel, Fortschritts-Leiste, Federn, Gegner, Skills, Skill-Fenster
    void Build()
    {
        canvasObject = new GameObject("ProgressCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        canvasRect = canvasObject.GetComponent<RectTransform>();
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        var panel = NewImage("Tafel", canvasObject.transform, panelBackground, Color.white);
        if (panelBackground && panelBackground.border != Vector4.zero) panel.type = Image.Type.Sliced;
        panelRect = panel.rectTransform;
        Place(panelRect, Vector2.zero, panelSize, 0.5f);
        var pt = panel.transform;

        // Level-Name, mittig oben
        titleText = NewText("LevelName", pt, levelTitle, titleSize, new Vector2(0f, titleY));
        titleText.alignment = TextAlignmentOptions.Center;
        Place(titleText.rectTransform, new Vector2(0f, titleY), new Vector2(panelSize.x - 80f, titleSize * 1.6f), 0.5f);

        // Levelfortschritt + Leiste darunter
        NewText("Fortschritt", pt, "Levelfortschritt:", textSize, new Vector2(labelX, RowY(0)));
        var bar = NewImage("Leiste", pt, barSprite, Color.white);
        if (barSprite && barSprite.border != Vector4.zero) bar.type = Image.Type.Sliced;
        Place(bar.rectTransform, new Vector2(0f, RowY(0) - barGap), barSize, 0.5f);
        var duck = NewImage("Ente", bar.transform, duckOnBar, Color.white);
        duck.preserveAspect = true;
        duckRect = duck.rectTransform;
        duckRect.sizeDelta = duckSize;

        // Federn
        NewText("Federn", pt, "Gefundene\nFedern:", textSize, new Vector2(labelX, RowY(1)));
        featherRow = NewRow("FedernReihe", pt, RowY(1), featherSize);
        noFeathersText = NewNote(pt, "keine im Level", RowY(1));

        // Gegner
        NewText("Gegner", pt, "Besiegte\nGegner:", textSize, new Vector2(labelX, RowY(2)));
        enemyValue = NewText("GegnerZahl", pt, "0 / 0", textSize * 1.3f, new Vector2(valueX, RowY(2)));

        // Skills
        NewText("Skills", pt, "Erlernte\nSkills:", textSize, new Vector2(labelX, RowY(3)));
        skillRow = NewRow("SkillReihe", pt, RowY(3), skillSize);
        noSkillsText = NewNote(pt, "noch keine", RowY(3));

        // Skill-Fenster (über allem)
        var tip = NewImage("SkillFenster", canvasObject.transform, tooltipBackground, tooltipBackground ? Color.white : new Color(0.12f, 0.1f, 0.08f, 0.95f));
        if (tooltipBackground && tooltipBackground.border != Vector4.zero) tip.type = Image.Type.Sliced;
        tooltipRect = tip.rectTransform;
        tooltipRect.pivot = new Vector2(0.5f, 0f);
        tooltipText = NewText("SkillText", tooltipRect, "", textSize * 0.6f, Vector2.zero);
        tooltipText.color = tooltipBackground ? textColor : Color.white;
        tooltipText.textWrappingMode = TextWrappingModes.Normal;
        tooltipText.alignment = TextAlignmentOptions.TopLeft;
        var tr = tooltipText.rectTransform;
        tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(15f, 15f); tr.offsetMax = new Vector2(-15f, -15f);
        tooltipRect.gameObject.SetActive(false);

        canvasObject.SetActive(open);
    }

    // Für jede Feder im Level ein Feld in der Reihe anlegen
    void BuildFeatherSlots(int count)
    {
        foreach (Transform c in featherRow) Destroy(c.gameObject);
        featherSlots = new Image[count];
        for (int i = 0; i < count; i++)
        {
            var img = NewImage("Feder" + (i + 1), featherRow, featherFound, Faded);
            img.preserveAspect = true;
            var r = img.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0f, 0.5f);
            r.sizeDelta = new Vector2(featherSize, featherSize);
            r.anchoredPosition = new Vector2(i * featherSize * 1.2f, 0f);
            featherSlots[i] = img;
        }
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Höhe der Zeile i (nach der ersten Zeile kommt noch die Leiste dazwischen)
    float RowY(int i) => firstRowY - i * rowSpacing - (i > 0 ? barGap : 0f);

    // Leere Reihe (für Federn bzw. Skills) in der Werte-Spalte
    RectTransform NewRow(string name, Transform parent, float y, float height)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        Place(r, new Vector2(valueX, y), new Vector2(420, height), 0f);
        return r;
    }

    // Blasser Hinweis-Text (z. B. "noch keine")
    TextMeshProUGUI NewNote(Transform parent, string text, float y)
    {
        var t = NewText("Hinweis", parent, text, textSize * 0.7f, new Vector2(valueX, y));
        t.color = new Color(textColor.r, textColor.g, textColor.b, 0.45f);
        return t;
    }

    // Neues UI-Bild
    Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // Neuer Text (linksbündig, ab leftPos)
    TextMeshProUGUI NewText(string name, Transform parent, string text, float size, Vector2 leftPos)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = textColor;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        Place(t.rectTransform, leftPos, new Vector2(340, size * 2.6f), 0f);
        return t;
    }

    // pivotX 0 = pos ist der linke Rand, 0.5 = pos ist die Mitte
    static void Place(RectTransform r, Vector2 pos, Vector2 size, float pivotX)
    {
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(pivotX, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    // LevelProgress dieser Szene – aber nur, wenn es hier auch etwas zu zählen gibt.
    // Im Boss-Level (keine Federn, keine Gegner) wird stattdessen der Stand vom letzten Level gezeigt
    static LevelProgress CountingHere()
    {
        var p = LevelProgress.Instance;
        if (!p) return null;
        bool nothingHere = p.FeathersTotal == 0 && p.EnemiesTotal == 0;
        return nothingHere && SaveSystem.LastLevelStats != null ? null : p;
    }
}