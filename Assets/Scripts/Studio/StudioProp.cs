using System.Collections.Generic;
using UnityEngine;

// A studio accessory (stool, chair, table, flowers...). Copied from the
// StudioLibrary in the scene (or built from primitives when there is none).
public class StudioProp : MonoBehaviour
{
    public enum Kind { Stool, Chair, Table, Bench, AppleBox, Plinth, FlowerVase, Plant }
    public static readonly string[] KindNames = { "Stool", "Chair", "Table", "Bench", "Apple Box", "Plinth", "Flowers", "Plant" };
    /// <summary>Main colour each kind starts with.</summary>
    public static readonly Color[] DefaultColors =
    {
        UITheme.Hex(0x2B2B2B), UITheme.Hex(0x8B5A3C), UITheme.Hex(0xA9784F), UITheme.Hex(0x5A4636),
        UITheme.Hex(0xB98A56), UITheme.Hex(0xEDEDED), UITheme.Hex(0xE8E2D6), UITheme.Hex(0xB65C3A),
    };

    public static readonly Color[] Palette =
    {
        UITheme.Hex(0xF2F2F2), UITheme.Hex(0x1E1E1E), UITheme.Hex(0x7A7F87), UITheme.Hex(0x8B5A3C), UITheme.Hex(0xB98A56),
        UITheme.Hex(0x5A4636), UITheme.Hex(0x8E1F2B), UITheme.Hex(0x223A5E), UITheme.Hex(0x2F6B3F), UITheme.Hex(0xE0B33A),
    };

    public Kind kind;
    public string displayName = "Prop";
    public Color color = Color.white;
    public float yaw;

    readonly List<Renderer> mainRenderers = new List<Renderer>();
    readonly List<Material> owned = new List<Material>();
    Material mainMat;
    LineRenderer ring;
    bool selected, helpersVisible = true;
    StudioPropManager manager;

    public Vector3 FloorPoint { get { var p = transform.position; p.y = 0f; return p; } }
    /// <summary>Approximate footprint radius (for the top view and selection ring).</summary>
    public float Radius { get; private set; } = 0.4f;

    public void Init(StudioPropManager owner)
    {
        manager = owner;
        BuildParts();
        FitCollider();
        BuildRing();
        Apply();
    }

    public void Apply()
    {
        if (mainMat != null) mainMat.SetColor("_BaseColor", color);
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public void SetFloorPosition(Vector3 world)
    {
        transform.position = new Vector3(world.x, 0f, world.z);
    }

    // ------------------------------------------------------------ building
    static readonly float[] Radii = { 0.3f, 0.35f, 0.7f, 0.75f, 0.3f, 0.32f, 0.2f, 0.35f }; // one per Kind

    public void BuildParts()
    {
        mainMat = NewMat(color, 0.25f);
        Radius = Radii[(int)kind];
        var original = StudioLibrary.Accessory(kind);
        if (original == null) { Build(); return; }
        foreach (Transform part in original)
        {
            var copy = Instantiate(part, transform);
            copy.name = part.name;
            if (part.name != "Main" || !copy.TryGetComponent(out Renderer r)) continue;
            r.sharedMaterial = mainMat; // the colour chosen in the Studio tab
            mainRenderers.Add(r);
        }
    }

    void Build()
    {
        Material wood = NewMat(UITheme.Hex(0x6B4A33), 0.2f);
        Material metal = NewMat(UITheme.Hex(0x2A2A2A), 0.6f, 0.8f);
        Material soil = NewMat(UITheme.Hex(0x3A2A1E), 0.05f);
        Material leaf = NewMat(UITheme.Hex(0x3E7A3A), 0.2f);
        Material stem = NewMat(UITheme.Hex(0x4D7A33), 0.1f);

        switch (kind)
        {
            case Kind.Stool:
                Main(PrimitiveType.Cylinder, new Vector3(0, 0.72f, 0), new Vector3(0.38f, 0.03f, 0.38f));
                for (int i = 0; i < 3; i++) Leg(i * 120f, 0.15f, 0.72f, metal, 0.03f);
                Part(PrimitiveType.Cylinder, new Vector3(0, 0.3f, 0), new Vector3(0.3f, 0.01f, 0.3f), metal);
                break;
            case Kind.Chair:
                Main(PrimitiveType.Cube, new Vector3(0, 0.46f, 0), new Vector3(0.46f, 0.05f, 0.44f));
                Main(PrimitiveType.Cube, new Vector3(0, 0.75f, -0.2f), new Vector3(0.46f, 0.5f, 0.04f));
                foreach (var p in new[] { new Vector2(-0.2f, -0.19f), new Vector2(0.2f, -0.19f), new Vector2(-0.2f, 0.19f), new Vector2(0.2f, 0.19f) })
                    Part(PrimitiveType.Cube, new Vector3(p.x, 0.22f, p.y), new Vector3(0.04f, 0.44f, 0.04f), wood);
                break;
            case Kind.Table:
                Main(PrimitiveType.Cube, new Vector3(0, 0.74f, 0), new Vector3(1.2f, 0.05f, 0.7f));
                foreach (var p in new[] { new Vector2(-0.54f, -0.29f), new Vector2(0.54f, -0.29f), new Vector2(-0.54f, 0.29f), new Vector2(0.54f, 0.29f) })
                    Part(PrimitiveType.Cube, new Vector3(p.x, 0.36f, p.y), new Vector3(0.05f, 0.72f, 0.05f), wood);
                break;
            case Kind.Bench:
                Main(PrimitiveType.Cube, new Vector3(0, 0.44f, 0), new Vector3(1.4f, 0.08f, 0.4f));
                foreach (float x in new[] { -0.6f, 0.6f })
                    Part(PrimitiveType.Cube, new Vector3(x, 0.2f, 0), new Vector3(0.06f, 0.4f, 0.36f), metal);
                break;
            case Kind.AppleBox:
                Main(PrimitiveType.Cube, new Vector3(0, 0.1f, 0), new Vector3(0.5f, 0.2f, 0.3f));
                Part(PrimitiveType.Cube, new Vector3(0, 0.1f, 0.151f), new Vector3(0.18f, 0.05f, 0.002f), metal);
                break;
            case Kind.Plinth:
                Main(PrimitiveType.Cube, new Vector3(0, 0.5f, 0), new Vector3(0.45f, 1.0f, 0.45f));
                break;
            case Kind.FlowerVase:
            {
                Main(PrimitiveType.Cylinder, new Vector3(0, 0.2f, 0), new Vector3(0.2f, 0.2f, 0.2f));
                Part(PrimitiveType.Sphere, new Vector3(0, 0.38f, 0), new Vector3(0.17f, 0.06f, 0.17f), stem);
                var petals = new[] { UITheme.Hex(0xE84A5F), UITheme.Hex(0xF7C948), UITheme.Hex(0xF29BB8), UITheme.Hex(0xFFFFFF), UITheme.Hex(0xB57EDC) };
                var rng = new System.Random(42);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 40f * Mathf.Deg2Rad, r = 0.04f + 0.05f * (i % 3);
                    float h = 0.62f + 0.12f * (float)rng.NextDouble();
                    Vector3 top = new Vector3(Mathf.Cos(a) * r * 1.8f, h, Mathf.Sin(a) * r * 1.8f);
                    Vector3 bottom = new Vector3(0, 0.36f, 0);
                    Vector3 d = top - bottom;
                    var s = Part(PrimitiveType.Cylinder, (top + bottom) / 2f, new Vector3(0.008f, d.magnitude / 2f, 0.008f), stem);
                    s.rotation = Quaternion.FromToRotation(Vector3.up, d);
                    var m = NewMat(petals[i % petals.Length], 0.3f);
                    Part(PrimitiveType.Sphere, top, Vector3.one * 0.075f, m);
                }
                break;
            }
            case Kind.Plant:
                Main(PrimitiveType.Cylinder, new Vector3(0, 0.17f, 0), new Vector3(0.36f, 0.17f, 0.36f));
                Part(PrimitiveType.Cylinder, new Vector3(0, 0.335f, 0), new Vector3(0.33f, 0.005f, 0.33f), soil);
                Part(PrimitiveType.Cylinder, new Vector3(0, 0.55f, 0), new Vector3(0.04f, 0.25f, 0.04f), wood);
                var rng2 = new System.Random(7);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 51f * Mathf.Deg2Rad;
                    float r = i == 0 ? 0f : 0.16f;
                    float y = 0.85f + (i == 0 ? 0.25f : 0.1f * (float)rng2.NextDouble());
                    Part(PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), Vector3.one * (0.32f + 0.08f * (float)rng2.NextDouble()), leaf);
                }
                break;
        }
    }

    Transform Main(PrimitiveType type, Vector3 pos, Vector3 scale)
    {
        var t = Part(type, pos, scale, mainMat);
        t.name = "Main";
        mainRenderers.Add(t.GetComponent<Renderer>());
        return t;
    }

    void Leg(float angle, float r, float h, Material m, float w)
    {
        float a = angle * Mathf.Deg2Rad;
        Vector3 foot = new Vector3(Mathf.Cos(a) * r * 1.5f, 0f, Mathf.Sin(a) * r * 1.5f);
        Vector3 top = new Vector3(Mathf.Cos(a) * r * 0.6f, h, Mathf.Sin(a) * r * 0.6f);
        Vector3 d = top - foot;
        var t = Part(PrimitiveType.Cylinder, (foot + top) / 2f, new Vector3(w, d.magnitude / 2f, w), m);
        t.localRotation = Quaternion.FromToRotation(Vector3.up, d);
    }

    Transform Part(PrimitiveType type, Vector3 localPos, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(type);
        var c = go.GetComponent<Collider>();
        if (c != null) StudioLight.SafeDestroy(c);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return go.transform;
    }

    Material NewMat(Color c, float smoothness, float metallic = 0f)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", metallic);
        owned.Add(m);
        return m;
    }

    void FitCollider()
    {
        // One box round the whole prop, so it is easy to click
        var b = new Bounds(transform.position, Vector3.zero);
        bool any = false;
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        var box = gameObject.AddComponent<BoxCollider>();
        box.center = transform.InverseTransformPoint(b.center);
        box.size = b.size + Vector3.one * 0.05f;
    }

    // ------------------------------------------------------------ selection ring
    void BuildRing()
    {
        var go = new GameObject("SelectionRing");
        go.transform.SetParent(transform, false);
        ring = go.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.widthMultiplier = 0.03f;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.positionCount = 40;
        for (int i = 0; i < 40; i++)
        {
            float a = i / 40f * Mathf.PI * 2f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a), 0.02f, Mathf.Sin(a)));
        }
        go.transform.localScale = new Vector3(Radius + 0.12f, 1f, Radius + 0.12f);
        if (manager != null && manager.highlightMaterial != null)
        {
            ring.sharedMaterial = manager.highlightMaterial;
            ring.material.SetColor("_BaseColor", manager.selectionColor);
        }
        ring.startColor = ring.endColor = manager != null ? manager.selectionColor : Color.yellow;
        ring.enabled = false;
    }

    public void SetSelected(bool on) { selected = on; UpdateRing(); }
    public void SetHelperVisible(bool visible) { helpersVisible = visible; UpdateRing(); }
    public void RefreshRing() => UpdateRing();

    void UpdateRing()
    {
        if (ring != null) ring.enabled = selected && helpersVisible && manager != null && manager.Editing;
    }

    void OnDestroy()
    {
        foreach (var m in owned) if (m != null) Destroy(m);
    }
}
