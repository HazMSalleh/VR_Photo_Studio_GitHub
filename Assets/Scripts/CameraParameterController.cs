using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class CameraParameterController : MonoBehaviour
{
    public enum CamMode { Rotate, Pan, Zoom }
    public CamMode currentMode = CamMode.Rotate;

    [Header("Camera Reference")]
    public Camera targetCamera;

    [Header("Viewfinder Boundary")]
    public RectTransform viewfinderRect; // Drag your viewfinder RawImage here!

    [Header("Movement & Control Speeds")]
    public float rotateSpeed = 0.3f; 
    public float panSpeed = 0.005f;
    public float zoomSpeed = 2f;
    public float moveSpeed = 5f; // Speed for W/S forward/backward movement

    private Vector3 defaultPosition;
    private Quaternion defaultRotation;
    private float defaultFOV;

    private bool isDraggingInViewfinder = false;
    private bool draggingLight = false;
    private bool draggingModel = false;
    private bool draggingProp = false;

    [Header("UI Sliders (Optics)")]
    public Slider focalLengthSlider;
    public Slider apertureSlider;   // index into ApertureStops
    public Slider shutterSlider;    // index into ShutterStops
    public Slider isoSlider;        // index into IsoStops
    public Slider focusSlider;      // metres
    public Slider whiteBalanceSlider; // Kelvin / 100

    [Header("UI Text Readouts")]
    public TextMeshProUGUI focalLengthValueText;
    public TextMeshProUGUI apertureValueText;
    public TextMeshProUGUI shutterValueText;
    public TextMeshProUGUI isoValueText;
    public TextMeshProUGUI focusValueText;
    public TextMeshProUGUI whiteBalanceValueText;
    public TextMeshProUGUI exposureMeterText;

    [Header("Real-time Camera Effects")]
    [Tooltip("Global Volume whose profile has ColorAdjustments, DepthOfField and FilmGrain.")]
    public Volume cameraVolume;
    [Tooltip("What 'Focus on Model' focuses on, e.g. the model's head.")]
    public Transform focusTarget;
    [Tooltip("Full-frame sensor height in mm (36 x 24).")]
    public float sensorHeightMm = 24f;

    // Real camera stops, so students practise with the same numbers as on a DSLR
    public static readonly float[] ApertureStops = { 1.4f, 2f, 2.8f, 4f, 5.6f, 8f, 11f, 16f, 22f };
    public static readonly float[] ShutterStops =
        { 1f / 4000, 1f / 2000, 1f / 1000, 1f / 500, 1f / 250, 1f / 125, 1f / 60, 1f / 30, 1f / 15, 1f / 8, 1f / 4, 1f / 2, 1f };
    public static readonly int[] IsoStops = { 100, 200, 400, 800, 1600, 3200, 6400 };

    // Settings that give a correct exposure for the studio's default lighting
    const float RefAperture = 5.6f;
    const float RefShutter = 1f / 125;
    const int RefIso = 100;
    const float DefaultFocalLength = 50f;

    public float Aperture { get; private set; } = RefAperture;
    public float ShutterSeconds { get; private set; } = RefShutter;
    public int Iso { get; private set; } = RefIso;
    public float FocusDistance { get; private set; } = 5f;
    public float FocalLength { get; private set; } = DefaultFocalLength;
    /// <summary>Exposure compared to the correct exposure, in stops (+ = brighter).</summary>
    public float ExposureOffsetEV { get; private set; }

    private ColorAdjustments colorAdjustments;
    private DepthOfField depthOfField;
    private FilmGrain filmGrain;
    private WhiteBalance whiteBalance;

    /// <summary>Camera white balance in Kelvin. Matching it to the lights' colour temperature gives neutral colours.</summary>
    public float WhiteBalanceKelvin { get; private set; } = 5500f;

    [Header("Capture")]
    [Tooltip("In-scene preview. If empty, capturing falls back to loading the preview scene.")]
    public CaptureOverlay captureOverlay;

    void Start()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        WebSupport.UseSrgbViewfinder(targetCamera, viewfinderRect);

        defaultPosition = transform.position;
        defaultRotation = transform.rotation;
        defaultFOV = targetCamera.fieldOfView;

        ReadAngles();

        SetupVolume();

        SetupSlider(focalLengthSlider, 24f, 200f, false, DefaultFocalLength, UpdateFocalLength);
        SetupSlider(apertureSlider, 0, ApertureStops.Length - 1, true, System.Array.IndexOf(ApertureStops, RefAperture), UpdateAperture);
        SetupSlider(shutterSlider, 0, ShutterStops.Length - 1, true, System.Array.IndexOf(ShutterStops, RefShutter), UpdateShutter);
        SetupSlider(isoSlider, 0, IsoStops.Length - 1, true, System.Array.IndexOf(IsoStops, RefIso), UpdateISO);
        SetupSlider(focusSlider, 0.5f, 20f, false, FocusDistance, UpdateFocus);
        SetupSlider(whiteBalanceSlider, 25f, 100f, true, WhiteBalanceKelvin / 100f, UpdateWhiteBalance);
        FocusOnModel();

        // Apply the starting values (the slider values were set before the listeners existed)
        if (focalLengthSlider == null) UpdateFocalLength(DefaultFocalLength);
        RefreshAll();

        Cursor.lockState = CursorLockMode.None;
    }

#if UNITY_EDITOR
    /// <summary>Shows the starting settings on the sliders and read-outs while editing the scene.</summary>
    public void ShowStartSettings()
    {
        SetupSlider(focalLengthSlider, 24f, 200f, false, DefaultFocalLength, UpdateFocalLength);
        SetupSlider(apertureSlider, 0, ApertureStops.Length - 1, true, System.Array.IndexOf(ApertureStops, RefAperture), UpdateAperture);
        SetupSlider(shutterSlider, 0, ShutterStops.Length - 1, true, System.Array.IndexOf(ShutterStops, RefShutter), UpdateShutter);
        SetupSlider(isoSlider, 0, IsoStops.Length - 1, true, System.Array.IndexOf(IsoStops, RefIso), UpdateISO);
        SetupSlider(focusSlider, 0.5f, 20f, false, FocusDistance, UpdateFocus);
        SetupSlider(whiteBalanceSlider, 25f, 100f, true, WhiteBalanceKelvin / 100f, UpdateWhiteBalance);
        FocusOnModel();
        RefreshAll();
    }
#endif

    void SetupSlider(Slider slider, float min, float max, bool whole, float value, UnityEngine.Events.UnityAction<float> onChange)
    {
        if (slider == null) return;
        slider.onValueChanged.RemoveListener(onChange);
        slider.wholeNumbers = whole;
        slider.minValue = min;
        slider.maxValue = max;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(onChange);
    }

    void RefreshAll()
    {
        if (focalLengthSlider != null) UpdateFocalLength(focalLengthSlider.value);
        if (apertureSlider != null) UpdateAperture(apertureSlider.value);
        if (shutterSlider != null) UpdateShutter(shutterSlider.value);
        if (isoSlider != null) UpdateISO(isoSlider.value);
        if (focusSlider != null) UpdateFocus(focusSlider.value);
        if (whiteBalanceSlider != null) UpdateWhiteBalance(whiteBalanceSlider.value);
        ApplyEffects();
    }

    // Post-processing overrides driven by the camera settings. volume.profile makes a
    // runtime copy, so the profile asset on disk is never changed by playing.
    void SetupVolume()
    {
        if (cameraVolume == null)
        {
            Debug.LogWarning("CameraParameterController: no camera Volume assigned, so aperture/shutter/ISO only change the readouts.");
            return;
        }

        var profile = cameraVolume.profile;
        if (!profile.TryGet(out colorAdjustments)) colorAdjustments = profile.Add<ColorAdjustments>();
        if (!profile.TryGet(out depthOfField)) depthOfField = profile.Add<DepthOfField>();
        if (!profile.TryGet(out filmGrain)) filmGrain = profile.Add<FilmGrain>();
        if (!profile.TryGet(out whiteBalance)) whiteBalance = profile.Add<WhiteBalance>();
        whiteBalance.temperature.overrideState = true;

        colorAdjustments.postExposure.overrideState = true;
        depthOfField.mode.overrideState = true;
        depthOfField.mode.value = DepthOfFieldMode.Bokeh;
        depthOfField.focusDistance.overrideState = true;
        depthOfField.focalLength.overrideState = true;
        depthOfField.aperture.overrideState = true;
        filmGrain.type.overrideState = true;
        filmGrain.type.value = FilmGrainLookup.Medium3;
        filmGrain.intensity.overrideState = true;
        filmGrain.response.overrideState = true;
        filmGrain.response.value = 0.8f;
    }

    void ApplyEffects()
    {
        // Exposure: EV100 = log2(N^2 / t) - log2(ISO / 100). Compare with the reference settings.
        float ev = Mathf.Log(Aperture * Aperture / ShutterSeconds, 2f) - Mathf.Log(Iso / 100f, 2f);
        float refEv = Mathf.Log(RefAperture * RefAperture / RefShutter, 2f) - Mathf.Log(RefIso / 100f, 2f);
        ExposureOffsetEV = refEv - ev;

        if (exposureMeterText != null)
        {
            float shown = Mathf.Round(ExposureOffsetEV * 3f) / 3f; // light meters show 1/3 stops
            string verdict = Mathf.Abs(shown) < 0.34f ? "Correct" : shown > 0 ? "Too bright" : "Too dark";
            exposureMeterText.text = $"Exposure: {shown:+0.0;-0.0;0.0} EV ({verdict})";
            exposureMeterText.color = Mathf.Abs(shown) < 0.34f ? new Color(0.45f, 0.9f, 0.55f)
                                    : Mathf.Abs(shown) < 1.5f ? new Color(1f, 0.8f, 0.35f) : new Color(1f, 0.45f, 0.4f);
        }

        if (colorAdjustments != null)
            colorAdjustments.postExposure.value = Mathf.Clamp(ExposureOffsetEV, -6f, 6f);

        if (depthOfField != null)
        {
            depthOfField.focusDistance.value = FocusDistance;
            depthOfField.focalLength.value = FocalLength;
            depthOfField.aperture.value = Aperture;
        }

        if (whiteBalance != null)
        {
            // Setting the camera to a lower Kelvin cools the picture (cancels warm light), higher warms it
            whiteBalance.temperature.value = Mathf.Clamp((WhiteBalanceKelvin - 5500f) * WhiteBalanceScale, -100f, 100f);
        }

        if (filmGrain != null)
        {
            // Noise starts to show from ISO 800 and grows with each stop
            float stopsAbove400 = Mathf.Log(Iso / 400f, 2f);
            filmGrain.intensity.value = Mathf.Clamp01(stopsAbove400 / 4f) * 0.8f;
        }
    }

    void Update()
    {
        // Don't move the camera while the capture preview, a dialog or the guided tour is on screen
        if ((captureOverlay != null && captureOverlay.IsOpen) || ConfirmDialog.IsOpen || GuidedTour.IsOpen)
        {
            isDraggingInViewfinder = false;
            lookDrag = orbitDrag = false;
            KeyMoving = false;
            return;
        }

        HandleKeys();
        HandleMouse();
        HandleScrollZoom();
    }

    // ------------------------------------------------------------ drone / tripod controls
    //  Move:  W/S forward-back, A/D left-right, Q/E down-up (Shift = faster), or the on-screen pad
    //  Aim:   drag in the viewfinder (left or right button) or the arrow keys = pan and tilt
    //         Z / C = roll (dutch angle), X = level the horizon
    //  Alt + drag = orbit around the model, mouse wheel = zoom (focal length)
    [Header("Drone Controls")]
    [Tooltip("Metres per second when moving with the keys or the on-screen pad.")]
    public float moveSpeedMps = 1.2f;
    [Tooltip("Degrees per unit of mouse movement while dragging to aim.")]
    public float lookSpeed = 2.4f;
    [Tooltip("Degrees per second for the arrow keys and the roll keys.")]
    public float keyTurnSpeed = 45f;
    public float minHeight = 0.2f, maxHeight = 4.5f;

    /// <summary>Hold input from the on-screen pad: x = right, y = up, z = forward (each -1..1).</summary>
    [System.NonSerialized] public Vector3 padMove;
    /// <summary>Hold input from the on-screen roll buttons (+1 = roll left, -1 = roll right).</summary>
    [System.NonSerialized] public float padRoll;
    /// <summary>Same as padMove / padRoll, written every frame by the camera panel's hold buttons.</summary>
    [System.NonSerialized] public Vector3 uiMove;
    [System.NonSerialized] public float uiRoll;

    /// <summary>True while the camera is moved by keys, pad or the mouse wheel (one undo step per move).</summary>
    public static bool KeyMoving { get; private set; }

    float yaw, pitch, roll;
    bool lookDrag, orbitDrag;
    float lastScrollTime = -10f;

    public float Yaw => yaw;
    public float Pitch => pitch;
    public float Roll => roll;

    static bool Key(KeyCode k) => Input.GetKey(k);
    static bool CmdHeld => Key(KeyCode.LeftCommand) || Key(KeyCode.RightCommand) || Key(KeyCode.LeftControl) || Key(KeyCode.RightControl);
    static bool ShiftHeld => Key(KeyCode.LeftShift) || Key(KeyCode.RightShift);
    static bool AltHeld => Key(KeyCode.LeftAlt) || Key(KeyCode.RightAlt);

    void ReadAngles()
    {
        var e = transform.eulerAngles;
        yaw = e.y;
        pitch = Mathf.DeltaAngle(0f, e.x);
        roll = Mathf.DeltaAngle(0f, e.z);
    }

    void ApplyAngles()
    {
        pitch = Mathf.Clamp(pitch, -85f, 85f);
        roll = Mathf.Clamp(Mathf.DeltaAngle(0f, roll), -45f, 45f);
        transform.rotation = Quaternion.Euler(pitch, yaw, roll);
    }

    void HandleKeys()
    {
        Vector3 mv = padMove + uiMove;
        float turnX = 0f, turnY = 0f, rollIn = padRoll + uiRoll;
        bool keys = !UIKit.TypingInField() && !CmdHeld;
        if (keys)
        {
            if (Key(KeyCode.W)) mv.z += 1f;
            if (Key(KeyCode.S)) mv.z -= 1f;
            if (Key(KeyCode.D)) mv.x += 1f;
            if (Key(KeyCode.A)) mv.x -= 1f;
            if (Key(KeyCode.E)) mv.y += 1f;
            if (Key(KeyCode.Q)) mv.y -= 1f;
            if (Key(KeyCode.RightArrow)) turnX += 1f;
            if (Key(KeyCode.LeftArrow)) turnX -= 1f;
            if (Key(KeyCode.UpArrow)) turnY += 1f;
            if (Key(KeyCode.DownArrow)) turnY -= 1f;
            if (Key(KeyCode.Z)) rollIn += 1f;
            if (Key(KeyCode.C)) rollIn -= 1f;
            if (Input.GetKeyDown(KeyCode.X)) LevelHorizon();
        }
        mv = Vector3.ClampMagnitude(mv, 1.4f);
        bool moving = mv.sqrMagnitude > 0f || turnX != 0f || turnY != 0f || rollIn != 0f;
        KeyMoving = moving || Time.unscaledTime - lastScrollTime < 0.5f;
        if (!moving) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f); // no jump after a slow frame
        if (mv.sqrMagnitude > 0f)
        {
            // Forward and sideways stay level (like walking a tripod), up/down is straight up
            Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            float speed = moveSpeedMps * (ShiftHeld ? 2.5f : 1f);
            MoveTo(transform.position + (fwd * mv.z + right * mv.x + Vector3.up * mv.y) * speed * dt);
        }
        if (turnX != 0f || turnY != 0f || rollIn != 0f)
        {
            float t = keyTurnSpeed * (ShiftHeld ? 2f : 1f) * dt;
            yaw += turnX * t;
            pitch -= turnY * t;
            roll += rollIn * t * 0.6f;
            ApplyAngles();
        }
    }

    void MoveTo(Vector3 p)
    {
        float half = StudioRoom.Instance != null ? StudioRoom.Instance.HalfFloor - 0.2f : 8f;
        p.x = Mathf.Clamp(p.x, -half, half);
        p.z = Mathf.Clamp(p.z, -half, half);
        p.y = Mathf.Clamp(p.y, minHeight, maxHeight);
        transform.position = p;
    }

    void HandleMouse()
    {
        bool left = Input.GetMouseButtonDown(0), right = Input.GetMouseButtonDown(1);
        if (left || right)
        {
            bool inView = viewfinderRect == null ||
                          (RectTransformUtility.RectangleContainsScreenPoint(viewfinderRect, Input.mousePosition, null) && !PointerOverOtherUI());
            isDraggingInViewfinder = inView;
            if (inView)
            {
                ReadAngles();
                if (right) lookDrag = true;
                else if (AltHeld) orbitDrag = true;
                else
                {
                    // Click on a light / model / prop picks it; empty space aims the camera
                    if (TryViewfinderRay(out Ray downRay)) BeginPick(downRay);
                    if (!draggingLight && !draggingModel && !draggingProp) lookDrag = true;
                }
            }
        }

        if (draggingLight || draggingModel || draggingProp)
        {
            bool held = Input.GetMouseButton(0);
            if (held && TryViewfinderRay(out Ray dragRay))
            {
                if (draggingLight) StudioLightManager.Instance?.Drag(dragRay);
                else if (draggingModel) StudioModelManager.Instance?.Drag(dragRay);
                else StudioPropManager.Instance?.Drag(dragRay);
            }
            if (!held)
            {
                if (draggingLight) StudioLightManager.Instance?.EndDrag();
                if (draggingModel) StudioModelManager.Instance?.EndDrag();
                if (draggingProp) StudioPropManager.Instance?.EndDrag();
                draggingLight = draggingModel = draggingProp = false;
                isDraggingInViewfinder = false;
            }
            return;
        }

        if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1))
        {
            isDraggingInViewfinder = lookDrag = orbitDrag = false;
            return;
        }

        WebSupport.MouseAxes(out float mx, out float my);
        if (mx == 0f && my == 0f) return;

        if (orbitDrag) Orbit(mx * lookSpeed * 1.5f, my * lookSpeed * 1.5f);
        else if (lookDrag)
        {
            yaw += mx * lookSpeed;
            pitch -= my * lookSpeed;
            ApplyAngles();
        }
    }

    Transform OrbitTarget()
    {
        var models = StudioModelManager.Instance;
        if (models != null && models.Selected != null && models.Selected.Head != null) return models.Selected.Head;
        return focusTarget;
    }

    // Swing round the model at the same distance, still looking at it
    void Orbit(float dYaw, float dPitch)
    {
        var target = OrbitTarget();
        if (target == null) return;
        Vector3 pivot = target.position;
        Vector3 off = transform.position - pivot;
        off = Quaternion.AngleAxis(dYaw, Vector3.up) * off;
        Vector3 side = Vector3.Cross(Vector3.up, off).normalized;
        Vector3 tilted = Quaternion.AngleAxis(dPitch, side) * off;
        if (Vector3.Angle(tilted, Vector3.up) > 8f && Vector3.Angle(tilted, Vector3.down) > 8f) off = tilted;
        MoveTo(pivot + off);
        AimAt(pivot);
    }

    void AimAt(Vector3 point)
    {
        Vector3 d = point - transform.position;
        if (d.sqrMagnitude < 1e-6f) return;
        yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        pitch = -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        ApplyAngles();
    }

    // Mouse wheel over the viewfinder = zoom the lens (focal length), like turning a zoom ring
    void HandleScrollZoom()
    {
        float s = Input.mouseScrollDelta.y;
        if (s == 0f || viewfinderRect == null) return;
        if (!RectTransformUtility.RectangleContainsScreenPoint(viewfinderRect, Input.mousePosition, null) || PointerOverOtherUI()) return;
        s = Mathf.Clamp(s, -3f, 3f);
        float mm = Mathf.Clamp(FocalLength * Mathf.Pow(1.06f, s), 24f, 200f);
        if (focalLengthSlider != null) focalLengthSlider.value = mm;
        else UpdateFocalLength(mm);
        lastScrollTime = Time.unscaledTime;
        KeyMoving = true;
    }

    /// <summary>Turn the camera to look at the selected model's face (keeps the roll).</summary>
    public void LookAtModel()
    {
        var t = OrbitTarget();
        if (t == null) return;
        ReadAngles();
        AimAt(t.position);
    }

    /// <summary>Straighten the horizon (roll back to 0).</summary>
    public void LevelHorizon()
    {
        ReadAngles();
        roll = 0f;
        ApplyAngles();
    }

    /// <summary>Distance from the camera to the model it orbits / looks at, in metres.</summary>
    public float DistanceToModel
    {
        get
        {
            var t = OrbitTarget();
            return t == null ? 0f : Vector3.Distance(transform.position, t.position);
        }
    }

    [Header("Picking")]
    [Tooltip("A click this close (in screen pixels) to a light's stand or head selects it.")]
    public float pickRadiusPixels = 30f;

    // Click in the viewfinder: what is under the mouse? Lights always; models on the Model tab,
    // props on the Studio tab. Lights are also found when the click is just next to them.
    void BeginPick(Ray ray)
    {
        var lights = StudioLightManager.Instance;
        var models = StudioModelManager.Instance;
        var props = StudioPropManager.Instance;

        Physics.SyncTransforms();
        var hits = Physics.RaycastAll(ray, 100f);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        float hitDistance = hits.Length > 0 ? hits[0].distance : float.MaxValue;
        if (hits.Length > 0)
        {
            var c = hits[0].collider;
            var l = c.GetComponentInParent<StudioLight>();
            if (l != null && lights != null) { lights.BeginDrag(l, ray); draggingLight = true; return; }
            var m = c.GetComponentInParent<StudioModel>();
            if (m != null && models != null && models.Editing) { models.BeginDrag(m, ray); draggingModel = true; return; }
            var p = c.GetComponentInParent<StudioProp>();
            if (p != null && props != null && props.Editing) { props.BeginDrag(p, ray); draggingProp = true; return; }
        }

        // Nothing clickable exactly under the mouse: take the nearest light on screen
        if (lights != null && NearestLightOnScreen(Input.mousePosition, hitDistance, out var near))
        {
            lights.BeginDrag(near, ray);
            draggingLight = true;
        }
    }

    bool NearestLightOnScreen(Vector2 mouse, float maxDepth, out StudioLight best)
    {
        best = null;
        var lights = StudioLightManager.Instance;
        if (lights == null || targetCamera == null) return false;
        float scale = viewfinderRect != null ? viewfinderRect.lossyScale.x : 1f;
        float bestD = pickRadiusPixels * Mathf.Max(0.5f, scale);
        foreach (var l in lights.Lights)
        {
            if (l == null || l.Head == null) continue;
            Vector3 foot = l.transform.position, head = l.Head.position;
            // Skip lights hidden behind whatever the ray hit first (e.g. the model)
            if (Vector3.Distance(targetCamera.transform.position, head) > maxDepth + 0.5f &&
                Vector3.Distance(targetCamera.transform.position, foot) > maxDepth + 0.5f) continue;
            if (!WorldToViewfinderScreen(foot, out var a) || !WorldToViewfinderScreen(head, out var b)) continue;
            float d = DistanceToSegment(mouse, a, b);
            if (d < bestD) { bestD = d; best = l; }
        }
        return best != null;
    }

    static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude < 1e-4f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    /// <summary>Screen position of a world point as drawn in the viewfinder image.</summary>
    public bool WorldToViewfinderScreen(Vector3 world, out Vector2 screen)
    {
        screen = default;
        if (viewfinderRect == null || targetCamera == null) return false;
        Vector3 vp = targetCamera.WorldToViewportPoint(world);
        if (vp.z <= 0f) return false;
        var corners = new Vector3[4];
        viewfinderRect.GetWorldCorners(corners); // overlay canvas: world = screen pixels
        screen = new Vector2(Mathf.Lerp(corners[0].x, corners[2].x, vp.x), Mathf.Lerp(corners[0].y, corners[2].y, vp.y));
        return true;
    }

    // Is the mouse over a panel drawn on top of the viewfinder (top view map, tool bar...)?
    bool PointerOverOtherUI()
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        if (es == null) return false;
        var data = new UnityEngine.EventSystems.PointerEventData(es) { position = Input.mousePosition };
        var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
        es.RaycastAll(data, results);
        if (results.Count == 0) return false;
        return viewfinderRect == null || results[0].gameObject != viewfinderRect.gameObject;
    }

    /// <summary>Ray into the studio through the mouse position on the viewfinder image.</summary>
    public bool TryViewfinderRay(out Ray ray)
    {
        ray = default;
        if (viewfinderRect == null || targetCamera == null) return false;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(viewfinderRect, Input.mousePosition, null, out Vector2 local))
            return false;
        Rect r = viewfinderRect.rect;
        Vector2 uv = new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
        if (uv.x < 0f || uv.x > 1f || uv.y < 0f || uv.y > 1f) return false;
        ray = targetCamera.ViewportPointToRay(uv);
        return true;
    }

    // ------------------------------------------------------------ state (undo / reset / top view)
    public int ApertureIndex => System.Array.IndexOf(ApertureStops, Aperture);
    public int ShutterIndex => System.Array.IndexOf(ShutterStops, ShutterSeconds);
    public int IsoIndex => System.Array.IndexOf(IsoStops, Iso);
    public Vector3 DefaultPosition => defaultPosition;
    public Quaternion DefaultRotation => defaultRotation;

    /// <summary>Put the camera at a position / rotation (keeps the mouse-look angles in step).</summary>
    public void SetView(Vector3 position, Quaternion rotation)
    {
        transform.SetPositionAndRotation(position, rotation);
        ReadAngles();
    }

    /// <summary>Apply every lens / exposure setting at once (through the sliders when they exist).</summary>
    public void SetSettings(float focalLength, int apertureIndex, int shutterIndex, int isoIndex, float whiteBalanceKelvin, float focusMetres)
    {
        if (focalLengthSlider != null) focalLengthSlider.value = focalLength; else UpdateFocalLength(focalLength);
        if (apertureSlider != null) apertureSlider.value = apertureIndex; else UpdateAperture(apertureIndex);
        if (shutterSlider != null) shutterSlider.value = shutterIndex; else UpdateShutter(shutterIndex);
        if (isoSlider != null) isoSlider.value = isoIndex; else UpdateISO(isoIndex);
        if (whiteBalanceSlider != null) whiteBalanceSlider.value = whiteBalanceKelvin / 100f; else UpdateWhiteBalance(whiteBalanceKelvin / 100f);
        if (focusSlider != null) focusSlider.value = focusMetres; else UpdateFocus(focusMetres);
    }

    /// <summary>True while the mouse is dragging something in the viewfinder (camera, light, model or prop).</summary>
    public bool IsInteracting => isDraggingInViewfinder || lookDrag || orbitDrag || draggingLight || draggingModel || draggingProp;

    // Old tool buttons (hidden now: every control works at any time)
    public void SetModeRotate() { currentMode = CamMode.Rotate; }
    public void SetModePan() { currentMode = CamMode.Pan; }
    public void SetModeZoom() { currentMode = CamMode.Zoom; }

    public void ResetCameraPosition()
    {
        transform.position = defaultPosition;
        transform.rotation = defaultRotation;
        if (focalLengthSlider != null) focalLengthSlider.value = DefaultFocalLength;
        else if (targetCamera != null) targetCamera.fieldOfView = defaultFOV;
        ReadAngles();
        FocusOnModel();
    }

    // Toolbar "Focus" button: autofocus on the model, like half-pressing the shutter
    public void FocusOnModel()
    {
        // Focus on the selected model when there are several
        Transform target = focusTarget;
        var models = StudioModelManager.Instance;
        if (models != null && models.Selected != null && models.Selected.Head != null) target = models.Selected.Head;
        if (target == null || targetCamera == null) return;
        float d = Vector3.Distance(targetCamera.transform.position, target.position);
        if (focusSlider != null) focusSlider.value = Mathf.Clamp(d, focusSlider.minValue, focusSlider.maxValue);
        else UpdateFocus(d);
    }

    public void UpdateFocalLength(float mmValue)
    {
        FocalLength = mmValue;
        // Same field of view as a real lens on a full-frame sensor
        if (targetCamera != null) targetCamera.fieldOfView = Camera.FocalLengthToFieldOfView(mmValue, sensorHeightMm);
        if (focalLengthValueText != null) focalLengthValueText.text = Mathf.Round(mmValue) + " mm";
        ApplyEffects();
    }

    public void UpdateAperture(float index)
    {
        Aperture = ApertureStops[StopIndex(index, ApertureStops.Length)];
        if (apertureValueText != null) apertureValueText.text = "f/" + (Aperture < 10f ? Aperture.ToString("0.#") : Aperture.ToString("0"));
        ApplyEffects();
    }

    public void UpdateShutter(float index)
    {
        ShutterSeconds = ShutterStops[StopIndex(index, ShutterStops.Length)];
        if (shutterValueText != null)
            shutterValueText.text = ShutterSeconds >= 1f ? "1\"" : "1/" + Mathf.RoundToInt(1f / ShutterSeconds);
        ApplyEffects();
    }

    public void UpdateISO(float index)
    {
        Iso = IsoStops[StopIndex(index, IsoStops.Length)];
        if (isoValueText != null) isoValueText.text = Iso.ToString();
        ApplyEffects();
    }

    [Tooltip("URP White Balance units per Kelvin away from daylight (5500 K).")]
    public float WhiteBalanceScale = 0.025f;

    public void UpdateWhiteBalance(float kelvinOver100)
    {
        WhiteBalanceKelvin = Mathf.Round(kelvinOver100) * 100f;
        if (whiteBalanceValueText != null) whiteBalanceValueText.text = Mathf.RoundToInt(WhiteBalanceKelvin) + " K";
        ApplyEffects();
    }

    public void UpdateFocus(float metres)
    {
        FocusDistance = metres;
        if (focusValueText != null) focusValueText.text = metres.ToString("0.0") + " m";
        ApplyEffects();
    }

    static int StopIndex(float value, int count) => Mathf.Clamp(Mathf.RoundToInt(value), 0, count - 1);

    /// <summary>Raised after a photo has been taken (used by the tutorial).</summary>
    public static event System.Action PhotoCaptured;

    /// <summary>Back to the starting camera settings (lens, aperture, shutter, ISO, white balance).</summary>
    public void ResetSettings()
    {
        if (focalLengthSlider != null) focalLengthSlider.value = DefaultFocalLength; else UpdateFocalLength(DefaultFocalLength);
        if (apertureSlider != null) apertureSlider.value = System.Array.IndexOf(ApertureStops, RefAperture);
        if (shutterSlider != null) shutterSlider.value = System.Array.IndexOf(ShutterStops, RefShutter);
        if (isoSlider != null) isoSlider.value = System.Array.IndexOf(IsoStops, RefIso);
        if (whiteBalanceSlider != null) whiteBalanceSlider.value = 55f;
        FocusOnModel();
    }

    public void CapturePhoto()
    {
        RenderTexture activeTex = targetCamera != null ? targetCamera.targetTexture : null;
        Texture2D photoForPreview = null;

        if (activeTex != null)
        {
            // Render a clean frame without helpers such as the light selection ring
            var lightsForCapture = StudioLightManager.Instance;
            if (lightsForCapture != null) lightsForCapture.SetHelpersVisible(false);
            var modelsForCapture = StudioModelManager.Instance;
            if (modelsForCapture != null) modelsForCapture.SetHelpersVisible(false);
            var propsForCapture = StudioPropManager.Instance;
            if (propsForCapture != null) propsForCapture.SetHelpersVisible(false);
            var tutorialForCapture = TutorialManager.Instance;
            if (tutorialForCapture != null) tutorialForCapture.SetHelpersVisible(false);
            targetCamera.Render();
            if (tutorialForCapture != null) tutorialForCapture.SetHelpersVisible(true);
            if (lightsForCapture != null) lightsForCapture.SetHelpersVisible(true);
            if (modelsForCapture != null) modelsForCapture.SetHelpersVisible(true);
            if (propsForCapture != null) propsForCapture.SetHelpersVisible(true);

            RenderTexture currentRT = RenderTexture.active;
            RenderTexture.active = activeTex;

            Texture2D photoTex = new Texture2D(activeTex.width, activeTex.height, TextureFormat.RGB24, false);
            photoTex.ReadPixels(new Rect(0, 0, activeTex.width, activeTex.height), 0, 0);
            photoTex.Apply();

            RenderTexture.active = currentRT;
            photoForPreview = photoTex;

            if (PhotoManager.Instance != null)
            {
                // Free the previous capture so repeated shots don't leak GPU memory
                if (PhotoManager.Instance.capturedPhoto != null)
                    Destroy(PhotoManager.Instance.capturedPhoto);
                PhotoManager.Instance.capturedPhoto = photoTex;
                Debug.Log("Photo captured and stored successfully!");
            }
            else
            {
                Debug.LogError("PhotoManager instance is missing in the studio scene!");
            }
        }
        else
        {
            Debug.LogError("Target Camera or Target Texture is missing on CameraParameterController!");
        }

        if (photoForPreview != null) PhotoCaptured?.Invoke();

        if (captureOverlay != null)
        {
            // Preview inside the workspace so the studio set-up is not lost
            captureOverlay.Show(photoForPreview);
        }
        else
        {
            SceneManager.LoadScene("Scene6_7_PreviewEvaluation");
        }
    }
}