using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Small builders for the Phase 5 panels so new controls look like the rest of the themed UI.
// Everything uses layout groups: rows are horizontal groups inside vertical pages.
public static class UIKit
{
    public const float RowHeight = 40f, LabelWidth = 120f, ValueWidth = 78f;
    /// <summary>Usable width inside a sidebar page (sidebar minus padding and scroll bar).</summary>
    public static float ContentWidth = 360f;

    static TMP_FontAsset font;
    public static TMP_FontAsset Font
    {
        get
        {
            if (font != null) return font;
            font = TMP_Settings.defaultFontAsset;
            if (font == null)
            {
                var any = UnityEngine.Object.FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
                if (any != null) font = any.font;
            }
            return font;
        }
    }

    // ------------------------------------------------------------ basics
    public static RectTransform Rect(string name, Transform parent)
    {
        var saved = SceneUI.Claim(name, parent);
        if (saved != null) return saved;
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5; // UI
#if UNITY_EDITOR
        if (!Application.isPlaying) go.AddComponent<SceneUI>().claimed = true; // built in the editor: saved with the scene
#endif
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    public static void Stretch(RectTransform rt, Vector2 offsetMin = default, Vector2 offsetMax = default)
    {
        if (SceneUI.Kept(rt)) return;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    public static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        if (SceneUI.Kept(rt)) return;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    public static LayoutElement Layout(GameObject go, float height = -1, float width = -1, float flexW = -1, float flexH = -1)
    {
        if (go.TryGetComponent(out LayoutElement kept) && SceneUI.Kept(kept)) return kept;
        var le = SceneUI.Need<LayoutElement>(go);
        if (height >= 0) { le.preferredHeight = height; le.minHeight = height; }
        if (width >= 0) { le.preferredWidth = width; le.minWidth = width; }
        if (flexW >= 0) le.flexibleWidth = flexW;
        if (flexH >= 0) le.flexibleHeight = flexH;
        return le;
    }

    public static Image Box(string name, Transform parent, Color color, bool rounded = true)
    {
        var rt = Rect(name, parent);
        if (SceneUI.Kept(rt) && rt.TryGetComponent(out Image saved)) return saved;
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        if (rounded) { img.sprite = UITheme.Rounded; img.type = Image.Type.Sliced; }
        return img;
    }

    public static VerticalLayoutGroup VBox(RectTransform rt, float spacing = 8, int padding = 0)
    {
        if (rt.TryGetComponent(out VerticalLayoutGroup kept) && SceneUI.Kept(rt)) return kept;
        var v = SceneUI.Need<VerticalLayoutGroup>(rt.gameObject);
        v.spacing = spacing;
        v.padding = new RectOffset(padding, padding, padding, padding);
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        return v;
    }

    public static RectTransform HRow(string name, Transform parent, float height = RowHeight, float spacing = 8)
    {
        var rt = Rect(name, parent);
        if (SceneUI.Kept(rt)) return rt;
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;
        h.childAlignment = TextAnchor.MiddleLeft;
        Layout(rt.gameObject, height);
        return rt;
    }

    public static TextMeshProUGUI Label(Transform parent, string text, float size = 18, Color? color = null,
                                        TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft, bool bold = false, string name = "Txt")
    {
        var rt = Rect(name, parent);
        if (SceneUI.Kept(rt) && rt.TryGetComponent(out TextMeshProUGUI saved)) return saved;
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (Font != null) t.font = Font;
        t.text = text;
        t.fontSize = size;
        t.color = color ?? UITheme.Text;
        t.alignment = align;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>Section title with a thin line under it.</summary>
    public static TextMeshProUGUI Header(Transform parent, string text, string name = "Txt_Header")
    {
        var t = Label(parent, text.ToUpperInvariant(), 15, UITheme.TextDim, TextAlignmentOptions.BottomLeft, true, name);
        if (!SceneUI.Kept(t)) t.characterSpacing = 6f;
        Layout(t.gameObject, 30);
        return t;
    }

    public static TextMeshProUGUI Hint(Transform parent, string text, float height = 28, string name = "Txt_Hint")
    {
        var t = Label(parent, text, 15, UITheme.TextDim, TextAlignmentOptions.MidlineLeft, false, name);
        if (!SceneUI.Kept(t)) t.fontStyle = FontStyles.Italic;
        Layout(t.gameObject, height);
        return t;
    }

    public static Button Button(Transform parent, string text, UnityAction onClick, UITheme.ButtonStyle style = UITheme.ButtonStyle.Secondary,
                                float height = RowHeight, float width = -1, string name = null, float fontSize = 17)
    {
        var img = Box(name ?? "Btn_" + text.Replace(" ", ""), parent, UITheme.ButtonColor(style));
        var b = SceneUI.Need<Button>(img.gameObject);
        if (SceneUI.Kept(img))
        {
            if (onClick != null) b.onClick.AddListener(onClick);
            return b;
        }
        b.targetGraphic = img;
        var label = Label(img.transform, text, fontSize, UITheme.Text, TextAlignmentOptions.Center, false, "Text (TMP)");
        label.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(label.rectTransform, new Vector2(6, 0), new Vector2(-6, 0));
        UITheme.StyleButton(b, style);
        if (onClick != null) b.onClick.AddListener(onClick);
        Layout(img.gameObject, height, width, width < 0 ? 1 : 0);
        return b;
    }

    public static void SetText(Button b, string text)
    {
        var t = b != null ? b.GetComponentInChildren<TextMeshProUGUI>(true) : null;
        if (t != null) t.text = text;
    }

    /// <summary>Paints one button of a group as chosen.</summary>
    public static void Highlight(IList<Button> buttons, int index, UITheme.ButtonStyle normal = UITheme.ButtonStyle.Secondary)
    {
        for (int i = 0; i < buttons.Count; i++)
            if (buttons[i] != null && buttons[i].targetGraphic is Image img)
                img.color = i == index ? UITheme.Accent : UITheme.ButtonColor(normal);
    }

    /// <summary>Label, slider and value read-out in one row.</summary>
    public static Slider SliderRow(Transform parent, string name, string label, float min, float max, bool whole,
                                   UnityAction<float> onChange, out TextMeshProUGUI value)
    {
        var row = HRow("Row_" + name, parent);
        var l = Label(row, label, 17, UITheme.Text, TextAlignmentOptions.MidlineLeft, false, "Txt_" + name);
        Layout(l.gameObject, -1, LabelWidth, 0);

        var sRt = Rect("Slider_" + name, row);
        Layout(sRt.gameObject, -1, -1, 1);
        var bg = Box("Background", sRt, UITheme.Track);
        Stretch(bg.rectTransform);
        var fillArea = Rect("Fill Area", sRt);
        Stretch(fillArea);
        var fill = Box("Fill", fillArea, UITheme.Accent);
        Stretch(fill.rectTransform);
        var handleArea = Rect("Handle Slide Area", sRt);
        Stretch(handleArea);
        var handle = Box("Handle", handleArea, Color.white, false);
        bool keep = SceneUI.Kept(sRt);
        if (!keep) handle.rectTransform.sizeDelta = new Vector2(22, 0);

        var s = SceneUI.Need<Slider>(sRt.gameObject);
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        s.minValue = min;
        s.maxValue = max;
        s.wholeNumbers = whole;
        if (!keep) UITheme.StyleSlider(s);
        if (onChange != null) s.onValueChanged.AddListener(onChange);

        value = Label(row, "", 16, UITheme.TextDim, TextAlignmentOptions.MidlineRight, false, "Txt_" + name + "Value");
        Layout(value.gameObject, -1, ValueWidth, 0);
        return s;
    }

    public static TMP_InputField Input(Transform parent, string placeholder, UnityAction<string> onEndEdit, string name = "Input", float height = RowHeight)
    {
        var bg = Box(name, parent, UITheme.Track);
        Layout(bg.gameObject, height, -1, 1);
        var area = Rect("Text Area", bg.transform);
        Stretch(area, new Vector2(10, 4), new Vector2(-10, -4));
        SceneUI.Need<RectMask2D>(area.gameObject);

        var ph = Label(area, placeholder, 17, UITheme.TextDim, TextAlignmentOptions.MidlineLeft, false, "Placeholder");
        ph.fontStyle = FontStyles.Italic;
        Stretch(ph.rectTransform);
        var text = Label(area, "", 17, UITheme.Text, TextAlignmentOptions.MidlineLeft, false, "Text");
        text.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(text.rectTransform);

        if (SceneUI.Kept(bg) && bg.TryGetComponent(out TMP_InputField kept))
        {
            if (onEndEdit != null) kept.onEndEdit.AddListener(onEndEdit);
            return kept;
        }
        var f = bg.gameObject.AddComponent<TMP_InputField>();
        f.targetGraphic = bg;
        f.textViewport = area;
        f.textComponent = text;
        f.placeholder = ph;
        f.fontAsset = Font;
        f.pointSize = 17;
        f.characterLimit = 24;
        f.lineType = TMP_InputField.LineType.SingleLine;
        UITheme.StyleInput(f);
        if (onEndEdit != null) f.onEndEdit.AddListener(onEndEdit);
        return f;
    }

    /// <summary>Row of equal buttons where one is chosen (like a segmented control).</summary>
    public static List<Button> Segmented(Transform parent, string name, IList<string> options, Action<int> onPick, float height = RowHeight, int perRow = 0, float fontSize = 16)
    {
        var list = new List<Button>();
        RectTransform container;
        if (perRow > 0)
        {
            container = Rect("Grid_" + name, parent);
            if (!SceneUI.Kept(container))
            {
                var g = container.gameObject.AddComponent<GridLayoutGroup>();
                g.spacing = new Vector2(6, 6);
                g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                g.constraintCount = perRow;
                int rows = Mathf.CeilToInt(options.Count / (float)perRow);
                Layout(container.gameObject, rows * height + (rows - 1) * 6);
                g.cellSize = new Vector2(Mathf.Floor((ContentWidth - (perRow - 1) * 6f) / perRow), height);
            }
        }
        else container = HRow("Row_" + name, parent, height, 6);

        for (int i = 0; i < options.Count; i++)
        {
            int index = i;
            var b = Button(container, options[i], () => onPick?.Invoke(index), UITheme.ButtonStyle.Secondary, height, -1, $"Btn_{name}_{i}", fontSize);
            list.Add(b);
        }
        return list;
    }

    /// <summary>Grid of colour chips.</summary>
    public static List<Button> Swatches(Transform parent, string name, IList<Color> colors, Action<int> onPick, float cell = 34)
    {
        var rt = Rect("Swatches_" + name, parent);
        if (!SceneUI.Kept(rt))
        {
            var g = rt.gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(cell, cell);
            g.spacing = new Vector2(6, 6);
        }
        int perRow = Mathf.Max(1, Mathf.FloorToInt((ContentWidth + 6f) / (cell + 6f)));
        int rows = Mathf.CeilToInt(colors.Count / (float)perRow);
        Layout(rt.gameObject, rows * cell + (rows - 1) * 6);
        var list = new List<Button>();
        for (int i = 0; i < colors.Count; i++)
        {
            int index = i;
            var img = Box($"Swatch_{i}", rt, colors[i]);
            var b = SceneUI.Need<Button>(img.gameObject);
            b.targetGraphic = img;
            var cb = UITheme.Tint();
            cb.normalColor = Color.white; cb.colorMultiplier = 1f; cb.highlightedColor = new Color(0.85f, 0.85f, 0.85f); cb.pressedColor = new Color(0.7f, 0.7f, 0.7f); cb.selectedColor = Color.white;
            b.colors = cb;
            b.onClick.AddListener(() => onPick?.Invoke(index));
            list.Add(b);
        }
        return list;
    }

    /// <summary>Outline drawn round the chosen swatch.</summary>
    public static void MarkSwatch(IList<Button> swatches, int index)
    {
        for (int i = 0; i < swatches.Count; i++)
        {
            var o = SceneUI.Need<Outline>(swatches[i].gameObject);
            o.effectColor = Color.white;
            o.effectDistance = new Vector2(3, -3);
            o.enabled = i == index;
        }
    }

    public static void Spacer(Transform parent, float height)
    {
        var rt = Rect("Spacer", parent);
        Layout(rt.gameObject, height);
    }

    // ------------------------------------------------------------ scrolling pages
    /// <summary>
    /// Puts a sidebar page inside a scroll view so long pages fit on small screens. Returns the
    /// new scroll root, which takes over the page's place (and its LayoutElement) in the sidebar.
    /// </summary>
    public static GameObject WrapInScroll(GameObject page)
    {
        var pageRt = (RectTransform)page.transform;
        var parent = pageRt.parent;
        int sibling = pageRt.GetSiblingIndex();

        var root = Rect("Scroll_" + page.name, parent);
        root.SetSiblingIndex(sibling);
        var pageLe = page.GetComponent<LayoutElement>();
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.flexibleHeight = pageLe != null && pageLe.flexibleHeight > 0 ? pageLe.flexibleHeight : 1;
        le.flexibleWidth = 1;
        le.minHeight = 100;

        // The page's background moves to the scroll root
        var bg = root.gameObject.AddComponent<Image>();
        var pageImg = page.GetComponent<Image>();
        bg.sprite = UITheme.Rounded; bg.type = Image.Type.Sliced;
        bg.color = pageImg != null ? pageImg.color : UITheme.Surface;
        if (pageImg != null) pageImg.enabled = false;

        var viewport = Rect("Viewport", root);
        Stretch(viewport, new Vector2(0, 4), new Vector2(-10, -4));
        viewport.gameObject.AddComponent<RectMask2D>();

        pageRt.SetParent(viewport, false);
        pageRt.anchorMin = new Vector2(0, 1);
        pageRt.anchorMax = new Vector2(1, 1);
        pageRt.pivot = new Vector2(0.5f, 1);
        pageRt.anchoredPosition = Vector2.zero;
        pageRt.sizeDelta = new Vector2(0, pageRt.sizeDelta.y);
        if (pageLe != null) pageLe.ignoreLayout = true;
        var fitter = SceneUI.Need<ContentSizeFitter>(page);
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        var bar = Box("Scrollbar", root, UITheme.Track);
        var barRt = bar.rectTransform;
        barRt.anchorMin = new Vector2(1, 0); barRt.anchorMax = new Vector2(1, 1); barRt.pivot = new Vector2(1, 0.5f);
        barRt.offsetMin = new Vector2(-8, 8); barRt.offsetMax = new Vector2(-2, -8);
        var handleArea = Rect("Sliding Area", barRt);
        Stretch(handleArea);
        var handle = Box("Handle", handleArea, UITheme.ControlHi);
        Stretch(handle.rectTransform);
        var sb = bar.gameObject.AddComponent<Scrollbar>();
        sb.handleRect = handle.rectTransform;
        sb.targetGraphic = handle;
        sb.direction = Scrollbar.Direction.BottomToTop;

        var scroll = root.gameObject.AddComponent<ScrollRect>();
        scroll.content = pageRt;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        scroll.verticalScrollbar = sb;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        root.gameObject.SetActive(page.activeSelf);
        page.SetActive(true);
        return root.gameObject;
    }

    /// <summary>Three sliders (hue, saturation, brightness) for picking any colour.</summary>
    public class HsvPicker
    {
        public Slider hue, sat, val;
        TextMeshProUGUI hueText, satText, valText;
        Image preview;
        readonly Action<Color> onChange;

        public HsvPicker(Transform parent, string name, Action<Color> changed)
        {
            onChange = changed;
            hue = SliderRow(parent, name + "Hue", "Hue", 0, 360, true, _ => Changed(), out hueText);
            sat = SliderRow(parent, name + "Sat", "Saturation", 0, 100, true, _ => Changed(), out satText);
            val = SliderRow(parent, name + "Val", "Brightness", 0, 100, true, _ => Changed(), out valText);
            // A colour chip in place of the hue read-out
            preview = Box("Preview", hueText.transform, Color.white);
            if (SceneUI.Kept(preview)) return;
            preview.rectTransform.anchorMin = new Vector2(1, 0.15f); preview.rectTransform.anchorMax = new Vector2(1, 0.85f);
            preview.rectTransform.pivot = new Vector2(1, 0.5f);
            preview.rectTransform.sizeDelta = new Vector2(40, 0);
            preview.rectTransform.anchoredPosition = Vector2.zero;
        }

        void Changed()
        {
            var c = Color.HSVToRGB(hue.value / 360f, sat.value / 100f, val.value / 100f);
            Show(c);
            onChange?.Invoke(c);
        }

        /// <summary>Move the sliders to a colour without raising the change event.</summary>
        public void Show(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            // Keep the hue slider where it is for greys (hue is undefined)
            if (s > 0.01f && v > 0.01f) hue.SetValueWithoutNotify(Mathf.Round(h * 360f));
            sat.SetValueWithoutNotify(Mathf.Round(s * 100f));
            val.SetValueWithoutNotify(Mathf.Round(v * 100f));
            hueText.text = "";
            satText.text = Mathf.RoundToInt(s * 100f) + "%";
            valText.text = Mathf.RoundToInt(v * 100f) + "%";
            preview.color = c;
        }
    }

    /// <summary>Text field row with a label on the left.</summary>
    public static TMP_InputField NameRow(Transform parent, string name, string label, UnityAction<string> onEndEdit)
    {
        var row = HRow("Row_" + name, parent);
        var l = Label(row, label, 17, UITheme.Text, TextAlignmentOptions.MidlineLeft, false, "Txt_" + name);
        Layout(l.gameObject, -1, LabelWidth, 0);
        return Input(row, "Type a name...", onEndEdit, "Input_" + name);
    }

    /// <summary>Section title with a small button on the right (e.g. Reset).</summary>
    public static Button HeaderWithButton(Transform parent, string title, string buttonText, UnityAction onClick, string name)
    {
        var row = HRow("Row_" + name + "Header", parent, 40, 8);
        var t = Label(row, title, 24, UITheme.Text, TextAlignmentOptions.MidlineLeft, true, "Txt_" + name + "Header");
        Layout(t.gameObject, -1, -1, 1);
        return Button(row, buttonText, onClick, UITheme.ButtonStyle.Ghost, 34, 110, "Btn_Reset" + name, 15);
    }

    /// <summary>Is the mouse over a UI text field being typed in? Shortcuts are ignored then.</summary>
    public static bool TypingInField()
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        var go = es != null ? es.currentSelectedGameObject : null;
        return go != null && go.GetComponent<TMP_InputField>() is TMP_InputField f && f.isFocused;
    }
}
