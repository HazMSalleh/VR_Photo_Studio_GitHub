using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One-off scene setup for Phase 0:
//  - Scene2: hide Assessment, give Tutorial / Sandbox buttons their mode argument
//  - Workspace: responsive layout (1920x1080 reference), fixed-aspect viewport,
//    in-scene capture preview overlay, Save-to-Desktop, mode controller, Legs slider.
// Run from the menu (Tools > VR Photo Studio > Apply Phase 0 Scene Setup) or with
// -executeMethod Phase0SceneSetup.RunBatch.
public static class Phase0SceneSetup
{
    const string Scene2Path = "Assets/Scenes/Scene2_ModeSelection.unity";
    const string WorkspacePath = "Assets/Scenes/Scene3_4_5_Workspace.unity";

    // Layout sizes in reference pixels (1920x1080)
    const float TopBar = 80f;
    const float LeftWidth = 380f;
    const float RightWidth = 420f;
    const float BottomBar = 110f;
    const float Gap = 12f;

    [MenuItem("Tools/VR Photo Studio/Apply Phase 0 Scene Setup")]
    public static void RunFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Run();
    }

    public static void RunBatch()
    {
        Run();
    }

    static void Run()
    {
        SetupModeSelection();
        SetupWorkspace();
        AssetDatabase.SaveAssets();
        Debug.Log("[Phase0] Scene setup finished.");
    }

    // ---------------------------------------------------------------- Scene 2
    static void SetupModeSelection()
    {
        var scene = EditorSceneManager.OpenScene(Scene2Path, OpenSceneMode.Single);
        var all = AllTransforms(scene);

        SetButtonStringArg(Find(all, "Btn_Tutorial"), "Tutorial");
        SetButtonStringArg(Find(all, "Btn_Sandbox"), "Sandbox");

        var assessment = Find(all, "Btn_Assessment");
        if (assessment != null) assessment.gameObject.SetActive(false);

        // Re-centre the two remaining mode buttons
        MoveX(Find(all, "Btn_Tutorial"), -95f);
        MoveX(Find(all, "Btn_Sandbox"), 95f);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Phase0] Scene2_ModeSelection updated.");
    }

    static void SetButtonStringArg(Transform t, string value)
    {
        if (t == null) return;
        var so = new SerializedObject(t.GetComponent<Button>());
        var calls = so.FindProperty("m_OnClick.m_PersistentCalls.m_Calls");
        for (int i = 0; i < calls.arraySize; i++)
        {
            var call = calls.GetArrayElementAtIndex(i);
            if (call.FindPropertyRelative("m_MethodName").stringValue == "SelectTrainingMode")
                call.FindPropertyRelative("m_Arguments.m_StringArgument").stringValue = value;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void MoveX(Transform t, float x)
    {
        if (t == null) return;
        var rt = (RectTransform)t;
        rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
    }

    // ---------------------------------------------------------------- Workspace
    static void SetupWorkspace()
    {
        var scene = EditorSceneManager.OpenScene(WorkspacePath, OpenSceneMode.Single);
        var all = AllTransforms(scene);

        if (all.Any(t => t.name == "ViewportArea"))
        {
            Debug.LogWarning("[Phase0] Workspace already set up (ViewportArea exists). Skipping.");
            return;
        }

        var canvasT = Find(all, "Canvas");
        var canvas = canvasT.GetComponent<Canvas>();

        // 1. Canvas scaler: scale with screen size so the layout keeps its proportions
        var scaler = canvasT.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var topBar = Rect(Find(all, "Panel_TopBar"));
        var leftBar = Rect(Find(all, "Panel_LeftSidebar"));
        var camPanel = Rect(Find(all, "Panel_CameraSettings"));
        var posePanel = Rect(Find(all, "Panel_CharacterPose"));
        var viewImage = Rect(Find(all, "RawImage"));
        var captureBtn = Rect(Find(all, "Btn_Capture"));
        var templateText = Find(all, "Txt_ModeTitle").GetComponent<TextMeshProUGUI>();

        // 2. Top bar
        SetAnchors(topBar, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1));
        topBar.offsetMin = new Vector2(0, -TopBar);
        topBar.offsetMax = Vector2.zero;

        var exitBtn = Rect(Find(all, "Btn_Exit"));
        Place(exitBtn, new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(140, 50));
        SetButtonFont(exitBtn, 24);

        var modeName = NewText("Txt_ModeName", topBar, templateText, "Free Sandbox", 32, TextAlignmentOptions.Center);
        modeName.fontStyle = FontStyles.Bold;
        Place(modeName.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(600, 60));

        var moduleLabel = templateText;
        moduleLabel.fontSize = 24;
        moduleLabel.alignment = TextAlignmentOptions.MidlineRight;
        Place(moduleLabel.rectTransform, new Vector2(1, 0.5f), new Vector2(-360, 0), new Vector2(260, 50));

        var dropdown = Rect(Find(all, "Spn_ModuleOpt"));
        Place(dropdown, new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(320, 50));
        foreach (var tmp in dropdown.GetComponentsInChildren<TextMeshProUGUI>(true)) tmp.fontSize = 22;
        var item = dropdown.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Item");
        if (item != null) ((RectTransform)item).sizeDelta = new Vector2(((RectTransform)item).sizeDelta.x, 40);
        var content = dropdown.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Content");
        if (content != null) ((RectTransform)content).sizeDelta = new Vector2(((RectTransform)content).sizeDelta.x, 40);
        var template = dropdown.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Template");
        if (template != null) ((RectTransform)template).sizeDelta = new Vector2(((RectTransform)template).sizeDelta.x, 200);

        // 3. Left sidebar (instructions), full height under the top bar
        SetAnchors(leftBar, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 1));
        leftBar.offsetMin = new Vector2(0, 0);
        leftBar.offsetMax = new Vector2(LeftWidth, -TopBar);
        var instruction = leftBar.GetComponentInChildren<TextMeshProUGUI>(true);
        SetAnchors(instruction.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
        instruction.rectTransform.offsetMin = new Vector2(24, 24);
        instruction.rectTransform.offsetMax = new Vector2(-24, -24);
        instruction.fontSize = 22;
        instruction.alignment = TextAlignmentOptions.TopLeft;
        instruction.textWrappingMode = TextWrappingModes.Normal;
        instruction.overflowMode = TextOverflowModes.Overflow;

        // 4. Right sidebar: camera settings on top, character pose below
        var right = NewRect("Panel_RightSidebar", canvasT);
        SetAnchors(right, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 1));
        right.offsetMin = new Vector2(-RightWidth, 0);
        right.offsetMax = new Vector2(0, -TopBar);
        right.SetSiblingIndex(posePanel.GetSiblingIndex());
        var rightLayout = right.gameObject.AddComponent<VerticalLayoutGroup>();
        rightLayout.spacing = Gap;
        rightLayout.childControlWidth = rightLayout.childControlHeight = true;
        rightLayout.childForceExpandWidth = true;
        rightLayout.childForceExpandHeight = false;

        camPanel.SetParent(right, false);
        posePanel.SetParent(right, false);
        Layout(camPanel.gameObject, preferredHeight: 230);
        Layout(posePanel.gameObject, flexibleHeight: 1);

        // Camera settings rows
        var camVlg = PanelLayout(camPanel);
        var camHeader = NewText("Txt_CameraHeader", camPanel, templateText, "Camera Settings", 26, TextAlignmentOptions.MidlineLeft);
        camHeader.fontStyle = FontStyles.Bold;
        Layout(camHeader.gameObject, preferredHeight: 40);
        MakeRow(camPanel, "Row_FocalLength", Find(all, "Txt_Zoom (1)"), Find(all, "Slider_Zoom"), Find(all, "Txt_ZoomValue"), 200);
        MakeRow(camPanel, "Row_Aperture", Find(all, "Txt_Aperture (1)"), Find(all, "Slider_Aperture"), Find(all, "Txt_ApertureValue"), 200);

        // Character pose rows (each slider's own label moves into its row)
        PanelLayout(posePanel);
        var poseHeader = posePanel.GetComponentsInChildren<TextMeshProUGUI>(true)
            .First(t => t.transform.parent == posePanel);
        poseHeader.fontSize = 26;
        poseHeader.fontStyle = FontStyles.Bold;
        poseHeader.alignment = TextAlignmentOptions.MidlineLeft;
        poseHeader.transform.SetAsFirstSibling();
        Layout(poseHeader.gameObject, preferredHeight: 40);
        foreach (var name in new[] { "Slider_HeadPose", "Slider_Torso", "Slider_RightArm", "Slider_LeftArm", "Slider_Legs" })
        {
            var slider = Find(all, name);
            var label = slider.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t.transform.parent == slider);
            MakeRow(posePanel, "Row_" + name.Replace("Slider_", ""), label != null ? label.transform : null, slider, null);
        }

        // 5. Viewport area between the sidebars, viewfinder keeps 16:9
        var viewArea = NewRect("ViewportArea", canvasT);
        viewArea.SetSiblingIndex(viewImage.GetSiblingIndex());
        Stretch(viewArea, new Vector2(LeftWidth + Gap, BottomBar), new Vector2(-(RightWidth + Gap), -(TopBar + Gap)));
        viewImage.SetParent(viewArea, false);
        Stretch(viewImage, Vector2.zero, Vector2.zero);
        var raw = viewImage.GetComponent<RawImage>();
        var fitter = viewImage.gameObject.AddComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = raw.texture != null ? (float)raw.texture.width / raw.texture.height : 16f / 9f;

        // Tool buttons in a toolbar at the viewfinder's top-left corner
        var toolbar = NewRect("ToolBar", viewImage);
        Place(toolbar, new Vector2(0, 1), new Vector2(12, -12), new Vector2(120, 200));
        var tbImg = toolbar.gameObject.AddComponent<Image>();
        tbImg.color = new Color(0, 0, 0, 0.45f);
        var tbVlg = toolbar.gameObject.AddComponent<VerticalLayoutGroup>();
        tbVlg.padding = new RectOffset(8, 8, 8, 8);
        tbVlg.spacing = 8;
        tbVlg.childControlWidth = tbVlg.childControlHeight = true;
        tbVlg.childForceExpandWidth = true;
        tbVlg.childForceExpandHeight = false;
        var tbFit = toolbar.gameObject.AddComponent<ContentSizeFitter>();
        tbFit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        foreach (var name in new[] { "Btn_Rotate", "Btn_Pan", "Btn_Zoom", "Btn_Reset" })
        {
            var b = Find(all, name);
            b.SetParent(toolbar, false);
            Layout(b.gameObject, preferredHeight: 44);
            SetButtonFont((RectTransform)b, 20);
        }

        // 6. Bottom bar with the capture button, under the viewport
        var bottom = NewRect("Panel_BottomBar", canvasT);
        SetAnchors(bottom, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0));
        bottom.offsetMin = new Vector2(LeftWidth, 0);
        bottom.offsetMax = new Vector2(-RightWidth, BottomBar);
        captureBtn.SetParent(bottom, false);
        Place(captureBtn, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260, 72));
        SetButtonFont(captureBtn, 28);

        // 7. Capture preview overlay (last child so it draws on top)
        var overlayRt = NewRect("CaptureOverlay", canvasT);
        Stretch(overlayRt, Vector2.zero, Vector2.zero);
        overlayRt.SetAsLastSibling();
        overlayRt.gameObject.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.07f, 0.92f);
        var overlay = overlayRt.gameObject.AddComponent<CaptureOverlay>();

        var previewArea = NewRect("PreviewArea", overlayRt);
        Stretch(previewArea, new Vector2(120, 190), new Vector2(-120, -60));
        var previewRt = NewRect("Img_Preview", previewArea);
        Stretch(previewRt, Vector2.zero, Vector2.zero);
        overlay.previewImage = previewRt.gameObject.AddComponent<RawImage>();
        overlay.previewAspect = previewRt.gameObject.AddComponent<AspectRatioFitter>();
        overlay.previewAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        overlay.previewAspect.aspectRatio = fitter.aspectRatio;

        overlay.statusText = NewText("Txt_Status", overlayRt, templateText, "", 24, TextAlignmentOptions.Center);
        var statusRt = overlay.statusText.rectTransform;
        SetAnchors(statusRt, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0));
        statusRt.offsetMin = new Vector2(120, 120);
        statusRt.offsetMax = new Vector2(-120, 170);

        var buttonRow = NewRect("ButtonRow", overlayRt);
        Place(buttonRow, new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(640, 72));
        var hlg = buttonRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 40;
        hlg.childControlWidth = hlg.childControlHeight = true;
        hlg.childForceExpandWidth = hlg.childForceExpandHeight = true;

        var backBtn = CloneButton(captureBtn, buttonRow, "Btn_BackToStudio", "Back to Studio");
        UnityEventTools.AddPersistentListener(backBtn.onClick, new UnityAction(overlay.Hide));
        var saveBtn = CloneButton(captureBtn, buttonRow, "Btn_SaveDesktop", "Save to Desktop");
        UnityEventTools.AddPersistentListener(saveBtn.onClick, new UnityAction(overlay.SaveToDesktop));
        overlay.saveButton = saveBtn;

        overlayRt.gameObject.SetActive(false);

        // 8. Wiring
        var camCtrl = Object.FindAnyObjectByType<CameraParameterController>(FindObjectsInactive.Include);
        camCtrl.captureOverlay = overlay;
        EditorUtility.SetDirty(camCtrl);

        // (Phase 0 also wired Slider_Legs to CharacterPoseController here. Phase 1 replaced the
        //  pose sliders with PosePresetController, so that step was removed.)

        var modeCtrl = canvasT.gameObject.AddComponent<WorkspaceModeController>();
        modeCtrl.modeTitleText = modeName;
        modeCtrl.instructionText = instruction;
        modeCtrl.tutorialOnlyObjects = new[] { moduleLabel.gameObject, dropdown.gameObject };
        modeCtrl.sandboxOnlyObjects = new GameObject[0];

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Phase0] Scene3_4_5_Workspace updated.");
    }

    // ---------------------------------------------------------------- helpers
    static Transform[] AllTransforms(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();

    static Transform Find(Transform[] all, string name)
    {
        var t = all.FirstOrDefault(x => x.name == name);
        if (t == null) Debug.LogError($"[Phase0] Could not find '{name}'.");
        return t;
    }

    static RectTransform Rect(Transform t) => (RectTransform)t;

    static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = pivot;
    }

    static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
    {
        SetAnchors(rt, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f));
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    // Anchor and pivot at the same point, then position and size
    static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        SetAnchors(rt, anchor, anchor, anchor);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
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
        var rt = NewRect(name, parent);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.font = style.font;
        tmp.color = style.color;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        return tmp;
    }

    static LayoutElement Layout(GameObject go, float preferredHeight = -1, float preferredWidth = -1,
                                float flexibleHeight = -1, float flexibleWidth = -1)
    {
        if (!go.TryGetComponent(out LayoutElement le)) le = go.AddComponent<LayoutElement>();
        le.preferredHeight = preferredHeight;
        le.preferredWidth = preferredWidth;
        le.flexibleHeight = flexibleHeight;
        le.flexibleWidth = flexibleWidth;
        return le;
    }

    static VerticalLayoutGroup PanelLayout(RectTransform panel)
    {
        var vlg = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 16, 16);
        vlg.spacing = 10;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        return vlg;
    }

    // Label | Slider | Value in one horizontal row
    static void MakeRow(RectTransform panel, string rowName, Transform label, Transform slider, Transform value, float labelWidth = 150)
    {
        var row = NewRect(rowName, panel);
        Layout(row.gameObject, preferredHeight: 44);
        var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        if (label != null)
        {
            label.SetParent(row, false);
            var tmp = label.GetComponent<TextMeshProUGUI>();
            tmp.fontSize = 20;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            Layout(label.gameObject, preferredWidth: labelWidth, preferredHeight: 40);
        }

        slider.SetParent(row, false);
        Layout(slider.gameObject, preferredHeight: 28, flexibleWidth: 1);

        if (value != null)
        {
            value.SetParent(row, false);
            var tmp = value.GetComponent<TextMeshProUGUI>();
            tmp.fontSize = 20;
            tmp.alignment = TextAlignmentOptions.MidlineRight;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            Layout(value.gameObject, preferredWidth: 80, preferredHeight: 40);
        }
    }

    static void SetButtonFont(RectTransform button, float size)
    {
        foreach (var tmp in button.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            tmp.fontSize = size;
            tmp.enableAutoSizing = false;
        }
    }

    static Button CloneButton(RectTransform source, Transform parent, string name, string label)
    {
        var go = Object.Instantiate(source.gameObject, parent, false);
        go.name = name;
        var button = go.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent(); // drop the copied CapturePhoto call
        var tmp = go.GetComponentInChildren<TextMeshProUGUI>(true);
        tmp.text = label;
        tmp.fontSize = 26;
        return button;
    }
}
