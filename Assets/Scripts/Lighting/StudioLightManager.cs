using System;
using System.Collections.Generic;
using UnityEngine;

// Owns every studio light and reflector: add / remove / select, drag on the floor,
// the dimmable room (ceiling) light, and the bounce light of reflectors.
public class StudioLightManager : MonoBehaviour
{
    public static StudioLightManager Instance { get; private set; }

    [Header("Subject")]
    [Tooltip("Model root; lights are placed around this point.")]
    public Transform subject;
    [Tooltip("Where auto-aimed lights point, e.g. the model's head bone.")]
    public Transform aimTarget;
    public float aimOffsetY = -0.08f;
    public float floorY = 0f;
    [Tooltip("Lights can be dragged within this half size around the world origin (the studio floor).")]
    public Vector2 floorHalfSize = new Vector2(3.7f, 3.4f);
    [Tooltip("Lights stay in front of this Z (the backdrop). Set by StudioRoom.")]
    public float backLimitZ = -100f;

    [Header("Room light")]
    public Light roomLight;
    public float roomLightMaxIntensity = 30f;
    [Range(0f, 1f)] public float roomLightLevel = 0.15f;

    [Header("Limits")]
    public int maxLights = 8;
    public int maxReflectors = 4;

    [Header("Start-up")]
    [Tooltip("Create a single softbox key light when the studio opens.")]
    public bool createDefaultKeyLight = true;

    [Header("Materials")]
    public Material standMaterial;
    public Material modifierMaterial;
    public Material faceMaterial;
    public Material highlightMaterial;
    public Material reflectorWhiteMaterial;
    public Material reflectorSilverMaterial;
    public Material reflectorGoldMaterial;
    public Color selectionColor = new Color(0.25f, 1f, 0.45f);

    [Tooltip("Extra strength for reflector bounce so its effect is easy to see while learning.")]
    public float reflectorGain = 2.5f;

    public readonly List<StudioLight> Lights = new List<StudioLight>();
    public StudioLight Selected { get; private set; }

    /// <summary>Raised when lights are added/removed, the selection changes or a light is moved.</summary>
    public event Action Changed;

    int lightCounter, reflectorCounter;
    Vector3 lastCenter, lastAim;
    bool hasCenter;
    StudioLight dragging;
    Vector3 dragOffset;

    // With several models the lights work around the middle of the group
    public Vector3 SubjectFloorPoint
    {
        get
        {
            var models = StudioModelManager.Instance;
            Vector3 p = models != null && models.Count > 0 ? models.GroupFloorCenter
                      : subject != null ? subject.position : Vector3.zero;
            p.y = floorY;
            return p;
        }
    }

    public Vector3 AimPoint
    {
        get
        {
            var models = StudioModelManager.Instance;
            if (models != null && models.TryGroupHead(out var head)) return head + Vector3.up * aimOffsetY;
            return aimTarget != null ? aimTarget.position + Vector3.up * aimOffsetY : SubjectFloorPoint + Vector3.up * 1.5f;
        }
    }

    public int LightCount => Lights.FindAll(l => l.kind == StudioLight.Kind.Light).Count;
    public int ReflectorCount => Lights.FindAll(l => l.kind == StudioLight.Kind.Reflector).Count;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        SetRoomLight(roomLightLevel);
        AdoptSceneLights();
        if (createDefaultKeyLight && Lights.Count == 0)
        {
            var key = AddLight();
            key.role = "Key";
            Select(key);
        }
    }

    // Lights placed in the scene (children of this object) start with the settings in their Inspector
    void AdoptSceneLights()
    {
        foreach (var l in GetComponentsInChildren<StudioLight>())
        {
            if (Lights.Contains(l)) continue;
            Lights.Add(l);
            if (l.kind == StudioLight.Kind.Light) lightCounter++; else reflectorCounter++;
            l.Init(this);
        }
        if (Selected == null && Lights.Count > 0) Select(Lights[0]);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------ add / remove / select
    public StudioLight AddLight(LightModifier modifier = LightModifier.Softbox, float angle = 45f, float distance = 2.2f, float height = 2.0f)
    {
        if (LightCount >= maxLights) return null;
        var l = Create(StudioLight.Kind.Light, "Light " + (++lightCounter));
        l.modifier = modifier;
        l.angle = angle;
        l.distance = distance;
        l.height = height;
        l.Init(this);
        Select(l);
        return l;
    }

    public StudioLight AddReflector(float angle = -50f, float distance = 1.4f, float height = 1.2f)
    {
        if (ReflectorCount >= maxReflectors) return null;
        var r = Create(StudioLight.Kind.Reflector, "Reflector " + (++reflectorCounter));
        r.angle = angle;
        r.distance = distance;
        r.height = height;
        r.Init(this);
        Select(r);
        return r;
    }

    StudioLight Create(StudioLight.Kind kind, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var l = go.AddComponent<StudioLight>();
        l.kind = kind;
        l.displayName = name;
        Lights.Add(l);
        return l;
    }

    public void Remove(StudioLight l)
    {
        if (l == null) return;
        Lights.Remove(l);
        if (Selected == l) Selected = null;
        StudioLight.SafeDestroy(l.gameObject);
        if (Selected == null && Lights.Count > 0) Select(Lights[Lights.Count - 1]);
        else NotifyChanged();
    }

    public void RemoveSelected() => Remove(Selected);

    public void Select(StudioLight l)
    {
        if (Selected != null) Selected.SetHighlight(false, selectionColor);
        Selected = l;
        if (Selected != null) Selected.SetHighlight(true, selectionColor);
        NotifyChanged();
    }

    public void NotifyChanged() => Changed?.Invoke();

    public void Rename(StudioLight l, string newName)
    {
        if (l == null || string.IsNullOrWhiteSpace(newName)) return;
        l.displayName = newName.Trim();
        l.gameObject.name = l.displayName;
        NotifyChanged();
    }

    /// <summary>The light that puts the most light on a point (used to angle reflectors).</summary>
    public StudioLight StrongestLightAt(Vector3 point)
    {
        StudioLight best = null;
        float bestE = 0f;
        foreach (var l in Lights)
        {
            if (l.kind != StudioLight.Kind.Light || l.Head == null) continue;
            float d2 = Mathf.Max((l.Head.position - point).sqrMagnitude, 0.25f);
            float e = l.TotalIntensity / d2;
            if (e > bestE) { bestE = e; best = l; }
        }
        return best;
    }

    // ------------------------------------------------------------ room light
    public void SetRoomLight(float level)
    {
        roomLightLevel = Mathf.Clamp01(level);
        if (roomLight != null)
        {
            roomLight.intensity = roomLightMaxIntensity * roomLightLevel;
            roomLight.enabled = roomLightLevel > 0.001f;
        }
    }

    // ------------------------------------------------------------ picking & dragging
    public bool Pick(Ray ray, out StudioLight light)
    {
        light = null;
        Physics.SyncTransforms(); // lights may have moved this frame
        var hits = Physics.RaycastAll(ray, 100f);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            light = h.collider.GetComponentInParent<StudioLight>();
            if (light != null) return true;
            // Stop at the first solid non-light object (e.g. the backdrop)
            return false;
        }
        return false;
    }

    public bool BeginDrag(Ray ray)
    {
        if (!Pick(ray, out var l)) return false;
        Select(l);
        dragging = l;
        dragOffset = FloorHit(ray, out var p) ? l.transform.position - p : Vector3.zero;
        return true;
    }

    public void Drag(Ray ray)
    {
        if (dragging == null || !FloorHit(ray, out var p)) return;
        Vector3 target = p + dragOffset;
        target.x = Mathf.Clamp(target.x, -floorHalfSize.x, floorHalfSize.x);
        target.z = Mathf.Clamp(target.z, Mathf.Max(-floorHalfSize.y, backLimitZ), floorHalfSize.y);
        dragging.SetFloorPosition(target);
        NotifyChanged();
    }

    /// <summary>Move a light's stand to a floor point (used by the top view map).</summary>
    public void MoveTo(StudioLight l, Vector3 world)
    {
        if (l == null) return;
        world.x = Mathf.Clamp(world.x, -floorHalfSize.x, floorHalfSize.x);
        world.z = Mathf.Clamp(world.z, Mathf.Max(-floorHalfSize.y, backLimitZ), floorHalfSize.y);
        l.SetFloorPosition(world);
        NotifyChanged();
    }

    /// <summary>Start dragging a light chosen some other way (screen-space pick).</summary>
    public void BeginDrag(StudioLight l, Ray ray)
    {
        Select(l);
        dragging = l;
        dragOffset = FloorHit(ray, out var p) ? l.transform.position - p : Vector3.zero;
        dragOffset.y = 0f;
    }

    public void EndDrag() => dragging = null;
    public bool IsDragging => dragging != null;

    bool FloorHit(Ray ray, out Vector3 point)
    {
        var plane = new Plane(Vector3.up, new Vector3(0f, floorY, 0f));
        if (plane.Raycast(ray, out float t) && t < 200f)
        {
            point = ray.GetPoint(t);
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    /// <summary>Hide the selection ring etc. while a photo is captured.</summary>
    public void SetHelpersVisible(bool visible)
    {
        foreach (var l in Lights) l.SetHelperVisible(visible);
    }

    // ------------------------------------------------------------ reflector bounce
    /// <summary>Update aiming and reflector bounce now (before an off-frame render).</summary>
    public void UpdateNow() => LateUpdate();

    void LateUpdate()
    {
        FollowModels();
        foreach (var r in Lights)
        {
            if (r.kind != StudioLight.Kind.Reflector || r.Sources.Count == 0) continue;
            r.UpdateTransform(); // auto-aimed reflectors follow the lights
            UpdateBounce(r);
        }
    }

    // When a model moves or changes pose the stands stay where they are on the floor,
    // but auto-aimed heads keep pointing at the model(s).
    void FollowModels()
    {
        Vector3 c = SubjectFloorPoint, aim = AimPoint;
        if (!hasCenter) { lastCenter = c; lastAim = aim; hasCenter = true; return; }
        bool centerMoved = (c - lastCenter).sqrMagnitude > 1e-6f;
        bool aimMoved = (aim - lastAim).sqrMagnitude > 1e-6f;
        if (!centerMoved && !aimMoved) return;
        lastCenter = c;
        lastAim = aim;
        foreach (var l in Lights)
        {
            if (centerMoved) l.KeepWorldPosition();
            else if (l.kind == StudioLight.Kind.Light) l.UpdateTransform();
        }
        if (centerMoved) NotifyChanged(); // angle / distance read-outs changed
    }

    // A reflector is lit by every light that reaches it and re-emits a fraction of that
    // light (Lambertian bounce: I = rho * E * A / pi). Shadows from the model are ignored.
    void UpdateBounce(StudioLight reflector)
    {
        var bounce = reflector.Sources[0];
        Vector3 panelPos = bounce.transform.position;
        Vector3 normal = reflector.Head.forward;
        // The bounced light travels towards the model
        bounce.transform.rotation = Quaternion.LookRotation(AimPoint - panelPos);
        var surface = StudioLightData.Surfaces[(int)reflector.surface];

        float illuminance = 0f;
        Color colour = Color.black;
        foreach (var l in Lights)
        {
            if (l.kind != StudioLight.Kind.Light) continue;
            foreach (var src in l.Sources)
            {
                Vector3 toPanel = panelPos - src.transform.position;
                float d = toPanel.magnitude;
                if (d < 0.01f) continue;
                Vector3 dir = toPanel / d;
                float facing = Vector3.Dot(normal, -dir);
                if (facing <= 0f) continue; // light hits the back of the panel

                float offAxis = Vector3.Angle(src.transform.forward, dir);
                float cone = 1f - Mathf.InverseLerp(src.innerSpotAngle * 0.5f, src.spotAngle * 0.5f, offAxis);
                float e = src.intensity * cone * facing / Mathf.Max(d * d, 0.25f);
                illuminance += e;
                colour += l.EmittedColor * e;
            }
        }

        const float panelArea = Mathf.PI * 0.5f * 0.5f;
        bounce.intensity = reflectorGain * surface.reflectivity * illuminance * panelArea / Mathf.PI;
        Color c = illuminance > 0f ? (colour / illuminance) * surface.tint : Color.white;
        c.a = 1f;
        bounce.color = c;
        bounce.enabled = bounce.intensity > 0.001f;
    }
}
