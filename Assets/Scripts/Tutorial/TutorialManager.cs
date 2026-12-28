using System;
using System.Collections.Generic;
using UnityEngine;

// Runs the step-by-step lighting lessons of Learning Mode: sets up the studio for a
// lesson, checks each step, and shows green guides on the object to change and on
// where it should go.
public class TutorialManager : MonoBehaviour
{
    public static TutorialManager Instance { get; private set; }

    [Tooltip("Transparent unlit material for the green guides.")]
    public Material guideMaterial;
    public Color guideColor = new Color(0.25f, 1f, 0.45f, 0.35f);

    public List<TutorialLesson> Lessons { get; private set; }
    public TutorialLesson Lesson { get; private set; }
    public int StepIndex { get; private set; } = -1;
    public TutorialStep Step => Lesson != null && StepIndex >= 0 && StepIndex < Lesson.steps.Count ? Lesson.steps[StepIndex] : null;
    public bool Completed => Lesson != null && StepIndex >= Lesson.steps.Count;
    public bool StepSatisfied { get; private set; }
    public bool CapturedThisStep { get; private set; }

    public StudioLightManager Lights => StudioLightManager.Instance;
    public StudioModelManager Models => StudioModelManager.Instance;
    public CameraParameterController Cam { get; private set; }

    /// <summary>Raised when a lesson starts, a step changes or the lesson is completed.</summary>
    public event Action Changed;

    bool helpersVisible = true;

    // Guide visuals
    Transform guideRoot, lightGlow, ghostRing, ghostPole, ghostHead, modelGlow, facingRing, facingArrow;
    readonly List<Renderer> guideRenderers = new List<Renderer>();
    readonly HashSet<Renderer> softRenderers = new HashSet<Renderer>();
    MaterialPropertyBlock block, softBlock;
    [Tooltip("Glows around objects are fainter than the target markers so the object stays visible.")]
    public float objectGlowAlpha = 0.25f;

    void Awake()
    {
        Instance = this;
        Lessons = TutorialLessons.Build();
        Cam = FindAnyObjectByType<CameraParameterController>();
        BuildGuides();
    }

    void OnEnable() => CameraParameterController.PhotoCaptured += OnCaptured;
    void OnDisable() => CameraParameterController.PhotoCaptured -= OnCaptured;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnCaptured() => CapturedThisStep = true;

    // ------------------------------------------------------------ lesson flow
    public void StartLesson(int index)
    {
        if (index < 0 || index >= Lessons.Count) { StopLesson(); return; }
        Lesson = Lessons[index];
        Lesson.setup?.Invoke(this);
        GoToStep(0);
        // Undo should not take the studio back to before the lesson set it up
        if (StudioHistory.Instance != null) StudioHistory.Instance.Rebase();
    }

    public void StopLesson()
    {
        Lesson = null;
        StepIndex = -1;
        UpdateGuides();
        Changed?.Invoke();
    }

    public void RestartLesson()
    {
        if (Lesson != null) StartLesson(Lessons.IndexOf(Lesson));
    }

    /// <summary>Next button: moves to the next step (the learner may also skip a step).</summary>
    public void NextStep()
    {
        if (Lesson == null || Completed) return;
        GoToStep(StepIndex + 1);
    }

    public void PreviousStep()
    {
        if (Lesson == null || StepIndex <= 0) return;
        GoToStep(Mathf.Min(StepIndex, Lesson.steps.Count) - 1);
    }

    void GoToStep(int index)
    {
        StepIndex = index;
        StepSatisfied = false;
        CapturedThisStep = false;
        UpdateGuides();
        Changed?.Invoke();
    }

    void Update()
    {
        var step = Step;
        if (step != null && !step.IsInfo)
        {
            bool busy = (Lights != null && Lights.IsDragging) || (Models != null && Models.IsDragging);
            // The learner moves on with Next themselves; we only report when the target is reached
            bool ok = !busy && step.check(this);
            if (ok != StepSatisfied) { StepSatisfied = ok; Changed?.Invoke(); }
        }
        AnimateGuides();
    }

    // ------------------------------------------------------------ goal photo
    /// <summary>What the finished lesson looks like: rendered once when the lesson starts.</summary>
    public RenderTexture GoalPhoto { get; private set; }
    public TutorialLesson GoalPhotoLesson { get; private set; }

    /// <summary>
    /// Do every step of the lesson for a moment, take a picture through the studio camera,
    /// then put the studio back exactly as it was.
    /// </summary>
    public Texture RenderGoalPhoto()
    {
        if (Lesson == null || Cam == null || Cam.targetCamera == null) return null;
        var camera = Cam.targetCamera;
        var before = StudioState.Capture();
        StudioState.InstantPoses = true;
        try
        {
            foreach (var s in Lesson.steps) s.applyGoal?.Invoke(this);
            if (Lights != null) Lights.UpdateNow();

            var target = camera.targetTexture;
            int w = target != null ? target.width : 960, h = target != null ? target.height : 540;
            if (GoalPhoto == null || GoalPhoto.width != w || GoalPhoto.height != h)
            {
                if (GoalPhoto != null) GoalPhoto.Release();
                GoalPhoto = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "LessonGoalPhoto" };
            }
            Lights?.SetHelpersVisible(false);
            Models?.SetHelpersVisible(false);
            StudioPropManager.Instance?.SetHelpersVisible(false);
            SetHelpersVisible(false);
            camera.targetTexture = GoalPhoto;
            camera.Render();
            camera.targetTexture = target;
            SetHelpersVisible(true);
            Lights?.SetHelpersVisible(true);
            Models?.SetHelpersVisible(true);
            StudioPropManager.Instance?.SetHelpersVisible(true);
        }
        finally
        {
            before.Apply();
            if (Lights != null) Lights.UpdateNow();
            StudioState.InstantPoses = false;
        }
        GoalPhotoLesson = Lesson;
        return GoalPhoto;
    }

    /// <summary>Live hint for the current step (may be empty).</summary>
    public string Feedback => Step?.feedback != null ? Step.feedback(this) : "";

    // ------------------------------------------------------------ studio helpers used by lessons
    public StudioLight Light(string role) => Lights != null ? Lights.Lights.Find(l => l.role == role) : null;

    /// <summary>Clean studio: no lights, one model in its first spot, camera back to its defaults.</summary>
    public void ResetStudio()
    {
        if (Lights != null)
        {
            for (int i = Lights.Lights.Count - 1; i >= 0; i--) Lights.Remove(Lights.Lights[i]);
            Lights.SetRoomLight(0.15f);
        }
        if (Models != null && Models.Count > 0)
        {
            while (Models.Count > 1) Models.Remove(Models.Models[Models.Count - 1]);
            Models.Select(Models.Models[0]);
            Models.ResetSelected();
            Models.SetPose(0);
        }
        if (Cam != null)
        {
            Cam.ResetCameraPosition();
            Cam.ResetSettings();
        }
    }

    /// <summary>Put the lens out of focus so the lesson can teach focusing.</summary>
    public void SetFocus(float metres)
    {
        if (Cam == null) return;
        if (Cam.focusSlider != null) Cam.focusSlider.value = metres; else Cam.UpdateFocus(metres);
    }

    public StudioLight SpawnLight(string role, LightModifier modifier, float angle, float distance, float height, int power)
    {
        if (Lights == null) return null;
        var l = Lights.AddLight(modifier, angle, distance, height);
        if (l == null) return null;
        l.role = role;
        l.displayName = role;
        l.powerIndex = power;
        l.Refresh();
        Lights.Select(null);
        return l;
    }

    public StudioLight SpawnReflector(string role, float angle, float distance, float height)
    {
        if (Lights == null) return null;
        var r = Lights.AddReflector(angle, distance, height);
        if (r == null) return null;
        r.role = role;
        r.displayName = role + " Reflector";
        r.Refresh();
        Lights.Select(null);
        return r;
    }

    public bool LightNear(string role, float angle, float distance, float angleTol, float distTol)
    {
        var l = Light(role);
        return l != null && Mathf.Abs(Mathf.DeltaAngle(l.angle, angle)) <= angleTol && Mathf.Abs(l.distance - distance) <= distTol;
    }

    public string PlacementFeedback(string role, float angle, float distance)
    {
        var l = Light(role);
        if (l == null) return "";
        float da = Mathf.DeltaAngle(l.angle, angle);
        float dd = distance - l.distance;
        var hints = new List<string>();
        if (Mathf.Abs(da) > 10f) hints.Add($"Angle {LightPanelUI.FormatAngle(Mathf.DeltaAngle(0f, l.angle))} (target {LightPanelUI.FormatAngle(angle)})");
        if (Mathf.Abs(dd) > 0.35f) hints.Add(dd > 0 ? $"Move it further away ({l.distance:0.0} m to {distance:0.0} m)" : $"Move it closer ({l.distance:0.0} m to {distance:0.0} m)");
        return hints.Count == 0 ? "On the marker" : string.Join("\n", hints);
    }

    public bool FocusIsOnModel()
    {
        if (Cam == null || Cam.targetCamera == null || Models == null || Models.Selected == null || Models.Selected.Head == null) return false;
        float d = Vector3.Distance(Cam.targetCamera.transform.position, Models.Selected.Head.position);
        return Mathf.Abs(Cam.FocusDistance - d) <= 0.3f;
    }

    // ------------------------------------------------------------ guides
    void BuildGuides()
    {
        block = new MaterialPropertyBlock();
        softBlock = new MaterialPropertyBlock();
        guideRoot = new GameObject("TutorialGuides").transform;
        guideRoot.SetParent(transform, false);

        lightGlow = Part(PrimitiveType.Cylinder, "LightGlow");
        ghostRing = Part(PrimitiveType.Cylinder, "TargetRing");
        ghostPole = Part(PrimitiveType.Cylinder, "TargetPole");
        ghostHead = Part(PrimitiveType.Sphere, "TargetHead");
        modelGlow = Part(PrimitiveType.Cylinder, "ModelGlow");
        softRenderers.Add(lightGlow.GetComponent<Renderer>());
        softRenderers.Add(modelGlow.GetComponent<Renderer>());
        facingRing = Part(PrimitiveType.Cylinder, "FacingRing");
        facingArrow = Part(PrimitiveType.Cube, "FacingArrow");
        UpdateGuides();
    }

    Transform Part(PrimitiveType type, string name)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        var col = go.GetComponent<Collider>();
        if (col != null) { if (Application.isPlaying) Destroy(col); else DestroyImmediate(col); }
        go.transform.SetParent(guideRoot, false);
        var r = go.GetComponent<Renderer>();
        if (guideMaterial != null) r.sharedMaterial = guideMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        guideRenderers.Add(r);
        go.SetActive(false);
        return go.transform;
    }

    public void SetHelpersVisible(bool visible)
    {
        helpersVisible = visible;
        if (guideRoot != null) guideRoot.gameObject.SetActive(visible);
    }

    void UpdateGuides()
    {
        var step = Step;
        bool lightTarget = step != null && step.hasLightTarget;
        bool lightGlowOn = step != null && !string.IsNullOrEmpty(step.glowLightRole) && Light(step.glowLightRole) != null;
        bool modelOn = step != null && step.glowModel;
        bool facingOn = step != null && step.hasFacingTarget;

        lightGlow.gameObject.SetActive(lightGlowOn);
        ghostRing.gameObject.SetActive(lightTarget);
        ghostPole.gameObject.SetActive(lightTarget);
        ghostHead.gameObject.SetActive(lightTarget);
        modelGlow.gameObject.SetActive(modelOn);
        facingRing.gameObject.SetActive(facingOn);
        facingArrow.gameObject.SetActive(facingOn);
        if (guideRoot != null) guideRoot.gameObject.SetActive(helpersVisible);
    }

    void AnimateGuides()
    {
        var step = Step;
        if (step == null) return;
        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 4f);

        // Glow around the object the student has to change
        if (!string.IsNullOrEmpty(step.glowLightRole))
        {
            var l = Light(step.glowLightRole);
            bool on = l != null;
            if (lightGlow.gameObject.activeSelf != on) lightGlow.gameObject.SetActive(on);
            if (on)
            {
                float h = l.height + 0.35f;
                lightGlow.position = new Vector3(l.transform.position.x, h / 2f, l.transform.position.z);
                lightGlow.localScale = new Vector3(0.9f, h / 2f, 0.9f);
            }
        }

        var model = Models != null ? Models.Selected : null;
        if (step.glowModel && model != null)
        {
            float h = model.Head != null ? model.Head.position.y - model.transform.position.y + 0.3f : 1.9f;
            modelGlow.position = model.FloorPoint + Vector3.up * h / 2f;
            modelGlow.localScale = new Vector3(0.9f, h / 2f, 0.9f);
        }

        // Ghost of where the light should go
        if (step.hasLightTarget && Lights != null)
        {
            float rad = step.targetAngle * Mathf.Deg2Rad;
            Vector3 floor = Lights.SubjectFloorPoint + new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * step.targetDistance;
            ghostRing.position = floor + Vector3.up * 0.01f;
            ghostRing.localScale = new Vector3(1.1f, 0.01f, 1.1f);
            ghostPole.position = floor + Vector3.up * step.targetHeight / 2f;
            ghostPole.localScale = new Vector3(0.06f, step.targetHeight / 2f, 0.06f);
            ghostHead.position = floor + Vector3.up * step.targetHeight;
            ghostHead.localScale = Vector3.one * 0.45f;
        }

        // Arrow showing which way the model should face
        if (step.hasFacingTarget && model != null)
        {
            Vector3 c = model.FloorPoint + Vector3.up * 0.01f;
            facingRing.position = c;
            facingRing.localScale = new Vector3(1.2f, 0.01f, 1.2f);
            Quaternion rot = Quaternion.Euler(0f, step.targetFacing, 0f);
            facingArrow.rotation = rot;
            facingArrow.position = c + rot * Vector3.forward * 0.95f + Vector3.up * 0.01f;
            facingArrow.localScale = new Vector3(0.18f, 0.02f, 1.0f);
        }

        Color c2 = guideColor;
        c2.a = guideColor.a * pulse;
        block.SetColor("_BaseColor", c2);
        Color soft = c2;
        soft.a *= objectGlowAlpha;
        softBlock.SetColor("_BaseColor", soft);
        foreach (var r in guideRenderers) r.SetPropertyBlock(softRenderers.Contains(r) ? softBlock : block);
    }
}
