using System;
using System.Collections.Generic;
using UnityEngine;

// Owns every model in the studio: add / remove / select, move by dragging in the
// viewfinder, turn, and pose. Extra models are copies of the scene's model.
public class StudioModelManager : MonoBehaviour
{
    public static StudioModelManager Instance { get; private set; }

    [Tooltip("The model already placed in the scene. It becomes Model 1 and is the template for extra models.")]
    public GameObject sourceModel;
    public int maxModels = 3;

    [Header("Floor")]
    public float floorY = 0f;
    [Tooltip("Models can be moved within this half size around the world origin.")]
    public Vector2 floorHalfSize = new Vector2(3.2f, 3.0f);
    [Tooltip("Models stay in front of this Z (the backdrop). Set by StudioRoom.")]
    public float backLimitZ = -100f;
    [Tooltip("Closest two models may stand (centre to centre) when a new one is added.")]
    public float spacing = 0.9f;

    [Header("Selection")]
    public Material highlightMaterial;
    public Color selectionColor = new Color(0.35f, 0.8f, 1f);

    public readonly List<StudioModel> Models = new List<StudioModel>();
    public StudioModel Selected { get; private set; }
    public int Count => Models.Count;

    /// <summary>True while the Model page is open: models can be dragged and the selection ring shows.</summary>
    public bool Editing { get; private set; }
    public bool ShowSelection => Editing;

    /// <summary>Raised when models are added/removed, selected, moved, turned or posed.</summary>
    public event Action Changed;

    GameObject template;
    int counter;
    StudioModel dragging;
    Vector3 dragOffset;
    readonly Dictionary<StudioModel, Vector3> homes = new Dictionary<StudioModel, Vector3>();

    void Awake()
    {
        Instance = this;
        if (sourceModel == null) return;

        // The scene shows the starting pose; everything is measured from the rest pose
        if (sourceModel.TryGetComponent(out PosePresetController poses)) poses.RestoreRestPose();

        // Copy the model before it is posed so new models start from the same rest pose
        template = Instantiate(sourceModel, sourceModel.transform.parent);
        template.SetActive(false);
        template.name = sourceModel.name + " (Template)";

        Register(sourceModel);
        Select(Models[0]);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    StudioModel Register(GameObject go)
    {
        var m = go.GetComponent<StudioModel>();
        if (m == null) m = go.AddComponent<StudioModel>();
        m.Init(this, "Model " + (++counter));
        var look = go.GetComponent<ModelAppearance>() ?? go.AddComponent<ModelAppearance>();
        look.Init();
        if (counter > 1) look.UseVariant(counter - 1); // extra models are dressed differently
        Models.Add(m);
        homes[m] = go.transform.position;
        return m;
    }

    // ------------------------------------------------------------ add / remove / select
    public StudioModel AddModel()
    {
        if (template == null || Count >= maxModels) return null;

        Vector3 pos = FreeSpot();
        var go = Instantiate(template, template.transform.parent);
        go.transform.SetPositionAndRotation(pos, Quaternion.identity);
        go.SetActive(true);

        var m = Register(go);
        Select(m);
        return m;
    }

    Vector3 FreeSpot()
    {
        // Line up beside Model 1's starting spot: one step left, one step right, then further out
        Vector3 basePos = Models.Count > 0 && homes.TryGetValue(Models[0], out var home) ? home : Vector3.zero;
        float[] xs = { 1f, -1f, 2f, -2f, 0f, 1f, -1f, 3f, -3f };
        float[] zs = { 0f, 0f, 0f, 0f, -1f, -1f, -1f, 0f, 0f };
        for (int i = 0; i < xs.Length; i++)
        {
            Vector3 p = basePos + new Vector3(xs[i], 0f, zs[i]) * spacing;
            if (!InsideFloor(p)) continue;
            bool free = true;
            foreach (var m in Models)
            {
                Vector3 d = m.transform.position - p; d.y = 0f;
                if (d.magnitude < spacing * 0.8f) { free = false; break; }
            }
            if (free) return p;
        }
        return basePos + new Vector3(spacing, 0f, 0f);
    }

    bool InsideFloor(Vector3 p) => Mathf.Abs(p.x) <= floorHalfSize.x && Mathf.Abs(p.z) <= floorHalfSize.y;

    public void Remove(StudioModel m)
    {
        // The studio always keeps at least one model
        if (m == null || Count <= 1) return;
        Models.Remove(m);
        homes.Remove(m);
        if (Selected == m) Selected = null;
        if (Application.isPlaying) Destroy(m.gameObject); else DestroyImmediate(m.gameObject);
        if (Selected == null) Select(Models[Models.Count - 1]);
        else NotifyChanged();
    }

    public void RemoveSelected() => Remove(Selected);

    public void Select(StudioModel m)
    {
        if (Selected != null) Selected.SetSelected(false);
        Selected = m;
        if (Selected != null) Selected.SetSelected(true);
        NotifyChanged();
    }

    public void NotifyChanged() => Changed?.Invoke();

    // ------------------------------------------------------------ edit the selected model
    public void SetPose(int preset)
    {
        if (Selected == null || Selected.Poses == null) return;
        Selected.Poses.SetPreset(preset);
        NotifyChanged();
    }

    public void SetFacing(float degrees)
    {
        if (Selected == null) return;
        Selected.SetFacing(degrees);
        NotifyChanged();
    }

    /// <summary>Back to where this model first stood, facing the camera.</summary>
    public void ResetSelected()
    {
        if (Selected == null) return;
        if (homes.TryGetValue(Selected, out var home)) Selected.SetFloorPosition(home);
        Selected.SetFacing(0f);
        NotifyChanged();
    }

    public void SetEditing(bool editing)
    {
        Editing = editing;
        if (!editing) dragging = null;
        foreach (var m in Models) m.RefreshRing();
    }

    // ------------------------------------------------------------ group (used by the lights)
    /// <summary>Floor point in the middle of all models.</summary>
    public Vector3 GroupFloorCenter
    {
        get
        {
            Vector3 sum = Vector3.zero;
            foreach (var m in Models) sum += m.transform.position;
            Vector3 c = Count > 0 ? sum / Count : Vector3.zero;
            c.y = floorY;
            return c;
        }
    }

    /// <summary>Average head position of all models (where auto-aimed lights point).</summary>
    public bool TryGroupHead(out Vector3 head)
    {
        Vector3 sum = Vector3.zero;
        int n = 0;
        foreach (var m in Models)
        {
            if (m.Head == null) continue;
            sum += m.Head.position;
            n++;
        }
        head = n > 0 ? sum / n : Vector3.zero;
        return n > 0;
    }

    // ------------------------------------------------------------ picking & dragging
    public bool Pick(Ray ray, out StudioModel model)
    {
        model = null;
        Physics.SyncTransforms();
        var hits = Physics.RaycastAll(ray, 100f);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var h in hits)
        {
            model = h.collider.GetComponentInParent<StudioModel>();
            return model != null; // only the nearest object counts
        }
        return false;
    }

    /// <summary>Starts moving a model if the ray hits one. Only while the Model page is open.</summary>
    public bool BeginDrag(Ray ray)
    {
        if (!Editing || !Pick(ray, out var m)) return false;
        Select(m);
        dragging = m;
        dragOffset = FloorHit(ray, out var p) ? m.transform.position - p : Vector3.zero;
        dragOffset.y = 0f;
        return true;
    }

    public void Drag(Ray ray)
    {
        if (dragging == null || !FloorHit(ray, out var p)) return;
        Vector3 target = p + dragOffset;
        target.x = Mathf.Clamp(target.x, -floorHalfSize.x, floorHalfSize.x);
        target.z = Mathf.Clamp(target.z, Mathf.Max(-floorHalfSize.y, backLimitZ), floorHalfSize.y);
        dragging.SetFloorPosition(target);
        NotifyChanged();
    }

    /// <summary>Move a model to a floor point (used by the top view map).</summary>
    public void MoveTo(StudioModel m, Vector3 world)
    {
        if (m == null) return;
        world.x = Mathf.Clamp(world.x, -floorHalfSize.x, floorHalfSize.x);
        world.z = Mathf.Clamp(world.z, Mathf.Max(-floorHalfSize.y, backLimitZ), floorHalfSize.y);
        m.SetFloorPosition(world);
        NotifyChanged();
    }

    public void BeginDrag(StudioModel m, Ray ray)
    {
        Select(m);
        dragging = m;
        dragOffset = FloorHit(ray, out var p) ? m.transform.position - p : Vector3.zero;
        dragOffset.y = 0f;
    }

    public void Rename(StudioModel m, string newName)
    {
        if (m == null || string.IsNullOrWhiteSpace(newName)) return;
        m.displayName = newName.Trim();
        m.gameObject.name = m.displayName;
        NotifyChanged();
    }

    /// <summary>Starting spot of a model (used by reset).</summary>
    public Vector3 HomeOf(StudioModel m) => m != null && homes.TryGetValue(m, out var h) ? h : Vector3.zero;

    public void EndDrag() => dragging = null;
    public bool IsDragging => dragging != null;

    bool FloorHit(Ray ray, out Vector3 point)
    {
        var plane = new Plane(Vector3.up, new Vector3(0f, floorY, 0f));
        if (plane.Raycast(ray, out float t) && t < 200f)
        {
            point = ray.GetPoint(t);
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    /// <summary>Hide the selection ring while a photo is captured.</summary>
    public void SetHelpersVisible(bool visible)
    {
        foreach (var m in Models) m.SetHelperVisible(visible);
    }
}
