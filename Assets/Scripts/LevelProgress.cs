using System;
using UnityEngine;

// LevelProgress: zählt im Level mit – goldene Federn, besiegte Gegner, Ziel erreicht, wie weit die Ente ist.
// Gegner und Federn werden beim Start automatisch gezählt.
// Aufbau: einmal pro Level ein leeres Objekt "LevelProgress" mit diesem Skript, Start- und Zielpunkt eintragen.
public class LevelProgress : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Range(0f, 1f), Tooltip("So viel Prozent der Gegner braucht man für die 2. Ente (0.65 = 65 %)")]
    public float enemyPercentForDuck = 0.65f;
    [Tooltip("Leeres Objekt am Start des Levels (für die Fortschritts-Leiste). Leer = wo die Ente startet")]
    public Transform startPoint;
    [Tooltip("Leeres Objekt am Ziel des Levels (für die Fortschritts-Leiste). Leer = das LevelEnd")]
    public Transform goalPoint;

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Das LevelProgress der aktuellen Szene, und ein Ereignis, wenn sich etwas geändert hat (für die Anzeigen)
    public static LevelProgress Instance { get; private set; }
    public static event Action Changed;

    // Zählerstände
    public int FeathersFound { get; private set; }
    public int FeathersTotal { get; private set; }
    public int EnemiesDefeated { get; private set; }
    public int EnemiesTotal { get; private set; }
    public bool GoalReached { get; private set; }
    // Wo die Ente gerade ist, 0 = Start, 1 = Ziel
    public float LevelProgress01 { get; private set; }

    // So viele Gegner braucht man für die 2. Ente
    public int EnemiesNeeded => Mathf.CeilToInt(EnemiesTotal * enemyPercentForDuck);

    // Die drei goldenen Enten
    public bool DuckGoal => GoalReached;
    public bool DuckEnemies => EnemiesTotal > 0 && EnemiesDefeated >= EnemiesNeeded;
    public bool DuckFeathers => FeathersTotal > 0 && FeathersFound >= FeathersTotal;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    DuckController duck;
    float startX, goalX;     // Start und Ziel (ohne eingetragene Punkte: Startplatz der Ente bzw. das LevelEnd)
    bool startSet, goalSet;

    // =====================================================================
    // Unity
    // =====================================================================

    // Sich als aktuelles LevelProgress merken
    void Awake() => Instance = this;

    // Federn und Gegner in der Szene zählen
    void Start()
    {
        FeathersTotal = FindObjectsByType<GoldenFeather>(FindObjectsSortMode.None).Length;
        EnemiesTotal = FindObjectsByType<FrogEnemy>(FindObjectsSortMode.None).Length
                     + FindObjectsByType<Crayfish>(FindObjectsSortMode.None).Length
                     + FindObjectsByType<DragonflyEnemy>(FindObjectsSortMode.None).Length;
        Changed?.Invoke();
    }

    // Jedes Bild: wie weit ist die Ente zwischen Start und Ziel? (für die Fortschritts-Leiste)
    void Update()
    {
        if (!duck) duck = FindFirstObjectByType<DuckController>();
        if (!duck) return;
        if (!startSet) { startX = startPoint ? startPoint.position.x : duck.transform.position.x; startSet = true; }
        if (!goalSet)
        {
            var end = goalPoint ? null : FindFirstObjectByType<LevelEnd>();
            if (goalPoint || end) { goalX = goalPoint ? goalPoint.position.x : end.transform.position.x; goalSet = true; }
        }
        if (!goalSet) return;
        float t = Mathf.InverseLerp(startX, goalX, duck.transform.position.x);
        if (GoalReached) t = 1f;
        LevelProgress01 = t;
    }

    // Beim Verlassen der Szene abmelden
    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // =====================================================================
    // Von anderen Skripten aufrufen
    // =====================================================================

    // Eine Feder wurde eingesammelt
    public static void FeatherCollected()
    {
        if (!Instance) return;
        Instance.FeathersFound++;
        Changed?.Invoke();
    }

    // Ein Gegner wurde besiegt (auch ertrunken)
    public static void EnemyDefeated()
    {
        if (!Instance) return;
        Instance.EnemiesDefeated++;
        Changed?.Invoke();
    }

    // Das Ziel wurde erreicht (zählt nur einmal)
    public static void ReachGoal()
    {
        if (!Instance || Instance.GoalReached) return;
        Instance.GoalReached = true;
        Instance.LevelProgress01 = 1f;
        SaveSystem.StoreLevelStats(Instance.MakeStats());   // fürs nächste Level (z. B. Übersicht beim Boss)
        Changed?.Invoke();
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Aktuelle Zählerstände als Datensatz (zum Speichern)
    SaveSystem.LevelStats MakeStats() => new SaveSystem.LevelStats
    {
        scene = gameObject.scene.name,
        feathersFound = FeathersFound,
        feathersTotal = FeathersTotal,
        enemiesDefeated = EnemiesDefeated,
        enemiesTotal = EnemiesTotal,
        enemiesNeeded = EnemiesNeeded,
        goal = GoalReached,
    };
}