using System;
using UnityEngine;

// The studio space: floor size, the backdrop (seamless paper sweep or a textured wall),
// its colour and distance behind the model, and the floor finish. Includes ready-made
// studio presets.
[DefaultExecutionOrder(100)] // after the light and model managers
public class StudioRoom : MonoBehaviour
{
    public static StudioRoom Instance { get; private set; }

    public enum Backdrop { SeamlessPaper, PaintedMuslin, BrickWall, Concrete, WoodPanels }
    public static readonly string[] BackdropNames = { "Seamless Paper", "Painted Muslin", "Brick Wall", "Concrete", "Wood Panels" };
    public enum Floor { StudioGrey, White, Black, Wood, Concrete }
    public static readonly string[] FloorNames = { "Grey", "White", "Black", "Wood", "Cement" };

    [Serializable]
    public struct Preset
    {
        public string name;
        public Backdrop backdrop;
        public Color color;
        public Floor floor;
        public float roomLight;
    }

    public static readonly Preset[] Presets =
    {
        new Preset { name = "Classic Grey",   backdrop = Backdrop.SeamlessPaper, color = UITheme.Hex(0x8C9096), floor = Floor.StudioGrey, roomLight = 0.15f },
        new Preset { name = "High-Key White", backdrop = Backdrop.SeamlessPaper, color = UITheme.Hex(0xF4F4F4), floor = Floor.White,      roomLight = 0.3f },
        new Preset { name = "Low-Key Black",  backdrop = Backdrop.SeamlessPaper, color = UITheme.Hex(0x111111), floor = Floor.Black,      roomLight = 0f },
        new Preset { name = "Painted Muslin", backdrop = Backdrop.PaintedMuslin, color = UITheme.Hex(0x6E7F86), floor = Floor.Wood,       roomLight = 0.1f },
        new Preset { name = "Urban Loft",     backdrop = Backdrop.BrickWall,     color = UITheme.Hex(0xB0644A), floor = Floor.Wood,       roomLight = 0.2f },
        new Preset { name = "Industrial",     backdrop = Backdrop.Concrete,      color = UITheme.Hex(0xA4A4A0), floor = Floor.Concrete,   roomLight = 0.15f },
        new Preset { name = "Chroma Key",     backdrop = Backdrop.SeamlessPaper, color = UITheme.Hex(0x22B24C), floor = Floor.StudioGrey, roomLight = 0.2f },
        new Preset { name = "Colour Pop",     backdrop = Backdrop.SeamlessPaper, color = UITheme.Hex(0xE7B43C), floor = Floor.StudioGrey, roomLight = 0.15f },
    };

    public static readonly Color[] BackdropPalette =
    {
        UITheme.Hex(0xF4F4F4), UITheme.Hex(0xBFC2C6), UITheme.Hex(0x8C9096), UITheme.Hex(0x4A4D52), UITheme.Hex(0x111111),
        UITheme.Hex(0x22B24C), UITheme.Hex(0x2D5DA8), UITheme.Hex(0x6E7F86), UITheme.Hex(0x8E1F2B), UITheme.Hex(0xE7B43C),
        UITheme.Hex(0xD86E9C), UITheme.Hex(0xC77B3E), UITheme.Hex(0xB0644A), UITheme.Hex(0x3E6B5A), UITheme.Hex(0x5B3F78),
    };

    [Header("Scene objects (found by name when empty)")]
    public Transform platformCenter;
    public Transform[] platformBorders;
    public GameObject oldBackdrop;

    [Header("Size")]
    public float floorSize = 12f;
    public float backdropWidth = 12f, backdropHeight = 6f, sweepRadius = 0.9f, sweepFloorLength = 1.6f;
    public const float MinDistance = 1.2f, MaxDistance = 4.6f;

    [Header("Current")]
    public int presetIndex = 0;
    public Backdrop backdrop = Backdrop.SeamlessPaper;
    public Color backdropColor = UITheme.Hex(0x8C9096);
    public Floor floor = Floor.StudioGrey;
    [Tooltip("Metres from the model's starting spot to the backdrop.")]
    public float backdropDistance = 2.3f;

    [Tooltip("The backdrop and floor are saved in the scene.")]
    public bool savedInScene;

    public event Action Changed;

    /// <summary>Z of the backdrop face (lights and models stay in front of it).</summary>
    public float WallZ { get; private set; }
    public float HalfFloor => floorSize / 2f;

    GameObject sweep, wall;
    Material backdropMat, floorMat;
    MeshCollider sweepCollider;
    Renderer floorRenderer;
    float modelHomeZ = -0.68f;
    static Texture2D[] backdropTex, floorTex;

    void Awake() => Build();

    /// <summary>Builds the floor and backdrop, or takes over the ones saved in the scene.</summary>
    public void Build()
    {
        Instance = this;
        FindSceneObjects();
        var models = FindAnyObjectByType<StudioModelManager>();
        if (models != null && models.sourceModel != null) modelHomeZ = models.sourceModel.transform.position.z;
        if (oldBackdrop != null && !savedInScene)
        {
            // Keep the composition of the original wall as the starting distance
            float face = oldBackdrop.transform.position.z + oldBackdrop.transform.lossyScale.z / 2f;
            backdropDistance = Mathf.Clamp(modelHomeZ - face, MinDistance, MaxDistance);
            oldBackdrop.SetActive(false);
        }
        BuildFloor();
        BuildBackdrop();
        Apply();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void FindSceneObjects()
    {
        if (platformCenter == null)
        {
            var c = GameObject.Find("Geometry/Platform/Center");
            if (c != null) platformCenter = c.transform;
        }
        if ((platformBorders == null || platformBorders.Length == 0) && platformCenter != null)
        {
            var list = new System.Collections.Generic.List<Transform>();
            foreach (Transform t in platformCenter.parent) if (t.name == "Border") list.Add(t);
            platformBorders = list.ToArray();
        }
        if (oldBackdrop == null)
        {
            var b = GameObject.Find("Geometry/Platform/Cube");
            if (b != null) oldBackdrop = b;
        }
    }

    // ------------------------------------------------------------ public API
    public void ApplyPreset(int index)
    {
        if (index < 0 || index >= Presets.Length) return;
        var p = Presets[index];
        presetIndex = index;
        backdrop = p.backdrop;
        backdropColor = p.color;
        floor = p.floor;
        var lights = StudioLightManager.Instance;
        if (lights != null) lights.SetRoomLight(p.roomLight);
        Apply();
    }

    public void SetBackdrop(Backdrop b) { backdrop = b; presetIndex = -1; Apply(); }
    public void SetBackdropColor(Color c) { backdropColor = c; presetIndex = -1; Apply(); }
    public void SetFloor(Floor f) { floor = f; presetIndex = -1; Apply(); }
    public void SetDistance(float metres) { backdropDistance = Mathf.Clamp(metres, MinDistance, MaxDistance); Apply(); }

    public void Apply()
    {
        WallZ = Mathf.Max(modelHomeZ - backdropDistance, -HalfFloor + sweepRadius + 0.05f);
        bool paper = backdrop == Backdrop.SeamlessPaper || backdrop == Backdrop.PaintedMuslin;

        // Paper rolls down into a curved sweep; walls stand straight
        if (sweep != null)
        {
            sweep.SetActive(paper);
            sweep.transform.position = new Vector3(0f, 0.003f, WallZ);
        }
        if (wall != null)
        {
            wall.SetActive(!paper);
            wall.transform.position = new Vector3(0f, backdropHeight / 2f, WallZ - 0.05f);
        }

        var tex = BackdropTexture(backdrop);
        backdropMat.SetTexture("_BaseMap", tex);
        backdropMat.SetColor("_BaseColor", backdropColor);
        backdropMat.SetFloat("_Smoothness", backdrop == Backdrop.SeamlessPaper ? 0.05f : 0.1f);
        Vector2 tiles = backdrop switch
        {
            Backdrop.BrickWall => new Vector2(backdropWidth / 1.2f, backdropHeight / 1.2f),
            Backdrop.WoodPanels => new Vector2(backdropWidth / 2.4f, 1f),
            Backdrop.Concrete => new Vector2(backdropWidth / 3f, backdropHeight / 3f),
            Backdrop.PaintedMuslin => Vector2.one,
            _ => Vector2.one,
        };
        backdropMat.SetTextureScale("_BaseMap", tiles);

        if (floorMat != null)
        {
            floorMat.SetColor("_BaseColor", FloorColor(floor));
            floorMat.SetTexture("_BaseMap", FloorTexture(floor));
            floorMat.SetTextureScale("_BaseMap", floor == Floor.Wood ? new Vector2(floorSize / 2.4f, floorSize / 0.8f) : Vector2.one * (floorSize / 3f));
            floorMat.SetFloat("_Smoothness", floor == Floor.Wood ? 0.35f : floor == Floor.Black ? 0.4f : 0.15f);
        }

        // Lights, models and props stay on the floor and in front of the backdrop
        float limit = WallZ + 0.35f;
        var lm = StudioLightManager.Instance ?? FindAnyObjectByType<StudioLightManager>();
        if (lm != null) { lm.floorHalfSize = new Vector2(HalfFloor - 0.4f, HalfFloor - 0.4f); lm.backLimitZ = limit; }
        var mm = StudioModelManager.Instance ?? FindAnyObjectByType<StudioModelManager>();
        if (mm != null) { mm.floorHalfSize = new Vector2(HalfFloor - 0.6f, HalfFloor - 0.6f); mm.backLimitZ = limit; }
        var pm = StudioPropManager.Instance ?? FindAnyObjectByType<StudioPropManager>();
        if (pm != null) { pm.floorHalfSize = new Vector2(HalfFloor - 0.4f, HalfFloor - 0.4f); }

        Changed?.Invoke();
    }

    public static Color FloorColor(Floor f) => f switch
    {
        Floor.White => UITheme.Hex(0xE6E6E6),
        Floor.Black => UITheme.Hex(0x161616),
        Floor.Wood => UITheme.Hex(0xC29A6B),
        Floor.Concrete => UITheme.Hex(0x9C9C98),
        _ => UITheme.Hex(0xA6A6A6),
    };

    // ------------------------------------------------------------ building
    void BuildFloor()
    {
        if (platformCenter == null) return;
        var s = platformCenter.localScale;
        platformCenter.localScale = new Vector3(floorSize, s.y, floorSize);
        floorRenderer = platformCenter.GetComponent<Renderer>();
        if (floorRenderer != null)
        {
            floorMat = new Material(floorRenderer.sharedMaterial) { name = "StudioFloor (runtime)" };
            floorRenderer.sharedMaterial = floorMat;
        }
        if (platformBorders == null) return;
        foreach (var b in platformBorders)
        {
            var p = b.localPosition;
            float edge = HalfFloor + 0.05f;
            if (Mathf.Abs(p.z) > Mathf.Abs(p.x)) { b.localPosition = new Vector3(p.x, p.y, Mathf.Sign(p.z) * edge); b.localScale = new Vector3(floorSize + 0.2f, b.localScale.y, b.localScale.z); }
            else { b.localPosition = new Vector3(Mathf.Sign(p.x) * edge, p.y, p.z); 
                // The side borders are turned 90 degrees, so their long side is local X. Stretching Z instead
                // makes a black slab over the floor (visible on web, where static batching is off).
                var bs = b.localScale;
                b.localScale = bs.x > bs.z ? new Vector3(floorSize, bs.y, bs.z) : new Vector3(bs.x, bs.y, floorSize);
            }
        }
    }

    void BuildBackdrop()
    {
        backdropMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Backdrop (runtime)" };

        var savedSweep = transform.Find("Backdrop_Sweep");
        var savedWall = transform.Find("Backdrop_Wall");
        if (savedSweep != null && savedWall != null)
        {
            sweep = savedSweep.gameObject;
            wall = savedWall.gameObject;
            sweepCollider = sweep.GetComponent<MeshCollider>();
            sweep.GetComponent<Renderer>().sharedMaterial = backdropMat;
            wall.GetComponent<Renderer>().sharedMaterial = backdropMat;
            return;
        }

        sweep = new GameObject("Backdrop_Sweep");
        sweep.transform.SetParent(transform, false);
        var mesh = SweepMesh(backdropWidth, backdropHeight, sweepRadius, sweepFloorLength);
        sweep.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = sweep.AddComponent<MeshRenderer>();
        r.sharedMaterial = backdropMat;
        sweepCollider = sweep.AddComponent<MeshCollider>();
        sweepCollider.sharedMesh = mesh;

        wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "Backdrop_Wall";
        wall.transform.SetParent(transform, false);
        wall.transform.localScale = new Vector3(backdropWidth, backdropHeight, 0.1f);
        wall.GetComponent<Renderer>().sharedMaterial = backdropMat;
    }

    /// <summary>Paper backdrop: vertical sheet that curves into the floor (no visible corner).</summary>
    static Mesh SweepMesh(float width, float height, float radius, float floorLength)
    {
        const int arcSteps = 16;
        var profile = new System.Collections.Generic.List<Vector3>(); // (0, y, z) points, top to front
        profile.Add(new Vector3(0, height, 0));
        for (int i = 0; i <= arcSteps; i++)
        {
            float a = i / (float)arcSteps * Mathf.PI / 2f; // 0 = on the wall, 90 = on the floor
            profile.Add(new Vector3(0, radius - Mathf.Sin(a) * radius, radius - Mathf.Cos(a) * radius));
        }
        profile.Add(new Vector3(0, 0, radius + floorLength));

        float total = 0f;
        var lengths = new float[profile.Count];
        for (int i = 1; i < profile.Count; i++) { total += Vector3.Distance(profile[i], profile[i - 1]); lengths[i] = total; }

        var verts = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var tris = new System.Collections.Generic.List<int>();
        for (int i = 0; i < profile.Count; i++)
        {
            float v = 1f - lengths[i] / total;
            verts.Add(new Vector3(-width / 2f, profile[i].y, profile[i].z)); uvs.Add(new Vector2(0, v));
            verts.Add(new Vector3(width / 2f, profile[i].y, profile[i].z)); uvs.Add(new Vector2(1, v));
            if (i == 0) continue;
            int a = (i - 1) * 2, b = a + 1, c = i * 2, d = c + 1;
            tris.AddRange(new[] { a, c, b, b, c, d }); // faces the camera (+z) and up
        }
        var mesh = new Mesh { name = "BackdropSweep" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ------------------------------------------------------------ procedural textures (greyscale, tinted by colour)
    public static Texture2D BackdropTexture(Backdrop b)
    {
        backdropTex ??= new Texture2D[BackdropNames.Length];
        int i = (int)b;
        if (b == Backdrop.SeamlessPaper) return Texture2D.whiteTexture;
        var saved = StudioLibrary.BackdropTexture(b);
        if (saved != null) return saved;
        if (backdropTex[i] != null) return backdropTex[i];
        backdropTex[i] = Generate(256, (x, y) =>
        {
            switch (b)
            {
                case Backdrop.PaintedMuslin:
                {
                    float n = Tile(x, y, 256, 3f, 5);
                    float vignette = 1f - 0.35f * Mathf.Pow(Vector2.Distance(new Vector2(x / 256f, y / 256f), new Vector2(0.5f, 0.55f)) * 1.6f, 2f);
                    return (0.62f + 0.55f * n) * Mathf.Clamp01(vignette);
                }
                case Backdrop.BrickWall:
                {
                    // 4 courses x 2 bricks per tile, mortar lines, each brick a different shade
                    int row = y / 64;
                    int bx = (x + (row % 2) * 64) % 256;
                    bool mortar = y % 64 < 6 || bx % 128 < 6;
                    int id = row * 7 + ((x + (row % 2) * 64) / 128) * 13;
                    float shade = 0.72f + 0.28f * Hash(id);
                    float grain = 0.9f + 0.1f * Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
                    return mortar ? 1.25f : shade * grain;
                }
                case Backdrop.Concrete:
                    return 0.75f + 0.25f * Tile(x, y, 256, 6f, 4) + (Hash(x * 911 + y * 37) < 0.01f ? -0.2f : 0f);
                case Backdrop.WoodPanels:
                {
                    int plank = x / 32;
                    bool gap = x % 32 < 2;
                    float grain = 0.8f + 0.2f * Mathf.PerlinNoise(x * 0.05f + plank * 3.1f, y * 0.004f) + 0.05f * Mathf.Sin(y * 0.08f + plank);
                    return gap ? 0.35f : grain * (0.85f + 0.15f * Hash(plank * 17));
                }
            }
            return 1f;
        });
        return backdropTex[i];
    }

    public static Texture2D FloorTexture(Floor f)
    {
        floorTex ??= new Texture2D[FloorNames.Length];
        int i = (int)f;
        if (f != Floor.Wood && f != Floor.Concrete) return Texture2D.whiteTexture;
        var saved = StudioLibrary.FloorTexture(f);
        if (saved != null) return saved;
        if (floorTex[i] != null) return floorTex[i];
        floorTex[i] = f == Floor.Wood
            ? Generate(256, (x, y) =>
            {
                int plank = y / 64;
                int offset = (int)(Hash(plank * 31) * 256);
                bool gap = y % 64 < 2 || ((x + offset) % 256) < 2;
                float grain = 0.82f + 0.18f * Mathf.PerlinNoise(x * 0.01f + plank * 5f, y * 0.12f);
                return gap ? 0.45f : grain * (0.85f + 0.15f * Hash(plank * 7 + (x + offset) / 256));
            })
            : Generate(256, (x, y) => 0.8f + 0.2f * Tile(x, y, 256, 5f, 4));
        return floorTex[i];
    }

    static Texture2D Generate(int size, Func<int, int, float> value)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = Mathf.Clamp(value(x, y), 0f, 1.3f) / 1.3f;
                px[y * size + x] = new Color(v, v, v, 1f);
            }
        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    static float Hash(int n)
    {
        n = (n << 13) ^ n;
        return ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 2147483647f;
    }

    /// <summary>Fractal noise that repeats seamlessly every 'size' pixels (blend of four shifted copies).</summary>
    static float Tile(int x, int y, int size, float scale, int octaves)
    {
        float u = x / (float)size, v = y / (float)size;
        float a = Fbm(u * scale, v * scale, octaves), b = Fbm((u - 1f) * scale, v * scale, octaves);
        float c = Fbm(u * scale, (v - 1f) * scale, octaves), d = Fbm((u - 1f) * scale, (v - 1f) * scale, octaves);
        return a * (1 - u) * (1 - v) + b * u * (1 - v) + c * (1 - u) * v + d * u * v;
    }

    static float Fbm(float x, float y, int octaves)
    {
        float sum = 0f, amp = 0.5f, freq = 1f;
        for (int o = 0; o < octaves; o++)
        {
            sum += amp * (Mathf.PerlinNoise(x * freq + 17.3f * o, y * freq + 9.1f * o) - 0.5f);
            amp *= 0.5f;
            freq *= 2f;
        }
        return sum;
    }
}
