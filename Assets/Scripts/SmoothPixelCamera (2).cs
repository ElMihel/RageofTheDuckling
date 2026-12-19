using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// SmoothPixelCamera: Pixel-Look wie bei der Pixel Perfect Camera ("Upscale Render Texture"), aber mit butterweicher Kamera.
// So funktioniert es:
//  1. Die Kamera rendert das Spiel klein (z. B. 772 x 434) in ein Bild, ohne Glätten -> alles ist pixelig.
//  2. Dafür wird sie kurz auf ganze Pixel gesetzt (scharf), danach wieder zurück (CameraFollow bleibt weich).
//  3. Das kleine Bild wird groß angezeigt und um den Rest (Bruchteil eines Pixels) fein verschoben -> weiches Scrollen.
// Aufbau: auf die Haupt-Kamera ziehen (die mit CameraFollow). Die Pixel Perfect Camera dort AUSSCHALTEN.
// Dein HUD-Canvas (Herzen, Wut-Leiste) sollte "Screen Space - Overlay" sein, dann bleibt es scharf darüber.
// Läuft nach CameraFollow und Parallax.
[DefaultExecutionOrder(10000)]
[RequireComponent(typeof(Camera))]
public class SmoothPixelCamera : MonoBehaviour
{
    // =====================================================================
    // Einstellungen
    // =====================================================================

    [Tooltip("Pixel pro Einheit deiner Grafiken (wie bei der Pixel Perfect Camera: Assets Pixels Per Unit)")]
    public int pixelsPerUnit = 62;
    [Tooltip("So viele Einheiten sieht man senkrecht (= Kamera Size x 2). Bei Size 3.5 also 7")]
    public float viewHeight = 7f;
    [Tooltip("An: nur ganze Vergrößerungen (2x, 3x ...), alle Pixel gleich groß, evtl. schwarze Ränder.\n" +
             "Aus: füllt den Bildschirm, Pixel können minimal unterschiedlich breit sein.")]
    public bool integerScale = false;
    [Tooltip("Weiche Kamera an/aus (aus = springt in ganzen Pixeln wie die Pixel Perfect Camera, zum Vergleichen)")]
    public bool smoothScrolling = true;
    [Tooltip("Farbe der Ränder")]
    public Color borderColor = Color.black;
    [Tooltip("Diese Layer werden NICHT verpixelt, sondern scharf darüber gezeichnet (z. B. Tutorial-Texte, Popups).\n" +
             "Dafür einen eigenen Layer anlegen (z. B. \"ScharfeTexte\") und die Objekte samt Kindern darauf stellen.")]
    public LayerMask crispLayers;

    // =====================================================================
    // Interne Werte
    // =====================================================================

    Camera cam;
    RenderTexture rt;
    RawImage display;
    Camera displayCam;
    Camera crispCam;
    int baseCullingMask;
    Vector3 smoothPos;
    bool moved;
    int lastW, lastH;
    float lastViewHeight;
    int lastPpu;
    int refW, refH;
    const int Border = 2; // Reserve-Pixel rundherum (gegen Flackern an den Bildrändern)

    // =====================================================================
    // Unity
    // =====================================================================

    // Anzeige-Kamera und kleines Bild anlegen, nach dem Rendern Bescheid bekommen
    void OnEnable()
    {
        cam = GetComponent<Camera>();
        baseCullingMask = cam.cullingMask;
        CreateDisplay();
        Rebuild();
        RenderPipelineManager.endCameraRendering += AfterRender;
    }

    // Alles wieder abbauen, Kamera zurück auf normal
    void OnDisable()
    {
        RenderPipelineManager.endCameraRendering -= AfterRender;
        if (moved) { transform.position = smoothPos; moved = false; }
        if (cam) { cam.targetTexture = null; cam.cullingMask = baseCullingMask; }
        if (crispCam) Destroy(crispCam.gameObject);
        if (rt) { rt.Release(); Destroy(rt); rt = null; }
        if (display) Destroy(display.canvas.gameObject);
        if (displayCam) Destroy(displayCam.gameObject);
    }

    // Jedes Bild: Kamera auf ganze Pixel setzen, Anzeige um den Rest fein verschieben, scharfe Layer darüber
    void LateUpdate()
    {
        if (Screen.width != lastW || Screen.height != lastH || lastViewHeight != viewHeight || lastPpu != pixelsPerUnit)
            Rebuild();

        // Größe der Anzeige auf dem Bildschirm
        // Aus: so groß, dass der Bildschirm IMMER ganz gefüllt ist (kein Blitzen an den Rändern)
        float scale = Mathf.Max(Screen.width / (float)refW, Screen.height / (float)refH);
        if (integerScale) scale = Mathf.Max(1f, Mathf.Floor(Mathf.Min(Screen.width / (float)refW, Screen.height / (float)refH)));
        // ganze Bildschirm-Pixel, damit die Kanten nicht zwischen zwei Pixeln liegen
        display.rectTransform.sizeDelta = new Vector2(Mathf.Ceil((refW + 2 * Border) * scale), Mathf.Ceil((refH + 2 * Border) * scale));
        displayCam.backgroundColor = borderColor;

        // Kamera für dieses Bild auf ganze Pixel setzen, Rest merken
        smoothPos = transform.position;
        float unit = 1f / pixelsPerUnit;
        Vector3 snapped = new Vector3(Mathf.Round(smoothPos.x / unit) * unit, Mathf.Round(smoothPos.y / unit) * unit, smoothPos.z);
        Vector2 restPixels = new Vector2(smoothPos.x - snapped.x, smoothPos.y - snapped.y) * pixelsPerUnit; // -0.5 .. 0.5
        transform.position = snapped;
        moved = true;

        // Anzeige um den Rest verschieben (Kamera weiter rechts = Bild nach links)
        Vector2 offset = smoothScrolling ? -restPixels * scale : Vector2.zero;
        display.rectTransform.anchoredPosition = new Vector2(Mathf.Round(offset.x), Mathf.Round(offset.y));

        // Scharfe Layer: nicht ins kleine Bild, sondern mit einer zweiten Kamera in voller Auflösung darüber
        cam.cullingMask = baseCullingMask & ~crispLayers.value;
        crispCam.cullingMask = crispLayers.value;
        crispCam.enabled = crispLayers.value != 0;
        crispCam.transform.position = smoothScrolling ? smoothPos : snapped;
        crispCam.orthographicSize = Screen.height / scale / (2f * pixelsPerUnit); // genau das, was man vom Bild sieht
    }

    // Nach dem Rendern: Kamera zurück auf die weiche Position, damit CameraFollow normal weiterrechnet
    void AfterRender(ScriptableRenderContext ctx, Camera c)
    {
        if (c != cam || !moved) return;
        transform.position = smoothPos;
        moved = false;
    }

    // =====================================================================
    // Aufbau
    // =====================================================================

    // Bildgröße an Bildschirm und Einstellungen anpassen
    void Rebuild()
    {
        lastW = Screen.width; lastH = Screen.height;
        lastViewHeight = viewHeight; lastPpu = pixelsPerUnit;

        refH = Mathf.Max(16, Mathf.RoundToInt(viewHeight * pixelsPerUnit));
        refW = Mathf.Max(16, Mathf.RoundToInt(refH * (float)Screen.width / Mathf.Max(1, Screen.height)));

        if (rt) { cam.targetTexture = null; rt.Release(); Destroy(rt); }
        // Reserve-Rand rundherum, damit beim feinen Verschieben am Bildrand nie etwas fehlt
        rt = new RenderTexture(refW + 2 * Border, refH + 2 * Border, 24, RenderTextureFormat.ARGB32)
        {
            filterMode = FilterMode.Point,
            antiAliasing = 1,
            name = "PixelKamera"
        };
        rt.Create();
        cam.targetTexture = rt;
        cam.orthographicSize = (refH + 2 * Border) / (2f * pixelsPerUnit);
        display.texture = rt;
    }

    // Eine zweite Kamera, die nur das kleine Bild groß auf den Bildschirm bringt
    void CreateDisplay()
    {
        var camGo = new GameObject("PixelKamera_Anzeige");
        displayCam = camGo.AddComponent<Camera>();
        const int uiLayer = 5; // Layer "UI": nur damit die Anzeige-Kamera ihr eigenes Bild zeichnet
        displayCam.cullingMask = 1 << uiLayer;
        displayCam.clearFlags = CameraClearFlags.SolidColor;
        displayCam.backgroundColor = borderColor;
        displayCam.orthographic = true;
        displayCam.depth = cam.depth + 1;

        var canvasGo = new GameObject("PixelKamera_Bild", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.layer = uiLayer;
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera; // gehört zur Anzeige-Kamera, damit die scharfe Kamera darüber zeichnen kann
        canvas.worldCamera = displayCam;
        canvas.planeDistance = 1f;
        displayCam.nearClipPlane = 0.1f;
        displayCam.farClipPlane = 10f;
        canvas.pixelPerfect = false;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; // wir rechnen in echten Bildschirm-Pixeln
        scaler.scaleFactor = 1f;

        // Scharfe Kamera: zeichnet nur die "Crisp Layers" in voller Auflösung über das Pixel-Bild
        var crispGo = new GameObject("PixelKamera_Scharf");
        crispCam = crispGo.AddComponent<Camera>();
        crispCam.orthographic = true;
        crispCam.nearClipPlane = cam.nearClipPlane;
        crispCam.farClipPlane = cam.farClipPlane;
        crispCam.cullingMask = 0;
        var crispData = crispCam.GetUniversalAdditionalCameraData();
        crispData.renderType = CameraRenderType.Overlay;
        displayCam.GetUniversalAdditionalCameraData().cameraStack.Add(crispCam);

        display = new GameObject("Bild", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        display.transform.SetParent(canvasGo.transform, false);
        display.gameObject.layer = uiLayer;
        display.raycastTarget = false;
        var r = display.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
    }
}