using System.Collections.Generic;
using UnityEngine;

// One studio light (flash head on a stand) or one reflector panel.
// Placement is described the way photographers talk about it: an angle around the
// subject, a distance and a height. The head aims at the model automatically, or
// manually with tilt / pan. Visuals are built from primitives at runtime.
public class StudioLight : MonoBehaviour
{
    public enum Kind { Light, Reflector }

    [Header("Identity")]
    public Kind kind = Kind.Light;
    public string displayName = "Light";
    [Tooltip("Optional role used by lessons, e.g. Key, Fill, Rim, Background.")]
    public string role = "";

    [Header("Light")]
    public LightModifier modifier = LightModifier.Softbox;
    [Range(0, 6)] public int powerIndex = 4;
    public float kelvin = StudioLightData.DaylightKelvin;
    public int gelIndex = 0;

    [Header("Reflector")]
    public ReflectorSurface surface = ReflectorSurface.White;

    [Header("Placement (relative to the model)")]
    [Tooltip("Degrees around the model. 0 = in front (camera side), + = camera left, - = camera right, 180 = behind.")]
    public float angle = 45f;
    public float distance = 2.2f;
    public float height = 2f;
    public bool autoAim = true;
    [Tooltip("Degrees down (+) or up (-) when not auto-aiming.")]
    public float tilt = 20f;
    [Tooltip("Degrees left/right of the model when not auto-aiming.")]
    public float pan = 0f;

    public const float MinDistance = 0.6f, MaxDistance = 5f, MaxReach = 10f, MinHeight = 0.3f, MaxHeight = 3.2f;

    /// <summary>All spot lights of this head (several for soft modifiers, one bounce light for reflectors).</summary>
    public readonly List<Light> Sources = new List<Light>();
    public Transform Head { get; private set; }
    /// <summary>Tilt actually used this frame (computed when auto-aiming).</summary>
    public float CurrentTilt { get; private set; }

    StudioLightManager manager;
    Transform visualRoot, modifierRoot, pole;
    readonly List<Renderer> faces = new List<Renderer>();
    LineRenderer ring;
    LightModifier builtModifier = (LightModifier)(-1);
    ReflectorSurface builtSurface = (ReflectorSurface)(-1);
    Renderer panelRenderer;

    public float PowerFraction => StudioLightData.PowerFraction(powerIndex);
    public StudioLightData.ModifierSpec Spec => StudioLightData.Modifiers[(int)modifier];

    public void Init(StudioLightManager owner)
    {
        manager = owner;
        BuildStand();
        Refresh();
    }

    // Re-apply every setting (call after changing any field)
    public void Refresh()
    {
        if (manager == null) return;

        if (kind == Kind.Light && builtModifier != modifier) BuildModifier();
        if (kind == Kind.Reflector && builtSurface != surface) BuildReflector();

        distance = Mathf.Clamp(distance, MinDistance, MaxReach); // sliders stop at MaxDistance; moving a model can leave a light further away
        height = Mathf.Clamp(height, MinHeight, MaxHeight);
        kelvin = Mathf.Clamp(kelvin, StudioLightData.MinKelvin, StudioLightData.MaxKelvin);
        gelIndex = Mathf.Clamp(gelIndex, 0, StudioLightData.GelNames.Length - 1);

        UpdateTransform();
        if (kind == Kind.Light) UpdateLights();
    }

    // ------------------------------------------------------------ placement
    public void UpdateTransform()
    {
        Vector3 subject = manager.SubjectFloorPoint;
        float rad = angle * Mathf.Deg2Rad;
        Vector3 pos = subject + new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * distance;
        pos.y = manager.floorY;
        transform.position = pos;

        Vector3 toSubject = subject - pos;
        toSubject.y = 0f;
        float yaw = Mathf.Atan2(toSubject.x, toSubject.z) * Mathf.Rad2Deg + (autoAim ? 0f : pan);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        Head.localPosition = new Vector3(0f, height, 0f);

        // Reflectors are angled half-way between the light and the model, like a photographer does
        if (kind == Kind.Reflector && autoAim)
        {
            var source = manager.StrongestLightAt(Head.position);
            if (source != null)
            {
                Vector3 toModel = (manager.AimPoint - Head.position).normalized;
                Vector3 toLight = (source.Head.position - Head.position).normalized;
                Vector3 n = (toModel + toLight).normalized;
                if (n.sqrMagnitude > 0.5f)
                {
                    transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg, 0f);
                    CurrentTilt = -Mathf.Asin(Mathf.Clamp(n.y, -1f, 1f)) * Mathf.Rad2Deg;
                    Head.localRotation = Quaternion.Euler(CurrentTilt, 0f, 0f);
                    UpdatePole();
                    return;
                }
            }
        }

        if (autoAim)
        {
            Vector3 v = manager.AimPoint - Head.position;
            float horizontal = new Vector2(v.x, v.z).magnitude;
            CurrentTilt = Mathf.Atan2(-v.y, Mathf.Max(horizontal, 0.01f)) * Mathf.Rad2Deg;
        }
        else
        {
            CurrentTilt = tilt;
        }
        Head.localRotation = Quaternion.Euler(CurrentTilt, 0f, 0f);

        UpdatePole();
    }

    void UpdatePole()
    {
        // Telescopic pole from the leg joint up to the head
        float poleLength = Mathf.Max(0.05f, height - 0.4f);
        pole.localPosition = new Vector3(0f, 0.4f + poleLength / 2f, 0f);
        pole.localScale = new Vector3(0.04f, poleLength / 2f, 0.04f);
    }

    /// <summary>Move the stand to a floor position (used when dragging in the viewport).</summary>
    public void SetFloorPosition(Vector3 world)
    {
        Vector3 off = world - manager.SubjectFloorPoint;
        off.y = 0f;
        distance = Mathf.Clamp(off.magnitude, MinDistance, MaxDistance);
        angle = Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg;
        Refresh();
    }

    /// <summary>Keep the stand where it is after the model(s) moved: re-measure angle and distance.</summary>
    public void KeepWorldPosition()
    {
        if (manager == null) return;
        Vector3 off = transform.position - manager.SubjectFloorPoint;
        off.y = 0f;
        distance = Mathf.Max(off.magnitude, MinDistance);
        if (off.sqrMagnitude > 1e-6f) angle = Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg;
        Refresh();
    }

    // ------------------------------------------------------------ light output
    Color GelColor => StudioLightData.GelColors[gelIndex];

    /// <summary>Light colour including colour temperature and gel (linear).</summary>
    public Color EmittedColor => Mathf.CorrelatedColorTemperatureToRGB(kelvin) * GelColor;

    /// <summary>Total intensity of the head (all sources together).</summary>
    public float TotalIntensity => kind == Kind.Light ? StudioLightData.FullPowerIntensity * PowerFraction * Spec.efficiency : 0f;

    void UpdateLights()
    {
        var spec = Spec;
        float each = TotalIntensity / Sources.Count;
        foreach (var l in Sources)
        {
            l.intensity = each;
            l.spotAngle = spec.outerAngle;
            l.innerSpotAngle = spec.innerAngle;
            l.useColorTemperature = true;
            l.colorTemperature = kelvin;
            l.color = GelColor;
        }

        // Front face glows with the light's colour and power
        Color glow = EmittedColor * Mathf.Lerp(0.6f, 2.2f, powerIndex / 6f);
        if (modifier == LightModifier.HoneycombGrid) glow *= 0.6f;
        foreach (var r in faces) OwnMaterial(r).SetColor("_BaseColor", glow);
    }

    // ------------------------------------------------------------ selection highlight
    public void SetHighlight(bool on, Color color)
    {
        ring.enabled = on;
        ring.startColor = ring.endColor = color;
        var m = OwnMaterial(ring);
        if (m != null) m.SetColor("_BaseColor", color);
    }

    /// <summary>This renderer's own material copy (also works while editing the scene).</summary>
    static Material OwnMaterial(Renderer r)
    {
        if (Application.isPlaying) return r.material;
        var m = r.sharedMaterial;
        if (m != null && !m.name.EndsWith("(Scene)")) r.sharedMaterial = m = new Material(m) { name = m.name + " (Scene)" };
        return m;
    }

    public void SetHelperVisible(bool visible)
    {
        // Hides the selection ring for captures without forgetting the selection
        if (ring != null) ring.gameObject.SetActive(visible);
    }

    // ------------------------------------------------------------ visuals
    void BuildStand()
    {
        // Lights saved in the scene: the stand and head are rebuilt from the settings above
        for (int i = transform.childCount - 1; i >= 0; i--) DestroyImmediate(transform.GetChild(i).gameObject);
        builtModifier = (LightModifier)(-1);
        builtSurface = (ReflectorSurface)(-1);

        visualRoot = new GameObject("Visual").transform;
        visualRoot.SetParent(transform, false);

        for (int i = 0; i < 3; i++)
        {
            float a = i * 120f * Mathf.Deg2Rad;
            Vector3 foot = new Vector3(Mathf.Cos(a) * 0.38f, 0.01f, Mathf.Sin(a) * 0.38f);
            Vector3 joint = new Vector3(0f, 0.42f, 0f);
            Vector3 d = joint - foot;
            var leg = Prim(PrimitiveType.Cylinder, visualRoot, (foot + joint) / 2f, Quaternion.FromToRotation(Vector3.up, d),
                           new Vector3(0.025f, d.magnitude / 2f, 0.025f), manager.standMaterial);
            leg.name = "Leg";
        }
        pole = Prim(PrimitiveType.Cylinder, visualRoot, Vector3.zero, Quaternion.identity, Vector3.one, manager.standMaterial);
        pole.name = "Pole";

        Head = new GameObject("Head").transform;
        Head.SetParent(transform, false);

        // Selection ring on the floor around the stand
        var ringGo = new GameObject("SelectionRing");
        ringGo.transform.SetParent(transform, false);
        ring = ringGo.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.widthMultiplier = 0.04f;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.sharedMaterial = manager.highlightMaterial;
        const int segments = 48;
        ring.positionCount = segments;
        for (int i = 0; i < segments; i++)
        {
            float a = i / (float)segments * Mathf.PI * 2f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.55f, 0.03f, Mathf.Sin(a) * 0.55f));
        }
        ring.enabled = false;
    }

    void BuildModifier()
    {
        ClearHead();
        builtModifier = modifier;
        if (CopyFromLibrary(StudioLibrary.Modifier(modifier))) return;
        var spec = Spec;

        // Flash head body behind the modifier
        Prim(PrimitiveType.Cylinder, modifierRoot, new Vector3(0, 0, -0.14f), Quaternion.Euler(90, 0, 0), new Vector3(0.2f, 0.13f, 0.2f), manager.standMaterial);

        float faceZ;
        switch (modifier)
        {
            case LightModifier.Softbox:
                Prim(PrimitiveType.Cube, modifierRoot, new Vector3(0, 0, 0.22f), Quaternion.identity, new Vector3(spec.faceSize, spec.faceSize, 0.44f), manager.modifierMaterial);
                faceZ = 0.445f;
                faces.Add(Prim(PrimitiveType.Cube, modifierRoot, new Vector3(0, 0, faceZ), Quaternion.identity, new Vector3(spec.faceSize - 0.04f, spec.faceSize - 0.04f, 0.005f), manager.faceMaterial, true).GetComponent<Renderer>());
                faces[0].name = "Face";
                break;
            case LightModifier.Dome:
                Prim(PrimitiveType.Cylinder, modifierRoot, new Vector3(0, 0, 0.1f), Quaternion.Euler(90, 0, 0), new Vector3(spec.faceSize, 0.1f, spec.faceSize), manager.modifierMaterial);
                faceZ = 0.202f;
                faces.Add(Prim(PrimitiveType.Cylinder, modifierRoot, new Vector3(0, 0, faceZ), Quaternion.Euler(90, 0, 0), new Vector3(spec.faceSize - 0.04f, 0.002f, spec.faceSize - 0.04f), manager.faceMaterial, true).GetComponent<Renderer>());
                faces[0].name = "Face";
                break;
            default: // standard reflector and honeycomb grid
                float depth = modifier == LightModifier.HoneycombGrid ? 0.09f : 0.07f;
                Prim(PrimitiveType.Cylinder, modifierRoot, new Vector3(0, 0, depth), Quaternion.Euler(90, 0, 0), new Vector3(spec.faceSize, depth, spec.faceSize), manager.modifierMaterial);
                faceZ = depth * 2f + 0.002f;
                faces.Add(Prim(PrimitiveType.Cylinder, modifierRoot, new Vector3(0, 0, faceZ), Quaternion.Euler(90, 0, 0), new Vector3(spec.faceSize - 0.04f, 0.002f, spec.faceSize - 0.04f), manager.faceMaterial, true).GetComponent<Renderer>());
                faces[0].name = "Face";
                break;
        }

        // Spread the sources a little so soft modifiers get a soft shadow edge. A wider spread
        // gives several separate nose shadows, which looks wrong (tested with face close-ups).
        float s = spec.faceSize * 0.06f;
        Vector2[] offsets = spec.sources == 1
            ? new[] { Vector2.zero }
            : new[] { new Vector2(-s, -s), new Vector2(s, -s), new Vector2(-s, s), new Vector2(s, s) };

        foreach (var o in offsets)
        {
            var l = NewSpot(modifierRoot, new Vector3(o.x, o.y, faceZ + 0.02f));
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 1f;
            l.shadowNearPlane = 0.1f;
            SetShadowResolution(l, 2048);
            // (URP shrinks shadow resolution automatically when many lights share the atlas)
            Sources.Add(l);
        }
    }

    void BuildReflector()
    {
        ClearHead();
        builtSurface = surface;
        if (CopyFromLibrary(StudioLibrary.Reflector(surface))) return;

        var mat = surface == ReflectorSurface.Gold ? manager.reflectorGoldMaterial
                : surface == ReflectorSurface.Silver ? manager.reflectorSilverMaterial
                : manager.reflectorWhiteMaterial;
        panelRenderer = Prim(PrimitiveType.Cylinder, modifierRoot, Vector3.zero, Quaternion.Euler(90, 0, 0), new Vector3(1f, 0.01f, 1f), mat).GetComponent<Renderer>();
        panelRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; // a real panel blocks light behind it

        // Bounce light: intensity is set every frame by the manager from the light hitting the panel
        var bounce = NewSpot(modifierRoot, new Vector3(0, 0, 0.05f));
        bounce.shadows = LightShadows.None;
        bounce.useColorTemperature = false;
        bounce.intensity = 0f;
        bounce.spotAngle = StudioLightData.Surfaces[(int)surface].beamAngle;
        bounce.innerSpotAngle = bounce.spotAngle * 0.3f;
        Sources.Add(bounce);
    }

    /// <summary>Puts a copy of a library object on the head. False when the scene has no library.</summary>
    bool CopyFromLibrary(Transform original)
    {
        if (original == null) return false;
        SafeDestroy(modifierRoot.gameObject);
        modifierRoot = Instantiate(original, Head);
        modifierRoot.name = "Modifier";
        modifierRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var l in modifierRoot.GetComponentsInChildren<Light>(true))
        {
            l.enabled = true; // switched off in the library
            Sources.Add(l);
        }
        foreach (var r in modifierRoot.GetComponentsInChildren<Renderer>(true)) if (r.name == "Face") faces.Add(r);
        return true;
    }

    void ClearHead()
    {
        if (modifierRoot != null) SafeDestroy(modifierRoot.gameObject);
        Sources.Clear();
        faces.Clear();
        modifierRoot = new GameObject("Modifier").transform;
        modifierRoot.SetParent(Head, false);
    }

    public static void SafeDestroy(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
    }

    static readonly System.Reflection.FieldInfo tierField = typeof(UnityEngine.Rendering.Universal.UniversalAdditionalLightData)
        .GetField("m_AdditionalLightsShadowResolutionTier", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

    /// <summary>Sharper face shadows: ask URP for a bigger shadow map (it shrinks them itself when many lights share the atlas).</summary>
    static void SetShadowResolution(Light l, int size)
    {
        var data = l.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
        if (data == null) data = l.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
        tierField?.SetValue(data, UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierCustom);
        l.shadowCustomResolution = size;
    }

    static Light NewSpot(Transform parent, Vector3 localPos)
    {
        var go = new GameObject("Spot");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        l.range = 20f;
#if UNITY_EDITOR
        l.lightmapBakeType = LightmapBakeType.Realtime; // editor-only property; runtime lights are realtime anyway
#endif
        return l;
    }

    static Transform Prim(PrimitiveType type, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat, bool noCollider = false)
    {
        var go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        go.transform.localScale = localScale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        // The stand and modifier must not block their own light
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (noCollider) SafeDestroy(go.GetComponent<Collider>());
        return go.transform;
    }
}
