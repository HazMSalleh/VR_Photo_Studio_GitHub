using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One look for every screen: dark neutral panels (like photo editing software), rounded
// controls and a single blue accent. Apply(root) restyles existing uGUI controls; the
// UIKit builders use the same colours and sprites for new controls.
public static class UITheme
{
    // ------------------------------------------------------------ palette
    public static readonly Color Background = Hex(0x17181B);
    public static readonly Color Panel      = Hex(0x1F2125);
    public static readonly Color Surface    = Hex(0x272A2F);
    public static readonly Color Control    = Hex(0x33373D);
    public static readonly Color ControlHi  = Hex(0x3E434A);
    public static readonly Color Track      = Hex(0x14161A);
    public static readonly Color Border     = Hex(0x3A3E45);
    public static readonly Color Text       = Hex(0xE8EAED);
    public static readonly Color TextDim    = Hex(0x9AA0A8);
    public static readonly Color Accent     = Hex(0x3D8BFF);
    public static readonly Color AccentDark = Hex(0x2563C9);
    public static readonly Color Success    = Hex(0x3FB868);
    public static readonly Color Danger     = Hex(0xE5534B);
    public static readonly Color Warning    = Hex(0xE3B341);

    public const float Radius = 10f;

    public static Color Hex(int rgb, float a = 1f) =>
        new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

    // ------------------------------------------------------------ sprites
    // Saved as PNG assets in Resources/UI by the Phase 5 editor setup (so scenes can reference
    // them); generated in memory if the assets are missing.
    public const string RoundedName = "UI_Rounded", CircleName = "UI_Circle", TriangleName = "UI_Triangle",
                        RingName = "UI_Ring", SquareName = "UI_Square";
    static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

    public static Sprite Rounded => Get(RoundedName);
    public static Sprite Circle => Get(CircleName);
    public static Sprite Triangle => Get(TriangleName);
    public static Sprite Ring => Get(RingName);
    public static Sprite Square => Get(SquareName);

    static Sprite Get(string name)
    {
        if (sprites.TryGetValue(name, out var s) && s != null) return s;
        s = Resources.Load<Sprite>("UI/" + name);
        if (s == null)
        {
            var tex = MakeTexture(name);
            var border = BorderFor(name);
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
            s.name = name;
        }
        sprites[name] = s;
        return s;
    }

    public static Vector4 BorderFor(string name) => name == RoundedName ? new Vector4(16, 16, 16, 16) : Vector4.zero;

    /// <summary>White anti-aliased shapes; tinted by Image.color.</summary>
    public static Texture2D MakeTexture(string name)
    {
        int size = name == RoundedName ? 48 : 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = name, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float a = Coverage(name, x + 0.5f, y + 0.5f, size);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    static float Coverage(string name, float x, float y, int size)
    {
        float h = size / 2f;
        switch (name)
        {
            case RoundedName:
            {
                const float r = 14f;
                float dx = Mathf.Max(Mathf.Abs(x - h) - (h - r), 0f);
                float dy = Mathf.Max(Mathf.Abs(y - h) - (h - r), 0f);
                return r - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f;
            }
            case CircleName:
                return h - 1f - Vector2.Distance(new Vector2(x, y), new Vector2(h, h)) + 0.5f;
            case RingName:
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(h, h));
                return Mathf.Min(h - 1f - d, d - (h - 7f)) + 0.5f;
            }
            case TriangleName:
            {
                // Pointing up (+y), apex at the top
                Vector2 p = new Vector2(x, y), a = new Vector2(h, size - 2f), b = new Vector2(2f, 2f), c = new Vector2(size - 2f, 2f);
                return Mathf.Min(Edge(p, b, a), Mathf.Min(Edge(p, a, c), Edge(p, c, b))) + 0.5f;
            }
            default:
                return 1f;
        }
    }

    static float Edge(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 e = b - a;
        Vector2 n = new Vector2(e.y, -e.x).normalized;
        return Vector2.Dot(p - a, n);
    }

    // ------------------------------------------------------------ button colours
    /// <summary>Hover brightens, press darkens. The Image colour is the resting colour.</summary>
    public static ColorBlock Tint()
    {
        var cb = ColorBlock.defaultColorBlock;
        cb.colorMultiplier = 1.25f;
        cb.normalColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.highlightedColor = new Color(0.98f, 0.98f, 0.98f, 1f);
        cb.pressedColor = new Color(0.62f, 0.62f, 0.62f, 1f);
        cb.selectedColor = cb.normalColor;
        cb.disabledColor = new Color(0.8f, 0.8f, 0.8f, 0.35f);
        cb.fadeDuration = 0.08f;
        return cb;
    }

    public enum ButtonStyle { Secondary, Primary, Danger, Ghost, Tab }

    public static Color ButtonColor(ButtonStyle s) => s switch
    {
        ButtonStyle.Primary => Accent,
        ButtonStyle.Danger => Hex(0x4A2326),
        ButtonStyle.Ghost => Surface,
        ButtonStyle.Tab => Surface,
        _ => Control,
    };

    public static void StyleButton(Button b, ButtonStyle style)
    {
        if (b == null) return;
        b.transition = Selectable.Transition.ColorTint;
        b.colors = Tint();
        if (b.targetGraphic is Image img)
        {
            img.sprite = Rounded;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
            img.color = ButtonColor(style);
        }
        foreach (var t in b.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            t.color = style == ButtonStyle.Danger ? Hex(0xFF9A94) : Text;
            t.fontStyle = style == ButtonStyle.Primary ? FontStyles.Bold : FontStyles.Normal;
            t.characterSpacing = 0f;
        }
    }

    // ------------------------------------------------------------ restyle a whole hierarchy
    /// <summary>Restyles every uGUI control under root. Safe to run more than once.</summary>
    public static void Apply(Transform root)
    {
        if (root == null) return;

        foreach (var img in root.GetComponentsInChildren<Image>(true))
        {
            if (img.GetComponent<Selectable>() != null || IsPartOfControl(img.transform)) continue;
            if (!IsDefaultSprite(img.sprite)) continue; // keep pictures and custom art
            string n = img.name;
            if (n.StartsWith("Panel_TopBar")) { Flat(img, Background); }
            else if (n.StartsWith("Panel_LeftSidebar") || n.StartsWith("Panel_RightSidebar")) { Flat(img, Panel); }
            else if (n.StartsWith("Panel_") || n.StartsWith("Page_") || n.StartsWith("Card")) { RoundedImg(img, Surface); }
            else if (n == "ToolBar") { RoundedImg(img, new Color(Panel.r, Panel.g, Panel.b, 0.88f)); }
            else if (n.StartsWith("CaptureOverlay")) { Flat(img, new Color(0.05f, 0.05f, 0.06f, 0.96f)); }
            else if (img.color.a > 0.05f && img.GetComponentInParent<Canvas>() != null && img.transform.parent != null &&
                     img.transform.parent.GetComponent<Canvas>() != null && img.rectTransform.rect.width > 800f)
            { Flat(img, Background); } // full-screen backgrounds of the menu scenes
        }

        foreach (var b in root.GetComponentsInChildren<Button>(true))
        {
            string n = b.name;
            ButtonStyle s = ButtonStyle.Secondary;
            if (n.Contains("Capture") || n.Contains("Save") || n.Contains("Start") || n.Contains("Sandbox") || n == "Btn_Tutorial" ||
                n.Contains("Enter") || n.Contains("Next") || n.Contains("Primary")) s = ButtonStyle.Primary;
            else if (n.Contains("Remove") || n.Contains("Delete") || n.Contains("Exit") || n.Contains("Quit") || n.Contains("Danger")) s = ButtonStyle.Danger;
            else if (n.StartsWith("Tab_")) s = ButtonStyle.Tab;
            StyleButton(b, s);
        }

        foreach (var s in root.GetComponentsInChildren<Slider>(true)) StyleSlider(s);
        foreach (var d in root.GetComponentsInChildren<TMP_Dropdown>(true)) StyleDropdown(d);
        foreach (var t in root.GetComponentsInChildren<Toggle>(true)) if (t.GetComponentInParent<TMP_Dropdown>(true) == null) StyleToggle(t);
        foreach (var sb in root.GetComponentsInChildren<Scrollbar>(true)) StyleScrollbar(sb);
        foreach (var f in root.GetComponentsInChildren<TMP_InputField>(true)) StyleInput(f);

        foreach (var t in root.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (t.GetComponentInParent<Selectable>(true) != null) continue;
            // Keep colours set on purpose (meter, status, hints); recolour plain white / black / grey text
            Color.RGBToHSV(t.color, out _, out float sat, out _);
            if (sat < 0.25f) t.color = t.fontStyle.HasFlag(FontStyles.Italic) ? TextDim : Text;
        }
    }

    static bool IsPartOfControl(Transform t)
    {
        for (var p = t.parent; p != null; p = p.parent)
            if (p.GetComponent<Selectable>() != null || p.GetComponent<TMP_Dropdown>() != null) return true;
        return false;
    }

    static bool IsDefaultSprite(Sprite s) =>
        s == null || s.name == "UISprite" || s.name == "Background" || s.name == "InputFieldBackground" ||
        s.name == "UIMask" || s.name == RoundedName || s.name == SquareName;

    static void Flat(Image img, Color c) { img.sprite = null; img.type = Image.Type.Simple; img.color = c; }

    static void RoundedImg(Image img, Color c)
    {
        img.sprite = Rounded;
        img.type = Image.Type.Sliced;
        img.color = c;
    }

    public static void StyleSlider(Slider s)
    {
        if (s == null) return;
        s.transition = Selectable.Transition.ColorTint;
        s.colors = Tint();
        var bg = s.transform.Find("Background") as RectTransform;
        if (bg != null)
        {
            RoundedImg(bg.GetComponent<Image>(), Track);
            bg.anchorMin = new Vector2(0, 0.38f); bg.anchorMax = new Vector2(1, 0.62f);
            bg.offsetMin = bg.offsetMax = Vector2.zero;
        }
        if (s.fillRect != null)
        {
            var fill = s.fillRect.GetComponent<Image>();
            if (fill != null) RoundedImg(fill, Accent);
            var area = s.fillRect.parent as RectTransform;
            if (area != null) { area.anchorMin = new Vector2(0, 0.38f); area.anchorMax = new Vector2(1, 0.62f); area.offsetMin = new Vector2(4, 0); area.offsetMax = new Vector2(-4, 0); }
            s.fillRect.offsetMin = new Vector2(-4, 0); s.fillRect.offsetMax = new Vector2(4, 0);
        }
        if (s.handleRect != null)
        {
            var h = s.handleRect.GetComponent<Image>();
            if (h != null) { h.sprite = Circle; h.type = Image.Type.Simple; h.color = Color.white; h.preserveAspect = true; }
            s.handleRect.sizeDelta = new Vector2(22, 0);
            var area = s.handleRect.parent as RectTransform;
            if (area != null) { area.anchorMin = new Vector2(0, 0.1f); area.anchorMax = new Vector2(1, 0.9f); area.offsetMin = new Vector2(11, 0); area.offsetMax = new Vector2(-11, 0); }
            s.targetGraphic = h;
        }
    }

    public static void StyleDropdown(TMP_Dropdown d)
    {
        if (d == null) return;
        d.transition = Selectable.Transition.ColorTint;
        d.colors = Tint();
        if (d.targetGraphic is Image img) RoundedImg(img, Control);
        if (d.captionText != null) d.captionText.color = Text;
        if (d.itemText != null) d.itemText.color = Text;
        var arrow = d.transform.Find("Arrow");
        if (arrow != null && arrow.TryGetComponent(out Image a)) a.color = TextDim;
        if (d.template != null)
        {
            if (d.template.TryGetComponent(out Image t)) RoundedImg(t, Surface);
            foreach (var tg in d.template.GetComponentsInChildren<Toggle>(true))
            {
                tg.transition = Selectable.Transition.ColorTint;
                var cb = Tint();
                tg.colors = cb;
                if (tg.targetGraphic is Image bg) { bg.sprite = Rounded; bg.type = Image.Type.Sliced; bg.color = Surface; }
                if (tg.graphic is Image check) check.color = Accent;
            }
            var vp = d.template.Find("Viewport");
            if (vp != null && vp.TryGetComponent(out Image vi)) { vi.sprite = null; vi.color = Color.white; }
        }
    }

    public static void StyleToggle(Toggle t)
    {
        t.transition = Selectable.Transition.ColorTint;
        t.colors = Tint();
        if (t.targetGraphic is Image bg) RoundedImg(bg, Control);
        if (t.graphic is Image check) check.color = Accent;
    }

    public static void StyleScrollbar(Scrollbar sb)
    {
        if (sb.TryGetComponent(out Image bg)) RoundedImg(bg, Track);
        if (sb.handleRect != null && sb.handleRect.TryGetComponent(out Image h)) RoundedImg(h, ControlHi);
        sb.transition = Selectable.Transition.ColorTint;
        sb.colors = Tint();
    }

    public static void StyleInput(TMP_InputField f)
    {
        f.transition = Selectable.Transition.ColorTint;
        f.colors = Tint();
        if (f.targetGraphic is Image img) RoundedImg(img, Track);
        if (f.textComponent != null) f.textComponent.color = Text;
        if (f.placeholder is TextMeshProUGUI p) p.color = TextDim;
        f.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.45f);
        f.caretColor = Text;
    }

    /// <summary>Keep the list / tab highlight colours of the existing panels in line with the theme.</summary>
    public static void ApplySelectionColours(Transform root)
    {
        foreach (var c in root.GetComponentsInChildren<SidebarTabs>(true)) { c.normalColor = Surface; c.selectedColor = Accent; }
        foreach (var c in root.GetComponentsInChildren<LightPanelUI>(true)) { c.normalColor = Control; c.selectedColor = Accent; }
        foreach (var c in root.GetComponentsInChildren<ModelPanelUI>(true)) { c.normalColor = Control; c.selectedColor = Accent; }
        foreach (var c in Object.FindObjectsByType<PosePresetController>(FindObjectsInactive.Include)) { c.normalColor = Control; c.selectedColor = Accent; }
    }
}
