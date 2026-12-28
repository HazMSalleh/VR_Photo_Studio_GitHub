using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One-off scene setup for Phase 3 (models):
//  - StudioModelManager: the scene model becomes Model 1, up to 3 models
//  - Model page gets a model list, add / remove, facing, reset, and the pose buttons
//    now pose the selected model
// Run from Tools > VR Photo Studio > Apply Phase 3 Scene Setup, or -executeMethod Phase3SceneSetup.RunBatch.
public static class Phase3SceneSetup
{
    const string WorkspacePath = "Assets/Scenes/Scene3_4_5_Workspace.unity";

    [MenuItem("Tools/VR Photo Studio/Apply Phase 3 Scene Setup")]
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
        if (all.Any(t => t.name == "StudioModels"))
        {
            Debug.LogWarning("[Phase3] Workspace already set up (StudioModels exists). Skipping.");
            return;
        }

        var manager = SetupManager();
        SetupModelPage(all, manager);
        UpdateInstructions();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Phase3] Scene3_4_5_Workspace updated.");
    }

    // ---------------------------------------------------------------- manager
    static StudioModelManager SetupManager()
    {
        var animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude).First(a => a.avatar != null && a.avatar.isHuman);

        var go = new GameObject("StudioModels");
        var m = go.AddComponent<StudioModelManager>();
        m.sourceModel = animator.gameObject;
        m.highlightMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Studio/Highlight.mat");

        // The Model page colours the pose buttons now
        var poses = animator.GetComponent<PosePresetController>();
        if (poses != null)
        {
            poses.presetButtons = new Button[0];
            EditorUtility.SetDirty(poses);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- Model page
    static void SetupModelPage(Transform[] all, StudioModelManager manager)
    {
        var panel = (RectTransform)Find(all, "Panel_CharacterPose");
        var poseHeader = panel.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.transform.parent == panel);
        var poseHint = Find(all, "Txt_PoseHint").GetComponent<TextMeshProUGUI>();
        var lightButton = (RectTransform)Find(all, "Btn_Rotate");
        var listTemplate = (RectTransform)Find(all, "Btn_LightTemplate");
        var rowTemplate = (RectTransform)Find(all, "Row_Aperture");

        var ui = panel.gameObject.AddComponent<ModelPanelUI>();
        ui.manager = manager;

        // Pose buttons: drop the old fixed link to Model 1, ModelPanelUI poses the selected model
        var grid = Find(all, "PosePresetGrid");
        ui.poseButtons = new Button[PosePresets.All.Length];
        for (int i = 0; i < PosePresets.All.Length; i++)
        {
            var b = Find(all, "Btn_Pose_" + i).GetComponent<Button>();
            for (int k = b.onClick.GetPersistentEventCount() - 1; k >= 0; k--)
                UnityEventTools.RemovePersistentListener(b.onClick, k);
            ui.poseButtons[i] = b;
        }

        int index = 0;
        var header = NewText("Txt_ModelsHeader", panel, poseHeader, "Models", poseHeader.fontSize, TextAlignmentOptions.MidlineLeft);
        header.fontStyle = poseHeader.fontStyle;
        Layout(header.gameObject, preferredHeight: 36);
        header.transform.SetSiblingIndex(index++);

        var buttonRow = HRow("Row_ModelButtons", panel, 44, 8);
        buttonRow.SetSiblingIndex(index++);
        ui.addButton = Clone(lightButton, buttonRow, "Btn_AddModel", "+ Model", 20);
        ui.removeButton = Clone(lightButton, buttonRow, "Btn_RemoveModel", "Remove", 20);
        foreach (var b in new[] { ui.addButton, ui.removeButton }) Layout(b.gameObject, flexibleWidth: 1, preferredHeight: 44);

        var list = NewRect("ModelList", panel);
        list.SetSiblingIndex(index++);
        var glg = list.gameObject.AddComponent<GridLayoutGroup>();
        glg.cellSize = new Vector2(120, 38);
        glg.spacing = new Vector2(8, 8);
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 3;
        Layout(list.gameObject, preferredHeight: 38);
        ui.listContainer = list;
        var template = Object.Instantiate(listTemplate.gameObject, list, false);
        template.name = "Btn_ModelTemplate";
        template.GetComponentInChildren<TextMeshProUGUI>(true).text = "Model";
        ui.listButtonTemplate = template.GetComponent<Button>();
        ui.listButtonTemplate.onClick = new Button.ButtonClickedEvent();

        ui.selectedTitle = NewText("Txt_SelectedModel", panel, poseHeader, "", 20, TextAlignmentOptions.BottomLeft);
        ui.selectedTitle.fontStyle = FontStyles.Bold;
        Layout(ui.selectedTitle.gameObject, preferredHeight: 34);
        ui.selectedTitle.transform.SetSiblingIndex(index++);

        var facingRow = SliderRow(rowTemplate, panel, "Row_Facing", "Facing", out ui.facingValue);
        facingRow.SetSiblingIndex(index++);
        ui.facingSlider = facingRow.GetComponentInChildren<Slider>(true);

        var actionRow = HRow("Row_ModelActions", panel, 44, 8);
        actionRow.SetSiblingIndex(index++);
        ui.faceCameraButton = Clone(lightButton, actionRow, "Btn_FaceCamera", "Face Camera", 20);
        ui.resetButton = Clone(lightButton, actionRow, "Btn_ResetModel", "Reset Position", 20);
        foreach (var b in new[] { ui.faceCameraButton, ui.resetButton }) Layout(b.gameObject, flexibleWidth: 1, preferredHeight: 44);

        var moveHint = NewText("Txt_MoveHint", panel, poseHint, "Drag a model in the viewfinder to move it.", 18, TextAlignmentOptions.MidlineLeft);
        moveHint.fontStyle = FontStyles.Italic;
        Layout(moveHint.gameObject, preferredHeight: 34);
        moveHint.transform.SetSiblingIndex(index++);

        poseHeader.text = "Pose";
        poseHint.text = "Choose a pose for the selected model.";
        EditorUtility.SetDirty(ui);
    }

    static void UpdateInstructions()
    {
        var mode = Object.FindAnyObjectByType<WorkspaceModeController>(FindObjectsInactive.Include);
        if (mode == null) return;
        // Take the text from the script so scene and code stay the same
        var fresh = new GameObject("tmp").AddComponent<WorkspaceModeController>();
        mode.sandboxInstructions = fresh.sandboxInstructions;
        Object.DestroyImmediate(fresh.gameObject);
        EditorUtility.SetDirty(mode);
    }

    // ---------------------------------------------------------------- helpers
    static Transform[] AllTransforms(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();

    static Transform Find(Transform[] all, string name)
    {
        var t = all.FirstOrDefault(x => x != null && x.name == name);
        if (t == null) Debug.LogError($"[Phase3] Could not find '{name}'.");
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

    static void Layout(GameObject go, float preferredHeight = -1, float flexibleWidth = -1)
    {
        if (!go.TryGetComponent(out LayoutElement le)) le = go.AddComponent<LayoutElement>();
        if (preferredHeight >= 0) le.preferredHeight = preferredHeight;
        if (flexibleWidth >= 0) le.flexibleWidth = flexibleWidth;
    }

    static RectTransform HRow(string name, Transform parent, float height, float spacing)
    {
        var row = NewRect(name, parent);
        Layout(row.gameObject, preferredHeight: height);
        var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = spacing;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        return row;
    }

    static RectTransform SliderRow(RectTransform template, Transform parent, string name, string label, out TextMeshProUGUI value)
    {
        var go = Object.Instantiate(template.gameObject, parent, false);
        go.name = name;
        var row = (RectTransform)go.transform;
        Layout(go, preferredHeight: 40);
        var texts = row.GetComponentsInChildren<TextMeshProUGUI>(true).Where(t => t.transform.parent == row).ToArray();
        texts[0].text = label;
        texts[0].name = "Txt_" + name.Replace("Row_", "");
        value = texts[texts.Length - 1];
        value.name = "Txt_" + name.Replace("Row_", "") + "Value";
        value.text = "";
        var slider = row.GetComponentInChildren<Slider>(true);
        slider.name = "Slider_" + name.Replace("Row_", "");
        slider.onValueChanged = new Slider.SliderEvent();
        return row;
    }

    static Button Clone(RectTransform source, Transform parent, string name, string label, float fontSize)
    {
        var go = Object.Instantiate(source.gameObject, parent, false);
        go.name = name;
        go.SetActive(true);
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
