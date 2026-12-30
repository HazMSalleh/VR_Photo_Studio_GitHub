using UnityEngine;

// One model (person) standing in the studio. Added at runtime by StudioModelManager.
// Holds the pose controller, a click collider and a selection ring on the floor.
public class StudioModel : MonoBehaviour
{
    public string displayName = "Model";

    public PosePresetController Poses { get; private set; }
    public ModelAppearance Appearance => look != null ? look : (look = GetComponent<ModelAppearance>());
    ModelAppearance look;
    public Transform Head { get; private set; }

    StudioModelManager manager;
    LineRenderer ring;
    bool selected, helpersVisible = true;

    /// <summary>Degrees the model is turned. 0 = facing the camera, + = turned to camera left.</summary>
    public float Facing => Mathf.DeltaAngle(0f, transform.eulerAngles.y);

    public Vector3 FloorPoint
    {
        get
        {
            Vector3 p = transform.position;
            p.y = manager != null ? manager.floorY : 0f;
            return p;
        }
    }

    public void Init(StudioModelManager owner, string name)
    {
        manager = owner;
        displayName = name;
        gameObject.name = name;
        Poses = GetComponent<PosePresetController>();
        if (Poses != null) Poses.presetButtons = null; // the Model page colours the buttons

        var animator = GetComponent<Animator>();
        Head = animator != null ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

        // Collider so the model can be clicked in the viewfinder
        if (!TryGetComponent(out CapsuleCollider capsule)) capsule = gameObject.AddComponent<CapsuleCollider>();
        float scale = Mathf.Max(0.0001f, transform.lossyScale.y);
        float height = Head != null ? (Head.position.y - transform.position.y) + 0.2f : 1.8f;
        capsule.direction = 1;
        capsule.height = height / scale;
        capsule.radius = 0.28f / scale;
        capsule.center = new Vector3(0f, height / 2f / scale, 0f);

        BuildRing();
    }

    public void SetFacing(float degrees)
    {
        transform.rotation = Quaternion.Euler(0f, degrees, 0f);
    }

    public void SetFloorPosition(Vector3 world)
    {
        Vector3 p = transform.position;
        p.x = world.x;
        p.z = world.z;
        transform.position = p;
    }

    // ------------------------------------------------------------ selection ring
    void BuildRing()
    {
        var go = new GameObject("SelectionRing");
        go.transform.SetParent(transform, false);
        ring = go.AddComponent<LineRenderer>();
        ring.useWorldSpace = true;
        ring.loop = true;
        ring.widthMultiplier = 0.035f;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
        ring.positionCount = 48;
        if (manager.highlightMaterial != null)
        {
            ring.sharedMaterial = manager.highlightMaterial;
            if (Application.isPlaying) ring.material.SetColor("_BaseColor", manager.selectionColor);
        }
        ring.startColor = ring.endColor = manager.selectionColor;
        ring.enabled = false;
    }

    public void SetSelected(bool on)
    {
        selected = on;
        UpdateRing();
    }

    public void SetHelperVisible(bool visible)
    {
        helpersVisible = visible;
        UpdateRing();
    }

    void UpdateRing()
    {
        if (ring == null) return;
        ring.enabled = selected && helpersVisible && manager.ShowSelection;
    }

    void LateUpdate()
    {
        if (ring == null || !ring.enabled) return;
        // Drawn in world space so the ring stays flat and round however the model is turned
        Vector3 c = FloorPoint + Vector3.up * 0.03f;
        for (int i = 0; i < ring.positionCount; i++)
        {
            float a = i / (float)ring.positionCount * Mathf.PI * 2f;
            ring.SetPosition(i, c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.45f);
        }
    }

    public void RefreshRing() => UpdateRing();
}
