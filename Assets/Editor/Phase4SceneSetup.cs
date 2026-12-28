using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One-off scene setup for Phase 4 (Learning Mode lessons):
//  - TutorialManager with a transparent green guide material
//  - Learning Module menu lists the lessons; the left panel gets live feedback and Back / Next / Restart
// Run from Tools > VR Photo Studio > Apply Phase 4 Scene Setup, or -executeMethod Phase4SceneSetup.RunBatch.
public static class Phase4SceneSetup
{
    const string WorkspacePath = "Assets/Scenes/Scene3_4_5_Workspace.unity";
    const string GuideMaterialPath = "Assets/Materials/Studio/GuideGlow.mat";

    [MenuItem("Tools/VR Photo Studio/Apply Phase 4 Scene Setup")]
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
        if (all.Any(t => t.name == "Tutorial"))
        {
            Debug.LogWarning("[Phase4] Workspace already set up (Tutorial exists). Skipping.");
            return;
        }

        var go = new GameObject("Tutorial");
        var manager = go.AddComponent<TutorialManager>();
        manager.guideMaterial = GuideMaterial();
        EditorUtility.SetDirty(manager);

        SetupPanel(all, manager);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Phase4] Scene3_4_5_Workspace updated.");
    }

    static Material GuideMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(GuideMaterialPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(mat, GuideMaterialPath);
        }
        // Transparent, alpha blended, no depth write: a soft see-through glow
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        mat.SetColor("_BaseColor", new Color(0.25f, 1f, 0.45f, 0.35f));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void SetupPanel(Transform[] all, TutorialManager manager)
    {
        var mode = Object.FindAnyObjectByType<WorkspaceModeController>(FindObjectsInactive.Include);
        var left = (RectTransform)Find(all, "Panel_LeftSidebar");
        var buttonTemplate = (RectTransform)Find(all, "Btn_Rotate");
        var dropdown = Find(all, "Spn_ModuleOpt").GetComponent<TMP_Dropdown>();

        var ui = left.gameObject.AddComponent<TutorialPanelUI>();
        ui.manager = manager;
        ui.instructionText = mode.instructionText;
        ui.lessonDropdown = dropdown;

        // Lesson names in the menu (the script fills it the same way at runtime)
        dropdown.ClearOptions();
        dropdown.AddOptions(new[] { "Choose a lesson..." }.Concat(TutorialLessons.Build().Select(l => l.name)).ToList());
        dropdown.SetValueWithoutNotify(0);
        dropdown.onValueChanged = new TMP_Dropdown.DropdownEvent();
        EditorUtility.SetDirty(dropdown);

        var controls = new GameObject("TutorialControls", typeof(RectTransform));
        controls.layer = left.gameObject.layer;
        var crt = (RectTransform)controls.transform;
        crt.SetParent(left, false);
        crt.anchorMin = new Vector2(0, 0);
        crt.anchorMax = new Vector2(1, 0);
        crt.pivot = new Vector2(0.5f, 0);
        crt.anchoredPosition = new Vector2(0, 20);
        crt.sizeDelta = new Vector2(-40, ui.controlsHeight);
        var vlg = controls.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 10;
        vlg.childAlignment = TextAnchor.LowerCenter;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        ui.controlsRoot = controls;

        var status = new GameObject("Txt_TutorialStatus", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        status.transform.SetParent(crt, false);
        status.font = mode.instructionText.font;
        status.fontSize = 19;
        status.fontStyle = FontStyles.Bold;
        status.alignment = TextAlignmentOptions.BottomLeft;
        status.textWrappingMode = TextWrappingModes.Normal;
        status.raycastTarget = false;
        status.text = "";
        status.gameObject.AddComponent<LayoutElement>().preferredHeight = 120;
        ui.statusText = status;

        var row = new GameObject("Row_TutorialButtons", typeof(RectTransform));
        row.transform.SetParent(crt, false);
        row.AddComponent<LayoutElement>().preferredHeight = 48;
        var hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8;
        hlg.childControlWidth = hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        ui.backButton = Clone(buttonTemplate, row.transform, "Btn_TutorialBack", "Back");
        ui.nextButton = Clone(buttonTemplate, row.transform, "Btn_TutorialNext", "Next");
        ui.nextButtonText = ui.nextButton.GetComponentInChildren<TextMeshProUGUI>(true);
        ui.restartButton = Clone(buttonTemplate, row.transform, "Btn_TutorialRestart", "Restart");
        controls.SetActive(false); // shown by TutorialPanelUI in Learning Mode
        EditorUtility.SetDirty(ui);
    }

    static Button Clone(RectTransform source, Transform parent, string name, string label)
    {
        var go = Object.Instantiate(source.gameObject, parent, false);
        go.name = name;
        go.SetActive(true);
        var le = go.GetComponent<LayoutElement>();
        if (le != null) Object.DestroyImmediate(le);
        var button = go.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        var tmp = go.GetComponentInChildren<TextMeshProUGUI>(true);
        tmp.text = label;
        tmp.fontSize = 20;
        tmp.enableAutoSizing = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        return button;
    }

    static Transform[] AllTransforms(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();

    static Transform Find(Transform[] all, string name)
    {
        var t = all.FirstOrDefault(x => x != null && x.name == name);
        if (t == null) Debug.LogError($"[Phase4] Could not find '{name}'.");
        return t;
    }
}
