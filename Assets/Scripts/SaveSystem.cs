using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// SaveSystem: drei Speicherstände. Jeder merkt sich alle erreichten Checkpoints (auch den Start jedes Levels),
// gelernte Upgrades, gesammelte goldene Federn und die Spielzeit. Gespeichert wird bei jedem Checkpoint und
// beim Betreten eines Levels. Beim Laden kann man jeden erreichten Checkpoint wählen (auch ältere).
// Aufbau: nichts zu tun – das Hauptmenü (SaveMenu) und die Checkpoints rufen es auf.
// Optional pro Level ein Objekt mit "SaveLabel", damit im Laden-Menü ein schöner Name steht (sonst der Szenenname).
public static class SaveSystem
{
    // =====================================================================
    // Daten (so liegen sie in der Datei)
    // =====================================================================

    // Ein Punkt, an dem man wieder einsteigen kann
    [Serializable]
    public class CheckpointEntry
    {
        public string id;          // eindeutig: Szene + Checkpoint-Name
        public string scene;       // Szene, die geladen wird
        public string label;       // so steht es im Menü, z. B. "Level 1 – Start"
        public bool hasPosition;   // false = Level-Start (die Ente startet, wo sie in der Szene steht)
        public float x, y;         // Startpunkt der Ente
        public string date;        // wann erreicht
    }

    // Ergebnis eines abgeschlossenen Levels (für die Fortschritts-Übersicht im nächsten Level, z. B. beim Boss)
    [Serializable]
    public class LevelStats
    {
        public string scene;
        public int feathersFound, feathersTotal;
        public int enemiesDefeated, enemiesTotal, enemiesNeeded;
        public bool goal;
    }

    // Ein ganzer Speicherstand
    [Serializable]
    public class SaveData
    {
        public string created;
        public string lastPlayed;
        public float playTime;     // Sekunden
        public List<CheckpointEntry> checkpoints = new List<CheckpointEntry>();   // ältester zuerst, neuester am Ende
        public string lastCheckpoint;                                              // id des zuletzt erreichten
        public List<string> upgrades = new List<string>();
        public List<string> feathers = new List<string>();
        public LevelStats lastLevel;                                               // zuletzt abgeschlossenes Level
    }

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    public const int SlotCount = 3;

    // Gerade gespielter Speicherstand (-1 = keiner, z. B. Level im Editor direkt gestartet)
    public static int CurrentSlot { get; private set; } = -1;
    public static SaveData Current { get; private set; }
    static LevelStats sessionStats;                       // falls ohne Speicherstand gespielt (Editor-Test)

    // Zuletzt abgeschlossenes Level (aus dem Speicherstand, sonst aus dieser Spielsitzung). null = noch keins
    public static LevelStats LastLevelStats
    {
        get
        {
            var s = Current != null && Current.lastLevel != null && !string.IsNullOrEmpty(Current.lastLevel.scene) ? Current.lastLevel : sessionStats;
            return s != null && !string.IsNullOrEmpty(s.scene) ? s : null;
        }
    }

    // Level geschafft: Ergebnis merken und speichern
    public static void StoreLevelStats(LevelStats stats)
    {
        sessionStats = stats;
        if (Current == null) return;
        Current.lastLevel = stats;
        Write();
    }

    // Ist der Speicherstand belegt?
    public static bool SlotUsed(int slot) => File.Exists(PathOf(slot));

    // Sind alle drei belegt?
    public static bool AllSlotsUsed()
    {
        for (int i = 0; i < SlotCount; i++) if (!SlotUsed(i)) return false;
        return true;
    }

    // Erster freier Speicherstand, -1 = alle voll
    public static int FreeSlot()
    {
        for (int i = 0; i < SlotCount; i++) if (!SlotUsed(i)) return i;
        return -1;
    }

    // Speicherstand lesen (null = leer/kaputt) – zum Anzeigen im Menü
    public static SaveData Peek(int slot)
    {
        try { return SlotUsed(slot) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(PathOf(slot))) : null; }
        catch (Exception e) { Debug.LogWarning("SaveSystem: Speicherstand " + (slot + 1) + " kaputt: " + e.Message); return null; }
    }

    // Neues Spiel in diesem Speicherstand (überschreibt ihn), Upgrades vergessen
    // firstScene: damit der Speicherstand sofort einen Einstiegspunkt hat (auch wenn man direkt wieder beendet)
    public static void NewGame(int slot, string firstScene)
    {
        CurrentSlot = slot;
        Current = new SaveData { created = Now(), lastPlayed = Now() };
        pending = null;
        PlayerUpgrades.Clear();
        if (!string.IsNullOrEmpty(firstScene))
            Current.checkpoints.Add(new CheckpointEntry { id = firstScene + ":start", scene = firstScene, label = firstScene, date = Now() });
        Write();
    }

    // Diesen Checkpoint laden: Speicherstand übernehmen, Upgrades wiederherstellen, Szene laden, Ente dort hinsetzen.
    // allUpgrades = alle Upgrade-Dateien des Spiels (damit die gespeicherten Namen wieder gefunden werden)
    public static void Load(int slot, CheckpointEntry entry, IList<UpgradeData> allUpgrades)
    {
        var data = Peek(slot);
        if (data == null || entry == null) return;
        CurrentSlot = slot;
        Current = data;
        PlayerUpgrades.Clear();
        if (allUpgrades != null)
            foreach (var name in data.upgrades)
                foreach (var u in allUpgrades)
                    if (u && u.name == name) { PlayerUpgrades.Learn(u); break; }
        pending = entry.hasPosition ? entry : null;
        SceneFader.LoadScene(entry.scene);
    }

    // Speicherstand löschen
    public static void Delete(int slot)
    {
        if (SlotUsed(slot)) File.Delete(PathOf(slot));
        if (slot == CurrentSlot) { CurrentSlot = -1; Current = null; }
    }

    // Checkpoint erreicht (vom Checkpoint aufgerufen): merken und speichern. true = wurde gespeichert
    public static bool CheckpointReached(string id, string label, Vector2 position)
    {
        return AddEntry(SceneManager.GetActiveScene().name + ":" + id, label, true, position);
    }

    // Goldene Feder gesammelt (eindeutige Kennung, z. B. Szene + Name)
    public static void FeatherCollected(string id)
    {
        if (Current == null || Current.feathers.Contains(id)) return;
        Current.feathers.Add(id);
        Write();
    }

    // Wurde diese Feder in diesem Speicherstand schon gesammelt?
    public static bool HasFeather(string id) => Current != null && Current.feathers.Contains(id);

    // Zuletzt erreichter Einstiegspunkt eines Speicherstands (oder null)
    public static CheckpointEntry LastEntry(SaveData data)
    {
        if (data == null || data.checkpoints.Count == 0) return null;
        var e = data.checkpoints.Find(c => c.id == data.lastCheckpoint);
        return e ?? data.checkpoints[data.checkpoints.Count - 1];
    }

    // Spielzeit als "1:23 h" bzw. "12 min"
    public static string TimeText(float seconds)
    {
        int min = Mathf.FloorToInt(seconds / 60f);
        return min >= 60 ? (min / 60) + ":" + (min % 60).ToString("00") + " h" : min + " min";
    }

    // =====================================================================
    // Interne Werte
    // =====================================================================

    static CheckpointEntry pending;   // nach dem Laden hierhin setzen
    static float saveTimer;

    // =====================================================================
    // Ablauf
    // =====================================================================

    // Beim Spielstart: auf Szenenwechsel hören, Zeit-Zähler anlegen
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        var go = new GameObject("SaveSystem");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideInHierarchy;
        go.AddComponent<SaveTicker>();
    }

    // Neue Szene: Ente an den geladenen Checkpoint setzen, Level-Start als Einstiegspunkt merken
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        var duck = UnityEngine.Object.FindFirstObjectByType<DuckController>();
        if (!duck) return;                                    // Menü, Intro …: kein Spielort

        if (pending != null && pending.scene == scene.name)
        {
            Vector3 p = new Vector3(pending.x, pending.y, duck.transform.position.z);
            duck.transform.position = p;
            var rb = duck.GetComponent<Rigidbody2D>();
            if (rb) { rb.position = p; rb.linearVelocity = Vector2.zero; }
            duck.SetSpawnPoint(p);
        }
        pending = null;

        // Start dieses Levels merken (ohne Meldung) – so kann man jedes Level (und den Boss) wieder von vorn spielen
        var label = UnityEngine.Object.FindFirstObjectByType<SaveLabel>();
        AddEntry(scene.name + ":start", (label ? label.levelName : scene.name) + (label && !string.IsNullOrEmpty(label.startText) ? " – " + label.startText : ""),
                 false, Vector2.zero);
    }

    // Einstiegspunkt hinzufügen (oder Datum auffrischen) und speichern
    static bool AddEntry(string id, string label, bool hasPos, Vector2 pos)
    {
        if (Current == null) return false;
        var e = Current.checkpoints.Find(c => c.id == id);
        if (e == null) e = new CheckpointEntry { id = id, scene = SceneManager.GetActiveScene().name };
        else Current.checkpoints.Remove(e);
        Current.checkpoints.Add(e);                          // ans Ende = neuester (im Menü oben)
        e.label = label;
        e.hasPosition = hasPos;
        e.x = pos.x;
        e.y = pos.y;
        e.date = Now();
        Current.lastCheckpoint = id;                         // zuletzt erreicht (fürs Menü)
        Write();
        return true;
    }

    // Aktuellen Stand in die Datei schreiben (Upgrades und Zeit dazu)
    static void Write()
    {
        if (Current == null || CurrentSlot < 0) return;
        Current.lastPlayed = Now();
        Current.upgrades.Clear();
        foreach (var u in PlayerUpgrades.Learned) if (u) Current.upgrades.Add(u.name);
        try { File.WriteAllText(PathOf(CurrentSlot), JsonUtility.ToJson(Current, true)); }
        catch (Exception e) { Debug.LogWarning("SaveSystem: konnte nicht speichern: " + e.Message); }
    }

    // Spielzeit zählen (nur in Levels, nicht in der Pause); alle 30 Sekunden mitspeichern
    internal static void Tick(float dt)
    {
        if (Current == null || PauseMenu.IsPaused) return;
        Current.playTime += dt;
        saveTimer += dt;
        if (saveTimer >= 30f) { saveTimer = 0f; Write(); }
    }

    // Datei für diesen Speicherstand
    static string PathOf(int slot) => Path.Combine(Application.persistentDataPath, "speicherstand_" + (slot + 1) + ".json");

    // Jetzt als Text (für die Anzeige)
    static string Now() => DateTime.Now.ToString("dd.MM.yyyy HH:mm");
}

// SaveTicker: zählt die Spielzeit für den SaveSystem mit (legt sich selbst an, unsichtbar).
// Aufbau: nichts.
public class SaveTicker : MonoBehaviour
{
    // Jedes Bild: Spielzeit weiterzählen (nur wenn die Ente da ist)
    void Update()
    {
        if (FindDuckCached()) SaveSystem.Tick(Time.unscaledDeltaTime);
    }

    DuckController duck;
    int checkedScene = -1;

    // Ente der aktuellen Szene (einmal pro Szene suchen)
    bool FindDuckCached()
    {
        int s = SceneManager.GetActiveScene().handle;
        if (s != checkedScene) { checkedScene = s; duck = FindFirstObjectByType<DuckController>(); }
        return duck;
    }
}