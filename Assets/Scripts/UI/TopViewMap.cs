using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Small top-down (orthographic) map over the viewfinder. Every light, reflector, model, prop and
// the camera is an icon: click an icon to select it, drag it to move it on the floor.
// The camera is at the bottom of the map, the backdrop at the top, left/right as in the viewfinder.
public class TopViewMap : MonoBehaviour
{
    public Vector2 panelSize = new Vector2(400f, 224f);
    public const float HeaderHeight = 30f, CollapsedWidth = 150f;
    public float margin = 0.8f;

    WorkspaceExtrasUI owner;
    RectTransform map, content, header;
    Image backdropBar, floorRect;
    TextMeshProUGUI collapseLabel;
    bool collapsed;
    readonly Dictionary<Object, MapIcon> icons = new Dictionary<Object, MapIcon>();
    readonly List<Image> gridLines = new List<Image>();
    Rect worldBounds;   // x = -world x, y = -world z
    Vector2 viewCentre;
    float scale;        // map pixels per metre

    static readonly Color LightColor = UITheme.Hex(0xFFC857), ReflectorColor = UITheme.Hex(0xC9D1D9),
                          ModelColor = UITheme.Hex(0x5AB0FF), CameraColor = Color.white, PropColor = UITheme.Hex(0xB98A56);

    public void Build(WorkspaceExtrasUI extras)
    {
        owner = extras;
        var rt = (RectTransform)transform;
        bool saved = TryGetComponent(out Image bg); // already in the scene: keep its layout
        if (!saved)
        {
            // WorkspaceLayout moves it onto the viewfinder in Free Sandbox
            UIKit.Place(rt, new Vector2(0.5f, 1f), new Vector2(0, -6), panelSize);
            rt.pivot = new Vector2(0.5f, 1f);
            bg = gameObject.AddComponent<Image>();
            bg.sprite = UITheme.Rounded; bg.type = Image.Type.Sliced;
            bg.color = new Color(UITheme.Panel.r, UITheme.Panel.g, UITheme.Panel.b, 0.92f);
        }
        else panelSize = rt.sizeDelta;

        header = UIKit.Rect("Header", rt);
        if (!saved)
        {
            header.anchorMin = new Vector2(0, 1); header.anchorMax = new Vector2(1, 1); header.pivot = new Vector2(0.5f, 1);
            header.sizeDelta = new Vector2(0, HeaderHeight); header.anchoredPosition = Vector2.zero;
        }
        var title = UIKit.Label(header, "TOP VIEW", 14, UITheme.TextDim, TextAlignmentOptions.MidlineLeft, true, "Txt_MapTitle");
        title.characterSpacing = 6;
        UIKit.Stretch(title.rectTransform, new Vector2(12, 0), new Vector2(-40, 0));
        var collapse = UIKit.Button(header, "–", ToggleCollapse, UITheme.ButtonStyle.Ghost, 26, 26, "Btn_MapCollapse", 18);
        var crt = (RectTransform)collapse.transform;
        UIKit.Place(crt, new Vector2(1, 0.5f), new Vector2(-6, 0), new Vector2(28, 26));
        if (!saved) crt.pivot = new Vector2(1, 0.5f);
        collapseLabel = collapse.GetComponentInChildren<TextMeshProUGUI>();

        map = UIKit.Rect("Map", rt);
        UIKit.Stretch(map, new Vector2(8, 8), new Vector2(-8, -HeaderHeight - 2));
        SceneUI.Need<RectMask2D>(map.gameObject);
        if (!saved) map.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.055f, 0.06f, 0.9f);

        content = UIKit.Rect("Content", map);
        UIKit.Stretch(content);
        // Icons follow the lights and models, so they are always drawn fresh
        for (int i = content.childCount - 1; i >= 0; i--)
            if (content.GetChild(i).name.StartsWith("Icon_")) DestroyImmediate(content.GetChild(i).gameObject);

        floorRect = UIKit.Box("Floor", content, new Color(0.2f, 0.21f, 0.23f, 1f), false);
        floorRect.raycastTarget = false;
        for (int i = 0; i < 30; i++)
        {
            var line = UIKit.Box("Grid", content, new Color(1f, 1f, 1f, 0.05f), false);
            line.raycastTarget = false;
            gridLines.Add(line);
        }
        backdropBar = UIKit.Box("Backdrop", content, Color.grey, false);
        backdropBar.raycastTarget = false;

        var hint = UIKit.Label(header, "click · drag", 12, UITheme.TextDim, TextAlignmentOptions.MidlineRight, false, "Txt_MapHint");
        UIKit.Stretch(hint.rectTransform, new Vector2(120, 0), new Vector2(-40, 0));
    }

    void ToggleCollapse()
    {
        collapsed = !collapsed;
        map.gameObject.SetActive(!collapsed);
        SetSize(panelSize);
        collapseLabel.text = collapsed ? "+" : "–";
    }

    public bool Collapsed => collapsed;

    /// <summary>Size of the open map (folded, only the title bar shows).</summary>
    public void SetSize(Vector2 size)
    {
        panelSize = size;
        ((RectTransform)transform).sizeDelta = collapsed ? new Vector2(CollapsedWidth, HeaderHeight) : panelSize;
    }

    // ------------------------------------------------------------ world <-> map
    public Vector2 ToMap(Vector3 world)
    {
        Vector2 p = new Vector2(-world.x, -world.z);
        return (p - worldBounds.center) * scale;
    }

    public Vector3 ToWorld(Vector2 mapLocal)
    {
        Vector2 p = mapLocal / scale + worldBounds.center;
        return new Vector3(-p.x, 0f, -p.y);
    }

    public bool ScreenToWorld(Vector2 screen, Camera eventCamera, out Vector3 world)
    {
        world = default;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(content, screen, eventCamera, out var local)) return false;
        world = ToWorld(local);
        return true;
    }

    void UpdateBounds()
    {
        // While an icon is held the map must not move under the cursor
        if (MapIcon.Dragging && Input.GetMouseButton(0) && scale > 0f) return;
        var room = StudioRoom.Instance;
        float half = room != null ? room.HalfFloor : 4f;
        // Fit the map to what is in the studio (backdrop, lights, models, props, camera)
        // instead of the whole floor, so the icons are bigger and easier to grab.
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        void Add(Vector3 w) { var q = new Vector2(-w.x, -w.z); min = Vector2.Min(min, q); max = Vector2.Max(max, q); }
        Add(Vector3.zero);
        if (room != null) { Add(new Vector3(-2.5f, 0, room.WallZ)); Add(new Vector3(2.5f, 0, room.WallZ)); }
        if (StudioLightManager.Instance != null) foreach (var l in StudioLightManager.Instance.Lights) if (l != null) Add(l.transform.position);
        if (StudioModelManager.Instance != null) foreach (var m in StudioModelManager.Instance.Models) if (m != null) Add(m.transform.position);
        if (StudioPropManager.Instance != null) foreach (var p in StudioPropManager.Instance.Props) if (p != null) Add(p.transform.position);
        // The camera is left out: it usually stands far in front and would make everything tiny.
        // When it is outside the map its icon waits at the edge.
        min -= Vector2.one * margin; max += Vector2.one * margin;
        // Never smaller than 6 m across, never bigger than the floor plus the camera
        Vector2 centre = (min + max) / 2f, ext = Vector2.Max((max - min) / 2f, Vector2.one * 3f);
        var r = map.rect;
        float target = Mathf.Min(r.width / (ext.x * 2f), r.height / (ext.y * 2f));
        target = Mathf.Max(target, Mathf.Min(r.width, r.height) / (half * 2f + 8f));
        // Ease towards the new framing so the map does not jump
        if (scale <= 0f) { scale = target; viewCentre = centre; }
        else
        {
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f);
            scale = Mathf.Lerp(scale, target, k);
            viewCentre = Vector2.Lerp(viewCentre, centre, k);
        }
        Vector2 size2 = new Vector2(r.width, r.height) / scale;
        worldBounds = new Rect(viewCentre - size2 / 2f, size2);
    }

    // ------------------------------------------------------------ drawing
    void LateUpdate()
    {
        if (map == null || collapsed) return;
        UpdateBounds();
        DrawRoom();

        var seen = new HashSet<Object>();
        var lights = StudioLightManager.Instance;
        if (lights != null)
            foreach (var l in lights.Lights)
            {
                if (l == null) continue;
                seen.Add(l);
                bool refl = l.kind == StudioLight.Kind.Reflector;
                var icon = Icon(l, refl ? MapIcon.Shape.Square : MapIcon.Shape.Circle, refl ? ReflectorColor : LightColor, refl ? 18 : 22);
                Vector3 dir = l.Head != null ? l.Head.forward : l.transform.forward;
                icon.Set(ToMap(l.transform.position), dir, l.displayName, l == lights.Selected);
                if (!refl) icon.SetTint(l.EmittedColor);
            }

        var models = StudioModelManager.Instance;
        if (models != null)
            foreach (var m in models.Models)
            {
                if (m == null) continue;
                seen.Add(m);
                var icon = Icon(m, MapIcon.Shape.Circle, ModelColor, 26);
                icon.Set(ToMap(m.transform.position), m.transform.forward, m.displayName, m == models.Selected);
            }

        var props = StudioPropManager.Instance;
        if (props != null)
            foreach (var p in props.Props)
            {
                if (p == null) continue;
                seen.Add(p);
                var icon = Icon(p, MapIcon.Shape.Square, PropColor, Mathf.Clamp(p.Radius * 2f * scale, 14, 40));
                icon.Set(ToMap(p.transform.position), p.transform.forward, p.displayName, p == props.Selected, false);
                icon.SetTint(p.color);
            }

        var cam = owner != null ? owner.Cam : null;
        if (cam != null)
        {
            seen.Add(cam);
            var icon = Icon(cam, MapIcon.Shape.Camera, CameraColor, 24);
            float fov = cam.targetCamera != null ? cam.targetCamera.fieldOfView * cam.targetCamera.aspect : 40f;
            Vector2 cp = ToMap(cam.transform.position);
            Vector2 lim = content.rect.size / 2f - new Vector2(14f, 14f);
            Vector2 clamped = new Vector2(Mathf.Clamp(cp.x, -lim.x, lim.x), Mathf.Clamp(cp.y, -lim.y, lim.y));
            icon.Set(clamped, cam.transform.forward, "Camera", false);
            icon.SetOffMap(clamped != cp);
            icon.SetFov(fov, 2.5f * scale);
        }

        // Remove icons of deleted objects
        var stale = new List<Object>();
        foreach (var kv in icons) if (kv.Key == null || !seen.Contains(kv.Key)) stale.Add(kv.Key);
        foreach (var k in stale) { if (icons[k] != null) Destroy(icons[k].gameObject); icons.Remove(k); }
    }

    void DrawRoom()
    {
        var room = StudioRoom.Instance;
        float half = room != null ? room.HalfFloor : 4f;
        Vector2 a = ToMap(new Vector3(half, 0, half)), b = ToMap(new Vector3(-half, 0, -half));
        SetRect(floorRect.rectTransform, Vector2.Min(a, b), Vector2.Max(a, b));

        // 1 m grid
        int n = 0;
        for (int i = -(int)half + 1; i < half && n < gridLines.Count - 1; i++)
        {
            Vector2 p0 = ToMap(new Vector3(i, 0, half)), p1 = ToMap(new Vector3(i, 0, -half));
            SetRect(gridLines[n++].rectTransform, new Vector2(p0.x - 0.5f, Mathf.Min(p0.y, p1.y)), new Vector2(p0.x + 0.5f, Mathf.Max(p0.y, p1.y)));
            if (n >= gridLines.Count) break;
            Vector2 q0 = ToMap(new Vector3(half, 0, i)), q1 = ToMap(new Vector3(-half, 0, i));
            SetRect(gridLines[n++].rectTransform, new Vector2(Mathf.Min(q0.x, q1.x), q0.y - 0.5f), new Vector2(Mathf.Max(q0.x, q1.x), q0.y + 0.5f));
        }
        for (int i = n; i < gridLines.Count; i++) gridLines[i].enabled = false;
        for (int i = 0; i < n; i++) gridLines[i].enabled = true;

        if (room != null)
        {
            Vector2 w0 = ToMap(new Vector3(room.backdropWidth / 2f, 0, room.WallZ)), w1 = ToMap(new Vector3(-room.backdropWidth / 2f, 0, room.WallZ));
            SetRect(backdropBar.rectTransform, new Vector2(Mathf.Min(w0.x, w1.x), w0.y), new Vector2(Mathf.Max(w0.x, w1.x), w0.y + 6f));
            var c = room.backdropColor; c.a = 1f;
            backdropBar.color = c;
        }
    }

    static void SetRect(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = (min + max) / 2f;
        rt.sizeDelta = max - min;
    }

    MapIcon Icon(Object target, MapIcon.Shape shape, Color color, float px)
    {
        if (!icons.TryGetValue(target, out var icon) || icon == null)
        {
            var rt = UIKit.Rect("Icon_" + target.name, content);
            icon = rt.gameObject.AddComponent<MapIcon>();
            icon.Init(this, target, shape, color);
            icons[target] = icon;
        }
        icon.SetSize(px);
        return icon;
    }

    // ------------------------------------------------------------ interaction (called by icons)
    public void OnIconPressed(Object target)
    {
        if (target is StudioLight l) { StudioLightManager.Instance?.Select(l); owner?.ShowTab("Tab_Lights"); }
        else if (target is StudioModel m) { StudioModelManager.Instance?.Select(m); owner?.ShowTab("Tab_Model"); }
        else if (target is StudioProp p) { owner?.ShowTab("Tab_Studio"); StudioPropManager.Instance?.Select(p); }
        else if (target is CameraParameterController) owner?.ShowTab("Tab_Camera");
    }

    public void OnIconDragged(Object target, Vector3 world)
    {
        if (target is StudioLight l) StudioLightManager.Instance?.MoveTo(l, world);
        else if (target is StudioModel m) StudioModelManager.Instance?.MoveTo(m, world);
        else if (target is StudioProp p) StudioPropManager.Instance?.MoveTo(p, world);
        else if (target is CameraParameterController cam)
        {
            var pos = cam.transform.position;
            float half = StudioRoom.Instance != null ? StudioRoom.Instance.HalfFloor + 4f : 10f;
            pos.x = Mathf.Clamp(world.x, -half, half);
            pos.z = Mathf.Clamp(world.z, (StudioRoom.Instance != null ? StudioRoom.Instance.WallZ + 0.5f : -half), half);
            cam.SetView(pos, cam.transform.rotation);
        }
    }
}
