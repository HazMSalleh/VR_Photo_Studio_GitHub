using UnityEngine;
using UnityEngine.UI;

// Sizes of the workspace panels. The user drags a grip to resize a panel, and the viewfinder takes
// the space that is left (it keeps its 16:9 shape, so the photo is always what the frame shows).
//  - settings sidebar: grip on its left edge (both modes)
//  - lesson panel:     grip on its right edge (Learning Mode)
//  - Top View map:     grip on its bottom corner
//  - camera panel:     grip on its bottom right corner (scales the whole panel)
// Free Sandbox has no left panel: the viewfinder fills the space and the map floats on top of it.
// In Learning Mode the map keeps its own strip above the viewfinder.
// Sizes are remembered per mode. The normal sizes are the ones saved in the scene.
public class WorkspaceLayout : MonoBehaviour
{
    const float Gap = 12f, Edge = 12f, UndoWidth = 380f;
    const float MinRight = 384f, MaxRight = 760f, MinLeft = 300f, MaxLeft = 640f;
    static readonly Vector2 MinMap = new Vector2(260f, 150f);

    struct Sizes { public float left, right, pad; public Vector2 map; }

    Canvas canvas;
    RectTransform canvasRt, left, right, bottom, area, holder, viewfinder, pad, padBody, undoBar, capture;
    TMPro.TextMeshProUGUI meter;
    TopViewMap map;
    ResizeHandle mapHandle, padHandle;
    AspectRatioFitter fitter;
    bool learning;
    Sizes normal, wanted, start;
    float topInset;                 // from the canvas top to the viewport area
    Vector2 lastCanvas;
    float lastPadHeight;
    bool lastCollapsed;
    float lastMeterWidth = 300f;

    public RectTransform[] Handles { get; private set; } = new RectTransform[0];

    string Key(string n) => "VRPhotoStudio.Layout." + (learning ? "Learning." : "Sandbox.") + n;

    public void Build(Canvas root, RectTransform view, TopViewMap topView, bool learningMode)
    {
        canvas = root;
        canvasRt = (RectTransform)canvas.transform;
        viewfinder = view;
        map = topView;
        learning = learningMode;
        foreach (var t in canvas.GetComponentsInChildren<RectTransform>(true))
            switch (t.name)
            {
                case "Panel_LeftSidebar": left = t; break;
                case "Panel_RightSidebar": right = t; break;
                case "Panel_BottomBar": bottom = t; break;
                case "ViewportArea": area = t; break;
                case "ViewfinderHolder": holder = t; break;
                case "ToolBar": pad = t; break;
                case "CamBody": padBody = t; break;
                case "UndoBar": undoBar = t; break;
                case "Btn_Capture": capture = t; break;
                case "Txt_ExposureMeter": meter = t.GetComponent<TMPro.TextMeshProUGUI>(); break;
            }
        if (left == null || right == null || area == null || holder == null || pad == null || map == null)
        {
            Debug.LogWarning("WorkspaceLayout: a panel is missing, sizes stay fixed.");
            enabled = false;
            return;
        }
        fitter = viewfinder.GetComponent<AspectRatioFitter>();
        topInset = -area.offsetMax.y;

        normal = new Sizes { left = left.sizeDelta.x, right = right.sizeDelta.x, pad = pad.localScale.x, map = map.panelSize };
        wanted = normal;
        if (Application.isPlaying)
        {
            wanted.left = PlayerPrefs.GetFloat(Key("Left"), normal.left);
            wanted.right = PlayerPrefs.GetFloat(Key("Right"), normal.right);
            wanted.pad = PlayerPrefs.GetFloat(Key("Pad"), normal.pad);
            wanted.map = new Vector2(PlayerPrefs.GetFloat(Key("MapW"), normal.map.x), PlayerPrefs.GetFloat(Key("MapH"), normal.map.y));
        }

        left.gameObject.SetActive(learning);
        PlaceMap();

        var leftHandle = EdgeHandle(left, "Resize_Left", true);
        Connect(leftHandle, d => wanted.left = start.left + d.x, () => wanted.left = normal.left);
        var rightHandle = EdgeHandle(right, "Resize_Right", false);
        Connect(rightHandle, d => wanted.right = start.right - d.x, () => wanted.right = normal.right);

        // The map grows away from the side it is attached to (from both sides when centred)
        var mapRt = (RectTransform)map.transform;
        bool attachedRight = mapRt.pivot.x > 0.75f;
        float grow = attachedRight ? -1f : mapRt.pivot.x > 0.25f ? 2f : 1f;
        mapHandle = CornerHandle(mapRt, "Resize_Map", attachedRight);
        Connect(mapHandle, d => wanted.map = start.map + new Vector2(d.x * grow, -d.y), () => wanted.map = normal.map);

        padHandle = CornerHandle(pad, "Resize_Camera", false);
        Connect(padHandle, d =>
        {
            // The panel keeps its shape: use the direction that was dragged most
            float byWidth = d.x / pad.rect.width, byHeight = -d.y / Mathf.Max(1f, pad.rect.height);
            wanted.pad = start.pad + (Mathf.Abs(byWidth) > Mathf.Abs(byHeight) ? byWidth : byHeight);
        }, () => wanted.pad = normal.pad);

        Handles = learning
            ? new[] { Rt(leftHandle), Rt(rightHandle), Rt(mapHandle), Rt(padHandle) }
            : new[] { Rt(rightHandle), Rt(mapHandle), Rt(padHandle) };

        foreach (var g in right.GetComponentsInChildren<GridLayoutGroup>(true)) SceneUI.Need<GridFitWidth>(g.gameObject);
        Apply();
    }

    static RectTransform Rt(Component c) => (RectTransform)c.transform;

    void PlaceMap()
    {
        var rt = (RectTransform)map.transform;
        var parent = learning ? area : viewfinder;
        if (rt.parent == parent) return; // as saved in the scene
        rt.SetParent(parent, false);
        var corner = learning ? new Vector2(0.5f, 1f) : Vector2.one;
        rt.anchorMin = rt.anchorMax = rt.pivot = corner;
        rt.anchoredPosition = learning ? new Vector2(0f, -6f) : new Vector2(-Edge, -Edge);
        rt.SetAsLastSibling();
    }

    // ------------------------------------------------------------ grips
    void Connect(ResizeHandle h, System.Action<Vector2> drag, System.Action reset)
    {
        h.began = () => start = wanted;
        h.moved = d => { drag(d); Apply(); };
        h.ended = () => { wanted = Fitted(); Save(); };
        h.resetSize = () => { reset(); Apply(); Save(); };
    }

    // The grip lies in the gap between the panel and the viewfinder
    static ResizeHandle EdgeHandle(RectTransform panel, string name, bool onRight)
    {
        var hit = UIKit.Box(name, panel, Color.clear, false);
        var rt = hit.rectTransform;
        if (!SceneUI.Kept(rt))
        {
            float x = onRight ? 1f : 0f;
            rt.anchorMin = new Vector2(x, 0f);
            rt.anchorMax = new Vector2(x, 1f);
            rt.pivot = new Vector2(1f - x, 0.5f);
            rt.sizeDelta = new Vector2(Gap, 0f);
            rt.anchoredPosition = Vector2.zero;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }
        var grip = UIKit.Box("Grip", rt, UITheme.TextDim);
        grip.raycastTarget = false;
        UIKit.Place(grip.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5f, 64f));
        return SceneUI.Need<ResizeHandle>(rt.gameObject);
    }

    static ResizeHandle CornerHandle(RectTransform panel, string name, bool onLeft)
    {
        var hit = UIKit.Box(name, panel, Color.clear, false);
        var rt = hit.rectTransform;
        bool kept = SceneUI.Kept(rt);
        // The side depends on the mode, so it is always set
        var corner = new Vector2(onLeft ? 0f : 1f, 0f);
        rt.anchorMin = rt.anchorMax = rt.pivot = corner;
        rt.localScale = new Vector3(1f, 1f, 1f);
        rt.anchoredPosition = Vector2.zero;
        rt.SetAsLastSibling();
        if (!kept)
        {
            rt.sizeDelta = new Vector2(24f, 24f);
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }
        for (int i = 0; i < 2; i++)
        {
            // Two short diagonal lines, the usual sign for a corner that can be dragged
            var line = UIKit.Box("Grip" + i, rt, UITheme.TextDim, false);
            line.raycastTarget = false;
            var lrt = line.rectTransform;
            float inset = 5f + i * 3f;
            lrt.anchorMin = lrt.anchorMax = corner;
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.sizeDelta = new Vector2(8f + i * 8f, 2f);
            lrt.anchoredPosition = new Vector2(onLeft ? inset : -inset, inset);
            lrt.localEulerAngles = new Vector3(0f, 0f, onLeft ? -45f : 45f);
        }
        return SceneUI.Need<ResizeHandle>(rt.gameObject);
    }

    // ------------------------------------------------------------ layout
    Vector2 View(Sizes s, float strip)
    {
        Vector2 c = canvasRt.rect.size;
        float w = c.x - s.right - Gap - (learning ? s.left : 0f) - Gap;
        float h = c.y - topInset - area.offsetMin.y - strip;
        float ratio = fitter != null ? fitter.aspectRatio : 16f / 9f;
        w = Mathf.Min(w, h * ratio);
        return new Vector2(w, w / ratio);
    }

    float Strip(Sizes s) => learning ? (map.Collapsed ? TopViewMap.HeaderHeight : s.map.y) + Gap : 0f;

    /// <summary>The wanted sizes, limited to what fits in the window.</summary>
    Sizes Fitted()
    {
        var s = wanted;
        Vector2 c = canvasRt.rect.size;
        float room = c.x - Gap * 2f - (learning ? 640f : 900f); // always leave a usable viewfinder
        s.right = Mathf.Clamp(s.right, MinRight, Mathf.Max(MinRight, Mathf.Min(MaxRight, room - (learning ? MinLeft : 0f))));
        s.left = Mathf.Clamp(s.left, MinLeft, Mathf.Max(MinLeft, Mathf.Min(MaxLeft, room - s.right)));

        float padWidth = pad.rect.width > 1f ? pad.rect.width : 184f;
        float padHeight = pad.rect.height > 1f ? pad.rect.height : 520f;
        if (learning)
        {
            float areaWidth = c.x - s.left - s.right - Gap * 2f, areaHeight = c.y - topInset - area.offsetMin.y;
            s.map.x = Mathf.Clamp(s.map.x, MinMap.x, Mathf.Max(MinMap.x, areaWidth));
            s.map.y = Mathf.Clamp(s.map.y, MinMap.y, Mathf.Max(MinMap.y, areaHeight - 360f));
        }
        Vector2 v = View(s, Strip(s));
        float mapRoom = learning ? 0f : MinMap.x + Edge;
        float fit = Mathf.Min((v.y - Edge * 2f) / padHeight, (v.x - UndoWidth - Edge * 3f - mapRoom) / padWidth);
        s.pad = Mathf.Min(Mathf.Clamp(s.pad, 0.7f, 1.8f), Mathf.Max(0.55f, fit));
        if (!learning)
        {
            // The map may not cover the camera panel or the undo bar
            s.map.x = Mathf.Clamp(s.map.x, MinMap.x, Mathf.Max(MinMap.x, v.x - padWidth * s.pad - UndoWidth - Edge * 4f));
            s.map.y = Mathf.Clamp(s.map.y, MinMap.y, Mathf.Max(MinMap.y, v.y - Edge * 2f));
        }
        return s;
    }

    public void Apply()
    {
        var s = Fitted();
        left.sizeDelta = new Vector2(s.left, left.sizeDelta.y);
        right.sizeDelta = new Vector2(s.right, right.sizeDelta.y);
        float leftEdge = learning ? s.left : 0f;
        area.offsetMin = new Vector2(leftEdge + Gap, area.offsetMin.y);
        area.offsetMax = new Vector2(-(s.right + Gap), area.offsetMax.y);
        if (bottom != null)
        {
            bottom.offsetMin = new Vector2(leftEdge, bottom.offsetMin.y);
            bottom.offsetMax = new Vector2(-s.right, bottom.offsetMax.y);
        }
        if (bottom != null && capture != null && meter != null)
        {
            // Capture stays in the middle, or moves right when the exposure text needs the room
            float half = (canvasRt.rect.width - leftEdge - s.right) / 2f, button = capture.sizeDelta.x / 2f;
            float textEnd = meter.rectTransform.anchoredPosition.x + lastMeterWidth + Edge;
            float x = Mathf.Clamp(textEnd + button - half, 0f, Mathf.Max(0f, half - button));
            capture.anchoredPosition = new Vector2(x, capture.anchoredPosition.y);
        }
        float strip = Strip(s);
        holder.offsetMin = Vector2.zero;
        holder.offsetMax = new Vector2(0f, -strip);

        map.SetSize(s.map);
        pad.localScale = new Vector3(s.pad, s.pad, 1f);
        mapHandle.gameObject.SetActive(!map.Collapsed);
        padHandle.gameObject.SetActive(padBody == null || padBody.gameObject.activeSelf);

        if (undoBar != null)
        {
            // In the middle, moved aside only when the camera panel or the map needs the room
            float half = View(s, strip).x / 2f, bar = undoBar.sizeDelta.x / 2f;
            float min = -half + Edge * 2f + pad.rect.width * s.pad + bar;
            float max = half - bar - Edge - (learning ? 0f : Edge + (map.Collapsed ? TopViewMap.CollapsedWidth : s.map.x));
            float x = min <= max ? Mathf.Clamp(0f, min, max) : min;
            undoBar.anchoredPosition = new Vector2(x, undoBar.anchoredPosition.y);
        }

        lastCanvas = canvasRt.rect.size;
        lastPadHeight = pad.rect.height;
        lastCollapsed = map.Collapsed;
    }

    void Save()
    {
        PlayerPrefs.SetFloat(Key("Left"), wanted.left);
        PlayerPrefs.SetFloat(Key("Right"), wanted.right);
        PlayerPrefs.SetFloat(Key("Pad"), wanted.pad);
        PlayerPrefs.SetFloat(Key("MapW"), wanted.map.x);
        PlayerPrefs.SetFloat(Key("MapH"), wanted.map.y);
        PlayerPrefs.Save();
    }

    /// <summary>All panels back to their normal size.</summary>
    public void ResetSizes()
    {
        wanted = normal;
        Apply();
        Save();
    }

    void LateUpdate()
    {
        // The window was resized, or a panel was folded or unfolded
        if (canvasRt == null) return;
        if (meter != null && meter.preferredWidth > lastMeterWidth + 1f) { lastMeterWidth = meter.preferredWidth; Apply(); }
        if (canvasRt.rect.size != lastCanvas || pad.rect.height != lastPadHeight || map.Collapsed != lastCollapsed) Apply();
    }
}
