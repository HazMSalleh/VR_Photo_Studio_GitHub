using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// One icon on the top view map.
public class MapIcon : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IBeginDragHandler, IPointerEnterHandler, IPointerExitHandler
{
    public enum Shape { Circle, Square, Camera }

    TopViewMap map;
    Object target;
    Shape shape;
    Image body, arrow, ring, fovLeft, fovRight;
    TextMeshProUGUI label;
    Color baseColor;
    Vector3 grabOffset;
    bool hovered;
    public static bool Dragging { get; private set; }

    public void Init(TopViewMap owner, Object t, Shape s, Color color)
    {
        map = owner;
        target = t;
        shape = s;
        baseColor = color;
        var rt = (RectTransform)transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);

        if (s == Shape.Camera)
        {
            fovLeft = Line("FovL");
            fovRight = Line("FovR");
        }

        ring = UIKit.Box("Ring", rt, UITheme.Accent, false);
        ring.sprite = UITheme.Ring;
        ring.raycastTarget = false;
        UIKit.Stretch(ring.rectTransform, new Vector2(-7, -7), new Vector2(7, 7));

        body = UIKit.Box("Body", rt, color, false);
        body.sprite = s == Shape.Circle ? UITheme.Circle : s == Shape.Camera ? UITheme.Triangle : UITheme.Rounded;
        if (s == Shape.Square) body.type = Image.Type.Sliced;
        UIKit.Stretch(body.rectTransform);

        if (s != Shape.Camera)
        {
            arrow = UIKit.Box("Direction", rt, Color.white, false);
            arrow.sprite = UITheme.Triangle;
            arrow.raycastTarget = false;
        }

        label = UIKit.Label(rt, "", 12, UITheme.Text, TextAlignmentOptions.Top, false, "Name");
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Overflow;
        var lrt = label.rectTransform;
        lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0f);
        lrt.pivot = new Vector2(0.5f, 1f);
        lrt.sizeDelta = new Vector2(120, 16);
        lrt.anchoredPosition = new Vector2(0, -2);
    }

    Image Line(string n)
    {
        var img = UIKit.Box(n, transform, new Color(1f, 1f, 1f, 0.35f), false);
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0f);
        return img;
    }

    /// <summary>Faded when the object is outside the map and the icon only shows its direction.</summary>
    public void SetOffMap(bool off)
    {
        var c = body.color; c.a = off ? 0.55f : 1f; body.color = c;
    }

    public void SetSize(float px) => ((RectTransform)transform).sizeDelta = new Vector2(px, px);

    public void SetTint(Color c)
    {
        c.a = 1f;
        // Keep icons readable: lights never get darker than half brightness
        Color.RGBToHSV(c, out float h, out float s, out float v);
        body.color = shape == Shape.Square ? c : Color.HSVToRGB(h, Mathf.Min(s, 0.75f), Mathf.Max(v, 0.6f));
    }

    /// <summary>Position, facing direction (world), name and selection.</summary>
    public void Set(Vector2 pos, Vector3 worldDir, string name, bool selected, bool showArrow = true)
    {
        var rt = (RectTransform)transform;
        rt.anchoredPosition = pos;
        Vector2 d = new Vector2(-worldDir.x, -worldDir.z);
        float angle = d.sqrMagnitude > 1e-4f ? Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f : 0f;

        if (shape == Shape.Camera) body.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
        if (arrow != null)
        {
            arrow.gameObject.SetActive(showArrow);
            float r = rt.sizeDelta.x / 2f + 5f;
            var art = arrow.rectTransform;
            art.anchorMin = art.anchorMax = art.pivot = new Vector2(0.5f, 0.5f);
            art.sizeDelta = new Vector2(10, 9);
            art.localRotation = Quaternion.Euler(0, 0, angle);
            art.anchoredPosition = Quaternion.Euler(0, 0, angle) * Vector2.up * r;
        }
        ring.enabled = selected;
        label.text = name;
        // Names only for the selected or hovered icon, so close icons do not cover each other
        label.enabled = shape != Shape.Camera && (selected || hovered);
        if (selected) transform.SetAsLastSibling();
    }

    public void SetFov(float horizontalFovDeg, float lengthPx)
    {
        if (fovLeft == null) return;
        float baseAngle = body.rectTransform.localEulerAngles.z;
        foreach (var (img, sign) in new[] { (fovLeft, 1f), (fovRight, -1f) })
        {
            img.rectTransform.sizeDelta = new Vector2(1.5f, lengthPx);
            img.rectTransform.anchoredPosition = Vector2.zero;
            img.rectTransform.localRotation = Quaternion.Euler(0, 0, baseAngle + sign * horizontalFovDeg / 2f);
        }
    }

    public void OnPointerDown(PointerEventData e)
    {
        map.OnIconPressed(target);
        Dragging = true;
        Vector3 objWorld = WorldOfTarget();
        grabOffset = map.ScreenToWorld(e.position, e.pressEventCamera, out var w) ? objWorld - w : Vector3.zero;
        grabOffset.y = 0f;
    }

    public void OnBeginDrag(PointerEventData e) { }
    public void OnPointerUp(PointerEventData e) => Dragging = false;
    public void OnPointerEnter(PointerEventData e) { hovered = true; transform.SetAsLastSibling(); }
    public void OnPointerExit(PointerEventData e) => hovered = false;
    void OnDisable() { if (hovered) hovered = false; }

    public void OnDrag(PointerEventData e)
    {
        if (map.ScreenToWorld(e.position, e.pressEventCamera, out var w)) map.OnIconDragged(target, w + grabOffset);
    }

    Vector3 WorldOfTarget() => target is Component c ? c.transform.position : Vector3.zero;
}
