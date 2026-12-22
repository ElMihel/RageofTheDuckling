using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// SaveMenu: Speicherstände im Hauptmenü. "Spiel laden": drei Kästen (Speicherstand 1–3), Klick auf einen zeigt alle
// erreichten Checkpoints, Klick auf einen Checkpoint startet dort. "Neues Spiel" nimmt einen freien Speicherstand;
// sind alle drei voll, fragt es, welcher überschrieben werden soll.
// Aufbau: deine UI bauen und reinziehen (kein OnClick im Inspector nötig):
//   Slot-Panel mit Überschrift, 3 Buttons (je ein Text für Titel und einer für Infos) und Zurück-Button,
//   Checkpoint-Panel mit Überschrift, einem leeren Objekt mit Vertical Layout Group für die Liste und Zurück-Button,
//   eine Vorlage für einen Checkpoint-Button (Button mit TextMeshPro-Text, darf ausgeschaltet sein),
//   Frage-Panel mit Text, Ja- und Nein-Button. Dann im MainMenu bei "Save Menu" eintragen.
public class SaveMenu : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    // Ein Kasten für einen Speicherstand
    [System.Serializable]
    public class SlotView
    {
        public Button button;
        [Tooltip("z. B. \"Speicherstand 1\"")]
        public TMP_Text title;
        [Tooltip("Mehrzeilig: Ort, Spielzeit, Federn, Datum. Text auf Mitte stellen.")]
        public TMP_Text info;
    }

    [Header("Speicherstände (Slot-Panel)")]
    public GameObject slotPanel;
    public TMP_Text slotHeadline;
    public SlotView[] slots = new SlotView[SaveSystem.SlotCount];
    public Button slotBackButton;

    [Header("Checkpoints (Liste eines Speicherstands)")]
    public GameObject checkpointPanel;
    public TMP_Text checkpointHeadline;
    [Tooltip("Leeres Objekt mit Vertical Layout Group – hier kommen die Checkpoint-Buttons rein")]
    public Transform checkpointList;
    [Tooltip("Vorlage für einen Checkpoint-Button (Button mit TextMeshPro-Text als Kind). Darf in der Szene ausgeschaltet liegen")]
    public Button checkpointButtonTemplate;
    public Button checkpointBackButton;

    [Header("Frage (Überschreiben?)")]
    public GameObject confirmPanel;
    public TMP_Text confirmText;
    public Button confirmYes;
    public Button confirmNo;

    [Header("Spiel")]
    [Tooltip("Alle Upgrades des Spiels (UpgradeData-Dateien), damit sie beim Laden wiederhergestellt werden")]
    public UpgradeData[] allUpgrades;
    [Tooltip("Mit dieser Szene startet ein neues Spiel")]
    public string firstScene = "Level1";

    [Header("Texte")]
    public string loadHeadline = "Spiel laden";
    public string fullHeadline = "<size=32>Alle Speicherstaende sind voll.<br>Welchen ueberschreiben?</size>";
    public string slotTitle = "Speicherstand {0}";
    public string emptyText = "– leer –";
    public string checkpointHeadlineText = "Wo willst du weitermachen?";
    public string overwriteQuestion = "<size=28>Speicherstand {0} ueberschreiben? Der alte Fortschritt ist dann weg.</size>";

    [Header("Sound (optional)")]
    public Sfx clickSound;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    enum Mode { Load, NewGameFull }
    Mode mode;
    int pickedSlot = -1;
    GameObject returnPanel;           // dahin zurück (z. B. Hauptmenü-Panel)
    Selectable returnSelect;
    readonly List<GameObject> spawned = new List<GameObject>();

    // =====================================================================
    // Für andere Skripte
    // =====================================================================

    // Ist irgendein Teil des Menüs offen?
    public bool IsOpen => (slotPanel && slotPanel.activeSelf) || (checkpointPanel && checkpointPanel.activeSelf) || (confirmPanel && confirmPanel.activeSelf);

    // "Spiel laden" öffnen
    public void OpenLoad(GameObject from, Selectable fromButton)
    {
        mode = Mode.Load;
        Open(from, fromButton, loadHeadline);
    }

    // "Neues Spiel": freien Speicherstand nehmen und starten – sind alle voll, fragen, welcher überschrieben wird
    public void NewGame(GameObject from, Selectable fromButton)
    {
        int free = SaveSystem.FreeSlot();
        if (free >= 0) { StartNew(free); return; }
        mode = Mode.NewGameFull;
        Open(from, fromButton, fullHeadline);
    }

    // =====================================================================
    // Unity
    // =====================================================================

    // Alles zu, Buttons verbinden
    void Awake()
    {
        HideAll();
        if (checkpointButtonTemplate) checkpointButtonTemplate.gameObject.SetActive(false);
        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i;
            if (slots[i] != null) Hook(slots[i].button, () => SlotClicked(slot));
        }
        Hook(slotBackButton, Close);
        Hook(checkpointBackButton, () => ShowSlots(mode == Mode.Load ? loadHeadline : fullHeadline));
        Hook(confirmYes, () => StartNew(pickedSlot));
        Hook(confirmNo, () => ShowSlots(fullHeadline));
    }

    // Controller B / Esc = zurück
    void Update()
    {
        if (!IsOpen) return;
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                 || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (!back) return;
        if (confirmPanel && confirmPanel.activeSelf) ShowSlots(fullHeadline);
        else if (checkpointPanel && checkpointPanel.activeSelf) ShowSlots(loadHeadline);
        else Close();
    }

    // =====================================================================
    // Ablauf
    // =====================================================================

    // Menü öffnen (das Panel, von dem man kommt, wird ausgeblendet)
    void Open(GameObject from, Selectable fromButton, string headline)
    {
        returnPanel = from;
        returnSelect = fromButton;
        if (from) from.SetActive(false);
        ShowSlots(headline);
    }

    // Die drei Speicherstände anzeigen und beschriften
    void ShowSlots(string headline)
    {
        HideAll();
        if (slotPanel) slotPanel.SetActive(true);
        if (slotHeadline) slotHeadline.text = headline;
        Selectable first = null;
        for (int i = 0; i < slots.Length; i++)
        {
            var v = slots[i];
            if (v == null) continue;
            var data = SaveSystem.Peek(i);
            if (v.title) v.title.text = string.Format(slotTitle, i + 1);
            if (v.info) v.info.text = data == null ? emptyText : Describe(data);
            if (v.button)
            {
                // laden: nur belegte; überschreiben: alle (sind ja alle voll)
                v.button.interactable = mode == Mode.NewGameFull || data != null;
                if (!first && v.button.interactable) first = v.button;
            }
        }
        SettingsMenu.Select(first ? first : slotBackButton);
    }

    // Kasten gedrückt: laden → Checkpoint-Liste, überschreiben → nachfragen
    void SlotClicked(int slot)
    {
        pickedSlot = slot;
        if (mode == Mode.NewGameFull) { AskOverwrite(slot); return; }
        ShowCheckpoints(slot);
    }

    // Alle erreichten Checkpoints dieses Speicherstands als Buttons (neueste oben)
    void ShowCheckpoints(int slot)
    {
        var data = SaveSystem.Peek(slot);
        if (data == null || data.checkpoints.Count == 0) return;
        HideAll();
        if (checkpointPanel) checkpointPanel.SetActive(true);
        if (checkpointHeadline) checkpointHeadline.text = checkpointHeadlineText;
        foreach (var go in spawned) if (go) Destroy(go);
        spawned.Clear();

        Selectable first = null;
        for (int i = data.checkpoints.Count - 1; i >= 0; i--)
        {
            var entry = data.checkpoints[i];
            if (!checkpointButtonTemplate || !checkpointList) break;
            var b = Instantiate(checkpointButtonTemplate, checkpointList);
            b.gameObject.SetActive(true);
            spawned.Add(b.gameObject);
            var t = b.GetComponentInChildren<TMP_Text>(true);
            if (t) t.text = entry.label;
            Hook(b, () => SaveSystem.Load(slot, entry, allUpgrades));
            if (!first) first = b;                            // oberster (neuester) ist vorausgewählt
        }
        SettingsMenu.Select(first ? first : checkpointBackButton);
    }

    // Wirklich überschreiben?
    void AskOverwrite(int slot)
    {
        HideAll();
        if (confirmPanel) confirmPanel.SetActive(true);
        if (confirmText) confirmText.text = string.Format(overwriteQuestion, slot + 1);
        SettingsMenu.Select(confirmNo ? confirmNo : confirmYes);   // sicherheitshalber erst auf "Nein"
    }

    // Neues Spiel in diesem Speicherstand starten
    void StartNew(int slot)
    {
        if (slot < 0) return;
        SaveSystem.NewGame(slot, firstScene);
        HideAll();
        SceneFader.LoadScene(firstScene);
    }

    // Zurück zum Panel, von dem man kam
    void Close()
    {
        HideAll();
        if (returnPanel) returnPanel.SetActive(true);
        if (returnSelect) SettingsMenu.Select(returnSelect);
    }

    // =====================================================================
    // Hilfen
    // =====================================================================

    // Alle Panels zu
    void HideAll()
    {
        if (slotPanel) slotPanel.SetActive(false);
        if (checkpointPanel) checkpointPanel.SetActive(false);
        if (confirmPanel) confirmPanel.SetActive(false);
    }

    // Infozeile eines Speicherstands: wo, wie lange, Federn, wann
    string Describe(SaveSystem.SaveData d)
    {
        var last = SaveSystem.LastEntry(d);
        string where = last != null ? last.label : "–";
        return where + "\n" + SaveSystem.TimeText(d.playTime) + "\n" + d.feathers.Count + " Federn\n" + d.lastPlayed;
    }

    // Button verbinden: erst Klick-Ton, dann die Aktion
    void Hook(Button b, UnityEngine.Events.UnityAction a)
    {
        if (!b) return;
        b.onClick.AddListener(() => { SoundFX.Play(clickSound); a(); });
    }
}