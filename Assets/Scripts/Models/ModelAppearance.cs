using System.Collections.Generic;
using UnityEngine;

// Look of one model: colour (and fabric pattern) of skin, hair, top, trousers and shoes,
// and body height. Each part gets its own material copy, so models can look different.
[RequireComponent(typeof(StudioModel))]
public class ModelAppearance : MonoBehaviour
{
    public enum Part { Skin, Hair, Top, Pants, Shoes }
    public static readonly string[] PartNames = { "Skin", "Hair", "Top", "Pants", "Shoes" };
    public const int PartCount = 5;

    public static readonly string[] PatternNames = { "Plain", "Stripes", "Checks", "Denim", "Knit", "Dots" };
    /// <summary>Parts that can have a fabric pattern.</summary>
    public static bool HasPattern(Part p) => p == Part.Top || p == Part.Pants;

    // Ready-made colours per part (free colours are picked with the HSV sliders)
    public static readonly Color[][] Palettes =
    {
        // Skin tones
        new[] { C(0xF6D7C3), C(0xEBC1A0), C(0xD9A27E), C(0xC68863), C(0xA86F4C), C(0x8A5636), C(0x6B3F27), C(0x4A2B1C) },
        // Hair
        new[] { C(0x1B1512), C(0x3B2A20), C(0x6A4A32), C(0xA0784F), C(0xD8B47A), C(0xE8D9B5), C(0x8C2F1E), C(0x9A9A9A), C(0x2E4B9A), C(0xC2477F) },
        // Top
        new[] { C(0xF2F2F2), C(0x1E1E1E), C(0x7A7F87), C(0x223A5E), C(0x8E1F2B), C(0x2F6B3F), C(0xE0B33A), C(0xD86E9C), C(0x6FA8DC), C(0xC77B3E) },
        // Trousers
        new[] { C(0x2B3A55), C(0x1C1C1C), C(0x6B6B6B), C(0xB49A74), C(0xEDE6D6), C(0x3E4A2E), C(0x5A3A2A), C(0x7B1F2A) },
        // Shoes
        new[] { C(0x161616), C(0xF0F0F0), C(0x5B3A26), C(0x8C6A4A), C(0x7A1E1E), C(0x2F4E7A) },
    };

    public static readonly Color[] Defaults = { C(0xD9A27E), C(0x3B2A20), C(0x7A7F87), C(0x2B3A55), C(0x161616) };

    public Color[] colors = (Color[])Defaults.Clone();
    public int[] patterns = new int[PartCount];

    public const float MinHeightCm = 150f, MaxHeightCm = 200f;
    public float heightCm = 178f;
    /// <summary>Height of the model at scale 1 (measured once).</summary>
    public float NaturalHeightCm { get; private set; } = 178f;

    readonly List<Renderer>[] parts = new List<Renderer>[PartCount];
    // Materials of each part (a part can use the body atlas and the hair strands texture)
    readonly List<Material>[] materials = new List<Material>[PartCount];
    enum Kind { Skin, Hair, Cloth }
    readonly Dictionary<Material, Kind> kinds = new Dictionary<Material, Kind>();

    // Skin recolouring (the face texture keeps its eyes, brows and lips)
    static Color32[] albedoPixels;
    static int[] skinIndex;
    static byte[] skinShade, skinMask;
    static int skinTexSize;
    static bool skinDataLoaded;
    Texture2D skinTexture;
    Color32[] skinBuffer;
    Color builtSkin = new Color(-1, -1, -1);
    bool skinDirty;
    float nextSkinUpdate;
    static readonly Texture2D[] patternTextures = new Texture2D[6];
    bool initialised;

    static Color C(int hex) => UITheme.Hex(hex);

    public void Init()
    {
        if (initialised) return;
        initialised = true;

        for (int i = 0; i < PartCount; i++) parts[i] = new List<Renderer>();
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string n = r.name.ToLowerInvariant();
            Part p = n.Contains("hair") || n.Contains("eyelash") || n.Contains("brow") ? Part.Hair
                   : n.Contains("pant") || n.Contains("trouser") || n.Contains("jean") || n.Contains("skirt") ? Part.Pants
                   : n.Contains("shoe") || n.Contains("boot") ? Part.Shoes
                   : n.Contains("body") || n.Contains("skin") || n.Contains("head") ? Part.Skin
                   : Part.Top; // sweater, collar, shirt...
            parts[(int)p].Add(r);
        }

        // Height: from the feet to the top of the head (head bone + about 11 cm)
        var animator = GetComponent<Animator>();
        var head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        float scale = Mathf.Max(0.0001f, transform.localScale.y);
        if (head != null) NaturalHeightCm = ((head.position.y - transform.position.y) / scale + 0.11f) * 100f;
        heightCm = Mathf.Round(NaturalHeightCm);

        var skinT = Resources.Load<Material>("Models/Ch31/Ch31_SkinTemplate");
        var hairT = Resources.Load<Material>("Models/Ch31/Ch31_HairTemplate");
        var clothT = Resources.Load<Material>("Models/Ch31/Ch31_ClothTemplate");
        for (int i = 0; i < PartCount; i++)
        {
            materials[i] = new List<Material>();
            if (parts[i].Count == 0) continue;
            var made = new Dictionary<Kind, Material>();
            foreach (var r in parts[i])
            {
                var src = r.sharedMaterial;
                bool strands = src != null && src.name.ToLowerInvariant().Contains("hair");
                Kind kind = strands ? Kind.Hair : i == (int)Part.Skin ? Kind.Skin : Kind.Cloth;
                if (!made.TryGetValue(kind, out var m))
                {
                    var template = kind == Kind.Hair ? hairT : kind == Kind.Skin ? skinT : clothT;
                    m = template != null ? new Material(template)
                      : src != null ? new Material(src) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    m.name = $"{name}_{PartNames[i]}_{kind}";
                    made[kind] = m;
                    materials[i].Add(m);
                    kinds[m] = template != null ? kind : Kind.Cloth;
                }
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++) mats[k] = m;
                r.sharedMaterials = mats;
            }
        }
        if (skinT != null) LoadSkinData();
        Apply();
        UpdateSkinTexture();
    }

    /// <summary>A different outfit and hair for extra models, so they are easy to tell apart.</summary>
    public void UseVariant(int i)
    {
        int[][] picks = { new[] { 3, 1, 3, 3, 2 }, new[] { 1, 4, 4, 4, 1 }, new[] { 5, 0, 8, 1, 0 } };
        var p = picks[(i - 1) % picks.Length];
        for (int k = 0; k < PartCount; k++) colors[k] = Palettes[k][p[k] % Palettes[k].Length];
        Apply();
    }

    public void SetColor(Part p, Color c) { colors[(int)p] = c; Apply(); }
    public void SetPattern(Part p, int pattern) { patterns[(int)p] = Mathf.Clamp(pattern, 0, PatternNames.Length - 1); Apply(); }

    public void SetHeight(float cm)
    {
        heightCm = Mathf.Clamp(Mathf.Round(cm), MinHeightCm, MaxHeightCm);
        Apply();
    }

    public void Apply()
    {
        if (!initialised) return;
        var cloth = Resources.Load<Material>("Models/Ch31/Ch31_ClothTemplate");
        for (int i = 0; i < PartCount; i++)
        {
            var part = (Part)i;
            foreach (var m in materials[i])
            {
                var kind = kinds[m];
                if (kind == Kind.Skin)
                {
                    m.SetColor("_BaseColor", Color.white);
                    skinDirty = true;
#if UNITY_WEBGL
                    nextSkinUpdate = Time.unscaledTime + 0.25f; // repainting is slow in a browser: wait until the colour stops changing
#endif
                    continue;
                }
                if (kind == Kind.Hair)
                {
                    // Strand texture averages about 0.85
                    m.SetColor("_BaseColor", Gain(colors[i], 1.15f));
                    continue;
                }
                int pat = HasPattern(part) ? patterns[i] : 0;
                if (pat > 0)
                {
                    // The normal map shares the base map tiling, so patterns go without it
                    m.SetTexture("_BaseMap", PatternTexture(pat));
                    m.SetTextureScale("_BaseMap", Vector2.one * (pat == 3 ? 6f : pat == 4 ? 10f : 4f));
                    m.DisableKeyword("_NORMALMAP");
                    m.SetColor("_BaseColor", colors[i]);
                }
                else
                {
                    m.SetTexture("_BaseMap", cloth != null ? cloth.GetTexture("_BaseMap") : null);
                    m.SetTextureScale("_BaseMap", Vector2.one);
                    if (cloth != null && cloth.GetTexture("_BumpMap") != null) m.EnableKeyword("_NORMALMAP");
                    // Fabric detail texture averages about 0.68: brighten so the swatch colour is what you see
                    m.SetColor("_BaseColor", cloth != null ? Gain(colors[i], 1.45f) : colors[i]);
                }
                m.SetFloat("_Smoothness", part == Part.Shoes ? 0.45f : 0.12f);
            }
        }
        float s = heightCm / Mathf.Max(1f, NaturalHeightCm);
        transform.localScale = Vector3.one * s;
    }

    static Color Gain(Color c, float linearGain)
    {
        var l = c.linear * linearGain;
        var g = l.gamma;
        g.a = 1f;
        return g;
    }

    void Update()
    {
        if (skinDirty && Time.unscaledTime >= nextSkinUpdate) UpdateSkinTexture();
    }

    static void LoadSkinData()
    {
        if (skinDataLoaded) return;
        skinDataLoaded = true;
        var albedo = Resources.Load<Texture2D>("Models/Ch31/Ch31_Body_Albedo");
        var detail = Resources.Load<Texture2D>("Models/Ch31/Ch31_Body_SkinDetail");
        if (albedo == null || detail == null || !albedo.isReadable || !detail.isReadable
            || albedo.width != detail.width || albedo.height != detail.height)
        {
            Debug.LogWarning("ModelAppearance: skin textures missing or not readable; skin colour uses plain tint.");
            return;
        }
        skinTexSize = albedo.width;
        albedoPixels = albedo.GetPixels32();
        var d = detail.GetPixels32();
        var idx = new List<int>();
        for (int i = 0; i < d.Length; i++) if (d[i].a > 3) idx.Add(i);
        skinIndex = idx.ToArray();
        skinShade = new byte[skinIndex.Length];
        skinMask = new byte[skinIndex.Length];
        for (int k = 0; k < skinIndex.Length; k++) { skinShade[k] = d[skinIndex[k]].r; skinMask[k] = d[skinIndex[k]].a; }
    }

    /// <summary>Paints the chosen skin colour into this model's copy of the face/body texture.</summary>
    void UpdateSkinTexture()
    {
        skinDirty = false;
        nextSkinUpdate = Time.unscaledTime + 0.12f;
        var skinMats = new List<Material>();
        foreach (var list in materials) if (list != null) foreach (var m in list) if (kinds[m] == Kind.Skin) skinMats.Add(m);
        if (skinMats.Count == 0) return;
        Color c = colors[(int)Part.Skin];
        if (albedoPixels == null)
        {
            foreach (var m in skinMats) m.SetColor("_BaseColor", c); // fallback: plain tint
            return;
        }
        if (c == builtSkin && skinTexture != null) return;
        builtSkin = c;
        if (skinTexture == null)
        {
            skinTexture = new Texture2D(skinTexSize, skinTexSize, TextureFormat.RGBA32, true) { name = name + "_Skin", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            skinBuffer = (Color32[])albedoPixels.Clone();
        }
        // Detail is stored / 1.6 (so 160 = the reference skin brightness)
        float r = c.r * 1.6f, g = c.g * 1.6f, b = c.b * 1.6f;
        for (int k = 0; k < skinIndex.Length; k++)
        {
            int i = skinIndex[k];
            float shade = skinShade[k], m = skinMask[k] / 255f, inv = 1f - m;
            var a = albedoPixels[i];
            skinBuffer[i] = new Color32(
                (byte)Mathf.Min(255f, a.r * inv + Mathf.Min(255f, r * shade) * m),
                (byte)Mathf.Min(255f, a.g * inv + Mathf.Min(255f, g * shade) * m),
                (byte)Mathf.Min(255f, a.b * inv + Mathf.Min(255f, b * shade) * m), 255);
        }
        skinTexture.SetPixels32(skinBuffer);
        skinTexture.Apply(true);
        foreach (var m in skinMats) m.SetTexture("_BaseMap", skinTexture);
    }

    void OnDestroy()
    {
        foreach (var list in materials) if (list != null) foreach (var m in list) if (m != null) Destroy(m);
        if (skinTexture != null) Destroy(skinTexture);
    }

    // ------------------------------------------------------------ fabric patterns
    /// <summary>Greyscale patterns multiplied with the chosen colour.</summary>
    public static Texture2D PatternTexture(int pattern)
    {
        if (pattern <= 0 || pattern >= patternTextures.Length) return null;
        if (patternTextures[pattern] != null) return patternTextures[pattern];
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, name = "Pattern_" + PatternNames[pattern] };
        var px = new Color[size * size];
        var rng = new System.Random(pattern * 7919);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = 1f;
                switch (pattern)
                {
                    case 1: v = (y / 16) % 2 == 0 ? 1f : 0.55f; break;                                   // stripes
                    case 2: v = ((x / 16) + (y / 16)) % 2 == 0 ? 1f : 0.6f;                             // checks
                            if (x % 32 < 2 || y % 32 < 2) v *= 0.8f; break;
                    case 3: v = 0.78f + 0.22f * Mathf.PerlinNoise(x * 0.9f, y * 0.08f) * (((x + y) % 4) < 2 ? 1f : 0.7f); break; // denim twill
                    case 4: v = 0.8f + 0.2f * Mathf.Abs(Mathf.Sin((x % 16) * Mathf.PI / 8f + (y % 8) * 0.4f)); break;            // knit
                    case 5: { float dx = (x % 32) - 16, dy = (y % 32) - 16; v = dx * dx + dy * dy < 36 ? 0.45f : 1f; break; }     // dots
                }
                v *= 0.97f + 0.03f * (float)rng.NextDouble();
                px[y * size + x] = new Color(v, v, v, 1f);
            }
        tex.SetPixels(px);
        tex.Apply(true);
        patternTextures[pattern] = tex;
        return tex;
    }
}
