using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Poses a humanoid model from a list of predefined poses (Humanoid muscle values).
// Muscle values work on any humanoid rig, so the presets are not tied to how each
// bone's local axes are oriented. Switching preset blends smoothly to the new pose.
[RequireComponent(typeof(Animator))]
public class PosePresetController : MonoBehaviour
{
    [Tooltip("Index of the pose applied when the scene starts.")]
    public int startPreset = 0;

    [Tooltip("Seconds to blend from one pose to the next.")]
    public float blendTime = 0.35f;

    [Header("UI (optional)")]
    [Tooltip("One button per preset, in the same order as PosePresets.All. The selected one is highlighted.")]
    public Button[] presetButtons;
    public Color normalColor = new Color(0.22f, 0.24f, 0.28f, 1f);
    public Color selectedColor = new Color(0.20f, 0.55f, 0.35f, 1f);

    public int CurrentPreset { get; private set; } = -1;

    private HumanPoseHandler handler;
    private HumanPose pose;
    private float[] fromMuscles;
    private float[] toMuscles;
    private float[] restMuscles;
    private float blend = 1f;
    private Vector3 bodyPosition;
    private Quaternion bodyRotation;

    // SetHumanPose also moves the root and hips, so their scene placement is restored after it
    private Transform hips;
    private Vector3 hipsPos;
    private Quaternion hipsRot;

    static Dictionary<string, int> muscleIndex;

    // The scene shows the model in its starting pose. The poses are worked out from the rest pose,
    // so the bones of the rest pose are saved here and put back when the scene starts.
    [SerializeField, HideInInspector] Transform[] restBones;
    [SerializeField, HideInInspector] Vector3[] restPositions;
    [SerializeField, HideInInspector] Quaternion[] restRotations;

    public void SaveRestPose()
    {
        if (restBones != null && restBones.Length > 0) { RestoreRestPose(); return; }
        var bones = new List<Transform>();
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t != transform) bones.Add(t);
        restBones = bones.ToArray();
        restPositions = new Vector3[restBones.Length];
        restRotations = new Quaternion[restBones.Length];
        for (int i = 0; i < restBones.Length; i++) restBones[i].GetLocalPositionAndRotation(out restPositions[i], out restRotations[i]);
    }

    public void RestoreRestPose()
    {
        if (restBones == null) return;
        for (int i = 0; i < restBones.Length; i++)
            if (restBones[i] != null) restBones[i].SetLocalPositionAndRotation(restPositions[i], restRotations[i]);
    }

    void Awake()
    {
        RestoreRestPose();
        var animator = GetComponent<Animator>();
        if (animator.avatar == null || !animator.avatar.isHuman)
        {
            Debug.LogError("PosePresetController needs a humanoid Avatar on the Animator.");
            enabled = false;
            return;
        }

        if (muscleIndex == null)
        {
            muscleIndex = new Dictionary<string, int>();
            for (int i = 0; i < HumanTrait.MuscleCount; i++) muscleIndex[HumanTrait.MuscleName[i]] = i;
        }

        hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        hipsPos = hips.localPosition;
        hipsRot = hips.localRotation;

        handler = new HumanPoseHandler(animator.avatar, transform);
        handler.GetHumanPose(ref pose);

        bodyPosition = pose.bodyPosition;
        bodyRotation = pose.bodyRotation;
        restMuscles = (float[])pose.muscles.Clone();
        fromMuscles = (float[])restMuscles.Clone();
        toMuscles = (float[])restMuscles.Clone();
    }

    void Start()
    {
        SetPreset(startPreset, instant: true);
    }

    void OnDestroy()
    {
        handler?.Dispose();
    }

    // UI button hook
    public void SetPreset(int index) => SetPreset(index, instant: false);

    public void SetPreset(int index, bool instant)
    {
        if (handler == null || index < 0 || index >= PosePresets.All.Length) return;

        CurrentPreset = index;
        fromMuscles = CurrentMuscles();
        toMuscles = BuildMuscles(PosePresets.All[index]);
        blend = instant ? 1f : 0f;
        ApplyPose(instant ? toMuscles : fromMuscles);
        RefreshButtons();
    }

    float[] BuildMuscles(PosePresets.Preset preset)
    {
        var m = (float[])restMuscles.Clone();

        // Shared baseline for a natural standing pose, then the preset's own values
        foreach (var kv in PosePresets.Baseline) Set(m, kv.Key, kv.Value);
        foreach (var kv in preset.muscles) Set(m, kv.Key, kv.Value);
        return m;
    }

    static void Set(float[] m, string name, float value)
    {
        if (muscleIndex.TryGetValue(name, out int i)) m[i] = value;
        else Debug.LogWarning($"Unknown muscle '{name}' in pose preset.");
    }

    float[] CurrentMuscles()
    {
        if (blend >= 1f) return (float[])toMuscles.Clone();
        var m = new float[toMuscles.Length];
        float t = Smooth(blend);
        for (int i = 0; i < m.Length; i++) m[i] = Mathf.Lerp(fromMuscles[i], toMuscles[i], t);
        return m;
    }

    void LateUpdate()
    {
        if (blend >= 1f) return;
        blend = blendTime <= 0f ? 1f : Mathf.Min(1f, blend + Time.deltaTime / blendTime);
        ApplyPose(CurrentMuscles());
    }

    void ApplyPose(float[] muscles)
    {
        // Keep wherever the model currently stands in the scene
        Vector3 rootPos = transform.localPosition;
        Quaternion rootRot = transform.localRotation;

        pose.bodyPosition = bodyPosition;
        pose.bodyRotation = bodyRotation;
        pose.muscles = muscles;
        handler.SetHumanPose(ref pose);

        transform.localPosition = rootPos;
        transform.localRotation = rootRot;
        hips.localPosition = hipsPos;
        hips.localRotation = hipsRot;
    }

    static float Smooth(float t) => t * t * (3f - 2f * t);

    void RefreshButtons()
    {
        if (presetButtons == null) return;
        for (int i = 0; i < presetButtons.Length; i++)
        {
            if (presetButtons[i] == null) continue;
            var img = presetButtons[i].targetGraphic as Image;
            if (img != null) img.color = i == CurrentPreset ? selectedColor : normalColor;
        }
    }
}
