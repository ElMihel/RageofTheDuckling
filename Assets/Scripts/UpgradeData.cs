using UnityEngine;

// UpgradeData: ein Upgrade (Skill), das man im Upgrade-Raum bekommt. Hier stehen nur Name, Bild und Text –
// was das Upgrade wirklich macht, kommt später beim Upgrade-Raum dazu.
// Aufbau: im Project-Fenster Rechtsklick → Create → Rage of the Duckling → Upgrade.
[CreateAssetMenu(menuName = "Rage of the Duckling/Upgrade", fileName = "Upgrade_Neu")]
public class UpgradeData : ScriptableObject
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Name, wie er im Spiel angezeigt wird")]
    public string displayName = "Neues Upgrade";
    [Tooltip("Kurze Beschreibung (erscheint im Skill-Fenster der Fortschritts-Ansicht)")]
    [TextArea(2, 4)] public string description = "Was das Upgrade macht.";
    [Tooltip("Symbol für die Fortschritts-Ansicht und den Upgrade-Raum")]
    public Sprite icon;
    [Tooltip("Goldenes (seltenes) Upgrade, bekommt einen goldenen Rahmen")]
    public bool golden;
}