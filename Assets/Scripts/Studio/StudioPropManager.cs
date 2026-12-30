using System;
using System.Collections.Generic;
using UnityEngine;

// Studio accessories: add / remove / select, drag on the floor (while the Studio tab is open),
// turn and recolour.
[DefaultExecutionOrder(110)]
public class StudioPropManager : MonoBehaviour
{
    public static StudioPropManager Instance { get; private set; }

    public int maxProps = 10;
    public Vector2 floorHalfSize = new Vector2(5.5f, 5.5f);
    public Material highlightMaterial;
    public Color selectionColor = new Color(1f, 0.75f, 0.3f);

    public readonly List<StudioProp> Props = new List<StudioProp>();
    public StudioProp Selected { get; private set; }
    public bool Editing { get; private set; }
    public event Action Changed;

    readonly int[] counters = new int[StudioProp.KindNames.Length];
    StudioProp dragging;
    Vector3 dragOffset;

    void Awake()
    {
        Instance = this;
        if (highlightMaterial == null && StudioLightManager.Instance != null) highlightMaterial = StudioLightManager.Instance.highlightMaterial;
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public StudioProp Add(StudioProp.Kind kind) => Add(kind, FreeSpot(), 0f, StudioProp.DefaultColors[(int)kind], null);

    public StudioProp Add(StudioProp.Kind kind, Vector3 pos, float yaw, Color color, string displayName)
    {
        if (Props.Count >= maxProps) return null;
        if (highlightMaterial == null && StudioLightManager.Instance != null) highlightMaterial = StudioLightManager.Instance.highlightMaterial;
        var go = new GameObject(displayName ?? StudioProp.KindNames[(int)kind]);
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(pos.x, 0f, pos.z);
        var p = go.AddComponent<StudioProp>();
        p.kind = kind;
        p.color = color;
        p.yaw = yaw;
        p.displayName = displayName ?? $"{StudioProp.KindNames[(int)kind]} {++counters[(int)kind]}";
        go.name = p.displayName;
        p.Init(this);
        Props.Add(p);
        Select(p);
        return p;
    }

    Vector3 FreeSpot()
    {
        // Beside the models, a little behind them
        var models = StudioModelManager.Instance;
        Vector3 c = models != null && models.Count > 0 ? models.GroupFloorCenter : Vector3.zero;
        float[] xs = { 1.2f, -1.2f, 0f, 2.2f, -2.2f, 1.2f, -1.2f, 3f, -3f, 0f };
        float[] zs = { -0.6f, -0.6f, -1.2f, -0.6f, -0.6f, 0.6f, 0.6f, 0f, 0f, 1.2f };
        for (int i = 0; i < xs.Length; i++)
        {
            Vector3 p = c + new Vector3(xs[i], 0f, zs[i]);
            bool free = true;
            foreach (var other in Props)
                if ((other.FloorPoint - p).sqrMagnitude < 0.6f * 0.6f) { free = false; break; }
            if (free && Mathf.Abs(p.x) <= floorHalfSize.x && Mathf.Abs(p.z) <= floorHalfSize.y) return p;
        }
        return c + new Vector3(1.5f, 0f, 0f);
    }

    public void Remove(StudioProp p)
    {
        if (p == null) return;
        Props.Remove(p);
        if (Selected == p) Selected = null;
        Destroy(p.gameObject);
        if (Props.Count > 0) Select(Props[Props.Count - 1]); else NotifyChanged();
    }

    public void RemoveSelected() => Remove(Selected);

    public void Clear()
    {
        foreach (var p in Props) if (p != null) Destroy(p.gameObject);
        Props.Clear();
        Selected = null;
        NotifyChanged();
    }

    public void Select(StudioProp p)
    {
        if (Selected != null) Selected.SetSelected(false);
        Selected = p;
        if (Selected != null) Selected.SetSelected(true);
        NotifyChanged();
    }

    public void NotifyChanged() => Changed?.Invoke();

    public void SetEditing(bool on)
    {
        Editing = on;
        if (!on) dragging = null;
        foreach (var p in Props) p.RefreshRing();
    }

    public void SetHelpersVisible(bool visible)
    {
        foreach (var p in Props) p.SetHelperVisible(visible);
    }

    // ------------------------------------------------------------ picking & dragging
    public bool Pick(Ray ray, out StudioProp prop)
    {
        prop = null;
        Physics.SyncTransforms();
        var hits = Physics.RaycastAll(ray, 100f);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            prop = h.collider.GetComponentInParent<StudioProp>();
            return prop != null;
        }
        return false;
    }

    public bool BeginDrag(Ray ray)
    {
        if (!Editing || !Pick(ray, out var p)) return false;
        BeginDrag(p, ray);
        return true;
    }

    public void BeginDrag(StudioProp p, Ray ray)
    {
        Select(p);
        dragging = p;
        dragOffset = FloorHit(ray, out var hit) ? p.transform.position - hit : Vector3.zero;
        dragOffset.y = 0f;
    }

    public void Drag(Ray ray)
    {
        if (dragging == null || !FloorHit(ray, out var hit)) return;
        MoveTo(dragging, hit + dragOffset);
    }

    public void MoveTo(StudioProp p, Vector3 world)
    {
        world.x = Mathf.Clamp(world.x, -floorHalfSize.x, floorHalfSize.x);
        world.z = Mathf.Clamp(world.z, -floorHalfSize.y, floorHalfSize.y);
        p.SetFloorPosition(world);
        NotifyChanged();
    }

    public void EndDrag() => dragging = null;
    public bool IsDragging => dragging != null;

    static bool FloorHit(Ray ray, out Vector3 point)
    {
        var plane = new Plane(Vector3.up, Vector3.zero);
        if (plane.Raycast(ray, out float t) && t < 200f) { point = ray.GetPoint(t); return true; }
        point = Vector3.zero;
        return false;
    }
}
