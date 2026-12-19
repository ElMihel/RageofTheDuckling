using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// ButtonHover: Hover-Effekt für Buttons, Slider und Toggles. Wird weich etwas größer und wackelt leicht,
// wenn die Maus drüber ist oder er mit dem Controller ausgewählt ist. Beim Klicken kurz kleiner (wie gedrückt).
// Aufbau: auf jeden Button legen. Mehrere auf einmal: alle auswählen, dann Add Component.
public class ButtonHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler,
                                         IPointerDownHandler, IPointerUpHandler
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("So groß wird er beim Drüberfahren / Auswählen (1 = normal)")]
    public float hoverScale = 1.1f;
    [Tooltip("So groß beim Drücken")]
    public float pressScale = 0.95f;
    [Tooltip("Wie schnell er größer/kleiner wird")]
    public float speed = 14f;
    [Tooltip("Leicht hin und her wackeln, solange er aktiv ist (Grad, 0 = aus)")]
    public float wobble = 1.5f;
    [Tooltip("Ton beim Drüberfahren / Auswählen (optional)")]
    public Sfx hoverSound;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    bool pointerOver, selected, pressed;
    Vector3 baseScale;
    float wobbleTime;
    Selectable selectable;

    // Spielt man gerade mit der Maus? Dann zählt nur "Maus ist drüber" – die Auswahl (nach einem Klick bleibt
    // ein Button ausgewählt) zählt nur mit Controller/Tastatur. Sonst wackelt ein Button weiter, obwohl die Maus weg ist.
    static bool mouseMode;
    static int modeFrame = -1;

    // Ist der Effekt gerade an?
    bool Active => (pointerOver || (selected && !mouseMode)) && (selectable == null || selectable.interactable);

    // =====================================================================
    // Unity
    // =====================================================================

    // Normale Größe und den Button selbst merken
    void Awake()
    {
        baseScale = transform.localScale;
        selectable = GetComponent<Selectable>();
    }

    // Beim Ausblenden (z. B. Panel zu) sofort zurück auf normal
    void OnDisable()
    {
        pointerOver = selected = pressed = false;
        transform.localScale = baseScale;
        transform.localRotation = Quaternion.identity;
    }

    // Jedes Bild: weich zur Zielgröße, wackeln solange aktiv (echte Zeit, läuft auch im Pause-Menü)
    void Update()
    {
        UpdateMode();
        float dt = Time.unscaledDeltaTime;
        float target = pressed && Active ? pressScale : Active ? hoverScale : 1f;
        transform.localScale = Vector3.Lerp(transform.localScale, baseScale * target, 1f - Mathf.Exp(-speed * dt));

        if (wobble > 0f && Active)
        {
            wobbleTime += dt;
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(wobbleTime * 5f) * wobble);
        }
        else
        {
            wobbleTime = 0f;
            transform.localRotation = Quaternion.Lerp(transform.localRotation, Quaternion.identity, 1f - Mathf.Exp(-speed * dt));
        }
    }

    // =====================================================================
    // Maus oder Controller?
    // =====================================================================

    // Einmal pro Bild (für alle Buttons zusammen) erkennen, ob gerade Maus oder Controller/Tastatur benutzt wird
    static void UpdateMode()
    {
        if (modeFrame == Time.frameCount) return;
        modeFrame = Time.frameCount;
        var m = Mouse.current;
        if (m != null && (m.delta.ReadValue().sqrMagnitude > 0.5f || m.leftButton.wasPressedThisFrame)) mouseMode = true;
        var g = Gamepad.current;
        if (g != null && (g.leftStick.ReadValue().sqrMagnitude > 0.2f || g.dpad.ReadValue().sqrMagnitude > 0.2f || g.buttonSouth.wasPressedThisFrame)) mouseMode = false;
        var k = Keyboard.current;
        if (k != null && (k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame
                          || k.rightArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame)) mouseMode = false;
    }

    // =====================================================================
    // Ereignisse von Unitys UI
    // =====================================================================

    // Maus kommt drüber: aktiv werden und die Auswahl mitnehmen (so ist immer nur EIN Button aktiv)
    public void OnPointerEnter(PointerEventData e)
    {
        bool was = Active;
        pointerOver = true;
        if (EventSystem.current && selectable && selectable.interactable) EventSystem.current.SetSelectedGameObject(gameObject);
        if (!was && Active) SoundFX.Play(hoverSound);
    }

    // Maus geht weg
    public void OnPointerExit(PointerEventData e) { pointerOver = false; pressed = false; }

    // Mit Controller/Tastatur ausgewählt
    public void OnSelect(BaseEventData e)
    {
        bool was = Active;
        selected = true;
        if (!was && Active) SoundFX.Play(hoverSound);
    }

    // Auswahl verloren
    public void OnDeselect(BaseEventData e) => selected = false;

    // Maustaste gedrückt / losgelassen (kurz kleiner werden)
    public void OnPointerDown(PointerEventData e) => pressed = true;
    public void OnPointerUp(PointerEventData e) => pressed = false;
}