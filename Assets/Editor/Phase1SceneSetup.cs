using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One-off scene setup for Phase 1:
//  - Character pose sliders replaced by predefined pose buttons (PosePresetController)
//  - Camera panel: shutter speed, ISO, focus distance rows + exposure meter
//  - Global Volume (exposure, bokeh depth of field, film grain) driven by the camera settings
// Run from Tools > VR Photo Studio > Apply Phase 1 Scene Setup, or -executeMethod Phase1SceneSetup.RunBatch.
public static class Phase1SceneSetup
{
    const string WorkspacePath = "Assets/Scenes/Scene3_4_5_Workspace.unity";
    const string ProfilePath = "Assets/Settings/StudioCameraProfile.asset";

    [MenuItem("Tools/VR Photo Studio/Apply Phase 1 Scene Setup")]
    public static void RunFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Run();
    }

    public static void RunBatch() => Run();

    static void Run()
    {
        var scene = EditorSceneManager.OpenScene(WorkspacePath, OpenSceneMode.Single);
        var all = AllTransforms(scene);

        if (all.Any(t => t.name == "PosePresetGrid"))
        {
            Debug.LogWarning("[Phase1] Workspace already set up (PosePresetGrid exists). Skipping.");
            return;
        }

        var camCtrl = Object.FindAnyObjectByType<CameraParameterController>(FindObjectsInactive.Include);
        var animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include)
            .First(a => a.avatar != null && a.avatar.isHuman);

        SetupPosePresets(all, animator);
        SetupCameraPanel(all, camCtrl);
        SetupVolume(camCtrl, animator);
        SetupToolbar(all, camCtrl);
        PolishUI(AllTransforms(scene));

        EditorUtility.SetDirty(camCtrl);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Phase1] Scene3_4_5_Workspace updated.");
    }

    // ---------------------------------------------------------------- Pose presets
    static void SetupPosePresets(Transform[] all, Animator animator)
    {
        // Remove the old slider-based controller (its sliders sent fixed values, so limbs jumped)
        foreach (var mb in animator.GetComponents<MonoBehaviour>())
            if (mb != null && mb.GetType().Name == "CharacterPoseController") Object.DestroyImmediate(mb);

        var presets = animator.gameObject.AddComponent<PosePresetController>();

        var panel = (RectTransform)Find(all, "Panel_CharacterPose");
        foreach (var row in new[] { "Row_HeadPose", "Row_Torso", "Row_RightArm", "Row_LeftArm", "Row_Legs" })
        {
            var t = Find(all, row);
            if (t != null) Object.DestroyImmediate(t.gameObject);
        }

        var header = panel.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.transform.parent == panel);
        header.text = "Model Pose";

        var hint = NewText("Txt_PoseHint", panel, header, "Choose a pose for the model.", 20, TextAlignmentOptions.MidlineLeft);
        hint.fontStyle = FontStyles.Normal;
        hint.color = new Color(header.color.r, header.color.g, header.color.b, 0.75f);
        Layout(hint.gameObject, preferredHeight: 30);

        var grid = NewRect("PosePresetGrid", panel);
        var glg = grid.gameObject.AddComponent<GridLayoutGroup>();
        glg.cellSize = new Vector2(184, 56);
        glg.spacing = new Vector2(12, 12);
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 2;
        int rows = Mathf.CeilToInt(PosePresets.All.Length / 2f);
        Layout(grid.gameObject, preferredHeight: rows * 56 + (rows - 1) * 12);

        var template = (RectTransform)Find(all, "Btn_Rotate");
        presets.presetButtons = new Button[PosePresets.All.Length];
        for (int i = 0; i < PosePresets.All.Length; i++)
        {
            var b = CloneButton(template, grid, "Btn_Pose_" + i, PosePresets.All[i].name, 20);
            UnityEventTools.AddIntPersistentListener(b.onClick, new UnityAction<int>(presets.SetPreset), i);
            presets.presetButtons[i] = b;
        }
        EditorUtility.SetDirty(presets);
    }

    // ---------------------------------------------------------------- Camera panel
    static void SetupCameraPanel(Transform[] all, CameraParameterController cam)
    {
        var panel = (RectTransform)Find(all, "Panel_CameraSettings");
        var apertureRow = (RectTransform)Find(all, "Row_Aperture");

        // Row children: label, slider, value
        RectTransform shutterRow = CloneRow(apertureRow, panel, "Row_Shutter", "Shutter Speed", out cam.shutterSlider, out cam.shutterValueText);
        RectTransform isoRow = CloneRow(apertureRow, panel, "Row_ISO", "ISO", out cam.isoSlider, out cam.isoValueText);
        RectTransform focusRow = CloneRow(apertureRow, panel, "Row_Focus", "Focus Distance", out cam.focusSlider, out cam.focusValueText);

        var apertureLabel = apertureRow.GetChild(0).GetComponent<TextMeshProUGUI>();
        apertureLabel.text = "Aperture";

        var meter = NewText("Txt_ExposureMeter", panel, apertureLabel, "Exposure: 0.0 EV", 20, TextAlignmentOptions.MidlineLeft);
        meter.fontStyle = FontStyles.Bold;
        Layout(meter.gameObject, preferredHeight: 36);
        cam.exposureMeterText = meter;

        // header + 5 rows + meter + spacing + padding
        Layout(panel.gameObject, preferredHeight: 40 + 5 * 44 + 36 + 6 * 10 + 32);
    }

    static RectTransform CloneRow(RectTransform source, RectTransform panel, string name, string label,
                                  out Slider slider, out TextMeshProUGUI value)
    {
        var go = Object.Instantiate(source.gameObject, panel, false);
        go.name = name;
        var row = (RectTransform)go.transform;
        row.SetSiblingIndex(panel.childCount - 1);

        var texts = row.GetComponentsInChildren<TextMeshProUGUI>(true).Where(t => t.transform.parent == row).ToArray();
        texts[0].text = label;
        texts[0].name = "Txt_" + name.Replace("Row_", "");
        value = texts[texts.Length - 1];
        value.name = "Txt_" + name.Replace("Row_", "") + "Value";

        slider = row.GetComponentInChildren<Slider>(true);
        slider.name = "Slider_" + name.Replace("Row_", "");
        slider.onValueChanged = new Slider.SliderEvent(); // listeners are added by CameraParameterController
        return row;
    }

    // ---------------------------------------------------------------- Volume
    static void SetupVolume(CameraParameterController cam, Animator animator)
    {
        var profile = ConfigureProfile();

        var go = new GameObject("Camera Effects Volume");
        go.layer = 0; // Default, included in the camera's Volume Layer Mask
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10;
        volume.sharedProfile = profile;
        cam.cameraVolume = volume;

        // The camera that renders the viewfinder must run post-processing
        var target = cam.targetCamera != null ? cam.targetCamera : Camera.main;
        target.allowHDR = true;
        var data = target.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.volumeLayerMask |= 1 << go.layer;
        EditorUtility.SetDirty(target);
        EditorUtility.SetDirty(data);

        cam.focusTarget = animator.GetBoneTransform(HumanBodyBones.Head);
    }

    // Creates/updates the camera effects profile. Safe to run again.
    public static VolumeProfile ConfigureProfile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }

        var ca = Get<ColorAdjustments>(profile);
        ca.postExposure.Override(0f);

        var dof = Get<DepthOfField>(profile);
        dof.mode.Override(DepthOfFieldMode.Bokeh);
        dof.focusDistance.Override(7.5f);
        dof.focalLength.Override(50f);
        dof.aperture.Override(5.6f);
        dof.bladeCount.Override(7);

        var grain = Get<FilmGrain>(profile);
        grain.type.Override(FilmGrainLookup.Medium3);
        grain.intensity.Override(0f);
        grain.response.Override(0.8f);

        // The pipeline's default profile adds bloom and motion blur; a real photo has neither
        Get<Bloom>(profile).intensity.Override(0f);
        Get<MotionBlur>(profile).intensity.Override(0f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    static T Get<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (profile.TryGet(out T c)) return c;
        c = profile.Add<T>();
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    // ---------------------------------------------------------------- UI polish (safe to re-run)
    public static void PolishBatch()
    {
        var scene = EditorSceneManager.OpenScene(WorkspacePath, OpenSceneMode.Single);
        PolishUI(AllTransforms(scene));
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Phase1] UI polish applied.");
    }

    static void PolishUI(Transform[] all)
    {
        // Narrower labels so the sliders get more room
        var camPanel = Find(all, "Panel_CameraSettings");
        foreach (Transform row in camPanel)
        {
            if (!row.name.StartsWith("Row_")) continue;
            var label = row.GetChild(0);
            if (label.TryGetComponent(out LayoutElement le)) le.preferredWidth = 150;
            var tmp = label.GetComponent<TextMeshProUGUI>();
            if (tmp != null && tmp.text.StartsWith("Focal Length")) tmp.text = "Focal Length";
        }

        // Light text on the dark pose buttons
        foreach (var t in all.Where(t => t != null && t.name.StartsWith("Btn_Pose_")))
            foreach (var tmp in t.GetComponentsInChildren<TextMeshProUGUI>(true)) tmp.color = Color.white;
    }

    // ---------------------------------------------------------------- Toolbar
    static void SetupToolbar(Transform[] all, CameraParameterController cam)
    {
        var reset = (RectTransform)Find(all, "Btn_Reset");
        var focus = CloneButton(reset, reset.parent, "Btn_Focus", "Focus", 20);
        focus.transform.SetSiblingIndex(reset.GetSiblingIndex());
        UnityEventTools.AddPersistentListener(focus.onClick, new UnityAction(cam.FocusOnModel));
    }

    // ---------------------------------------------------------------- helpers
    static Transform[] AllTransforms(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();

    static Transform Find(Transform[] all, string name)
    {
        var t = all.FirstOrDefault(x => x != null && x.name == name);
        if (t == null) Debug.LogError($"[Phase1] Could not find '{name}'.");
        return t;
    }

    static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    static TextMeshProUGUI NewText(string name, Transform parent, TextMeshProUGUI style, string text, float size, TextAlignmentOptions align)
    {
        var tmp = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        tmp.font = style.font;
        tmp.color = style.color;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    static void Layout(GameObject go, float preferredHeight = -1)
    {
        if (!go.TryGetComponent(out LayoutElement le)) le = go.AddComponent<LayoutElement>();
        le.preferredHeight = preferredHeight;
    }

    static Button CloneButton(RectTransform source, Transform parent, string name, string label, float fontSize)
    {
        var go = Object.Instantiate(source.gameObject, parent, false);
        go.name = name;
        var button = go.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        var tmp = go.GetComponentInChildren<TextMeshProUGUI>(true);
        tmp.text = label;
        tmp.fontSize = fontSize;
        tmp.enableAutoSizing = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        return button;
    }
}
