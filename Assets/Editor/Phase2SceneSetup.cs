using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One-off scene setup for Phase 2 (lighting system):
//  - StudioLightManager + materials, old fixed lights switched off, darker ambient
//  - Right sidebar becomes tabs: Camera | Lights | Model, with a new Lights page
//  - Exposure meter moved to the bottom bar so it is visible on every tab
// Run from Tools > VR Photo Studio > Apply Phase 2 Scene Setup, or -executeMethod Phase2SceneSetup.RunBatch.
public static class Phase2SceneSetup
{
    const string WorkspacePath = "Assets/Scenes/Scene3_4_5_Workspace.unity";
    const string MaterialFolder = "Assets/Materials/Studio";

    [MenuItem("Tools/VR Photo Studio/Apply Phase 2 Scene Setup")]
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
        if (all.Any(t => t.name == "Panel_Lights"))
        {
            Debug.LogWarning("[Phase2] Workspace already set up (Panel_Lights exists). Skipping.");
            return;
        }

        var manager = SetupManager(all);
        SetupRendering(all);
        SetupSidebar(all, manager);
        Extras(AllTransforms(scene));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[Phase2] Scene3_4_5_Workspace updated.");
    }

    // ---------------------------------------------------------------- manager & materials
    static StudioLightManager SetupManager(Transform[] all)
    {
        var animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Include).First(a => a.avatar != null && a.avatar.isHuman);

        var go = new GameObject("StudioLights");
        var m = go.AddComponent<StudioLightManager>();
        m.subject = animator.transform;
        m.aimTarget = animator.GetBoneTransform(HumanBodyBones.Head);
        m.floorY = 0f;

        var ceiling = Find(all, "CeilingLight");
        m.roomLight = ceiling != null ? ceiling.GetComponentInChildren<Light>(true) : null;
        if (m.roomLight != null) m.roomLightMaxIntensity = m.roomLight.intensity;

        m.standMaterial = Mat("Stand", "Universal Render Pipeline/Lit", new Color(0.09f, 0.09f, 0.1f), 0.7f, 0.5f);
        m.modifierMaterial = Mat("Modifier", "Universal Render Pipeline/Lit", new Color(0.03f, 0.03f, 0.035f), 0.1f, 0.25f);
        m.faceMaterial = Mat("LightFace", "Universal Render Pipeline/Unlit", Color.white, 0, 0);
        m.highlightMaterial = Mat("Highlight", "Universal Render Pipeline/Unlit", new Color(0.25f, 1f, 0.45f), 0, 0);
        m.reflectorWhiteMaterial = Mat("ReflectorWhite", "Universal Render Pipeline/Lit", new Color(0.92f, 0.92f, 0.92f), 0f, 0.15f);
        m.reflectorSilverMaterial = Mat("ReflectorSilver", "Universal Render Pipeline/Lit", new Color(0.9f, 0.92f, 0.95f), 0.9f, 0.75f);
        m.reflectorGoldMaterial = Mat("ReflectorGold", "Universal Render Pipeline/Lit", new Color(1f, 0.76f, 0.38f), 0.9f, 0.7f);

        // The old fixed lights are replaced by the movable studio lights
        foreach (var name in new[] { "KeyLight", "FillLight", "BackLight" })
        {
            var t = Find(all, name);
            if (t != null) t.gameObject.SetActive(false);
        }
        return m;
    }

    static Material Mat(string name, string shader, Color color, float metallic, float smoothness)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/Materials", "Studio");
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------- rendering
    static void SetupRendering(Transform[] all)
    {
        // A real studio is dark apart from its lights: low flat ambient so every light counts
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.05f, 0.05f, 0.055f);
        RenderSettings.reflectionIntensity = 0.4f;

        // Room for more shadowed spot lights (soft modifiers use four each)
        var asset = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        if (asset != null)
        {
            var so = new SerializedObject(asset);
            so.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 4096;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }
    }

    // ---------------------------------------------------------------- sidebar UI
    static void SetupSidebar(Transform[] all, StudioLightManager manager)
    {
        var sidebar = (RectTransform)Find(all, "Panel_RightSidebar");
        var camPanel = (RectTransform)Find(all, "Panel_CameraSettings");
        var posePanel = (RectTransform)Find(all, "Panel_CharacterPose");
        var poseHeader = posePanel.GetComponentsInChildren<TextMeshProUGUI>(true).First(t => t.transform.parent == posePanel);
        var darkButton = (RectTransform)Find(all, "Btn_Pose_0");
        var lightButton = (RectTransform)Find(all, "Btn_Rotate");
        var rowTemplate = (RectTransform)Find(all, "Row_Aperture");
        var dropdownTemplate = (RectTransform)Find(all, "Spn_ModuleOpt");

        // Exposure meter -> bottom bar (visible on every tab)
        var meter = Find(all, "Txt_ExposureMeter").GetComponent<TextMeshProUGUI>();
        var bottom = Find(all, "Panel_BottomBar");
        meter.transform.SetParent(bottom, false);
        Object.DestroyImmediate(meter.GetComponent<LayoutElement>());
        Place(meter.rectTransform, new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(420, 50));
        meter.fontSize = 22;

        // Pages fill the sidebar height
        Layout(camPanel.gameObject, flexibleHeight: 1);
        Layout(posePanel.gameObject, flexibleHeight: 1);

        // ---- Lights page
        var lightsPanel = NewRect("Panel_Lights", sidebar);
        lightsPanel.SetSiblingIndex(camPanel.GetSiblingIndex() + 1);
        var srcImg = posePanel.GetComponent<Image>();
        var img = lightsPanel.gameObject.AddComponent<Image>();
        if (srcImg != null) { img.sprite = srcImg.sprite; img.type = srcImg.type; img.color = srcImg.color; img.pixelsPerUnitMultiplier = srcImg.pixelsPerUnitMultiplier; }
        var vlg = lightsPanel.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 14, 14);
        vlg.spacing = 8;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        Layout(lightsPanel.gameObject, flexibleHeight: 1);

        var ui = lightsPanel.gameObject.AddComponent<LightPanelUI>();
        ui.manager = manager;

        var header = NewText("Txt_LightsHeader", lightsPanel, poseHeader, "Lights", 26, TextAlignmentOptions.MidlineLeft);
        header.fontStyle = FontStyles.Bold;
        Layout(header.gameObject, preferredHeight: 36);

        var buttonRow = HRow("Row_LightButtons", lightsPanel, 44, 8);
        ui.addLightButton = Clone(lightButton, buttonRow, "Btn_AddLight", "+ Light", 20);
        ui.addReflectorButton = Clone(lightButton, buttonRow, "Btn_AddReflector", "+ Reflector", 20);
        ui.removeButton = Clone(lightButton, buttonRow, "Btn_RemoveLight", "Remove", 20);
        foreach (var b in new[] { ui.addLightButton, ui.addReflectorButton, ui.removeButton }) Layout(b.gameObject, flexibleWidth: 1, preferredHeight: 44);

        var list = NewRect("LightList", lightsPanel);
        var grid = list.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(120, 38);
        grid.spacing = new Vector2(8, 8);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 3;
        ui.listContainer = list;
        ui.listButtonTemplate = Clone(darkButton, list, "Btn_LightTemplate", "Light", 18);
        foreach (var tmp in ui.listButtonTemplate.GetComponentsInChildren<TextMeshProUGUI>(true)) tmp.color = Color.white;

        ui.roomSlider = SliderRow(rowTemplate, lightsPanel, "Row_RoomLight", "Room Light", out ui.roomValue).GetComponentInChildren<Slider>(true);

        ui.selectedTitle = NewText("Txt_SelectedLight", lightsPanel, poseHeader, "", 20, TextAlignmentOptions.BottomLeft);
        ui.selectedTitle.fontStyle = FontStyles.Bold;
        ui.selectedTitle.textWrappingMode = TextWrappingModes.Normal;
        Layout(ui.selectedTitle.gameObject, preferredHeight: 44);

        ui.modifierRow = DropdownRow(rowTemplate, dropdownTemplate, lightsPanel, "Row_Modifier", "Modifier", out ui.modifierDropdown);
        ui.surfaceRow = DropdownRow(rowTemplate, dropdownTemplate, lightsPanel, "Row_Surface", "Surface", out ui.surfaceDropdown);
        ui.powerRow = SliderRow(rowTemplate, lightsPanel, "Row_Power", "Power", out ui.powerValue).gameObject;
        ui.powerSlider = ui.powerRow.GetComponentInChildren<Slider>(true);
        ui.kelvinRow = SliderRow(rowTemplate, lightsPanel, "Row_Kelvin", "Colour Temp", out ui.kelvinValue).gameObject;
        ui.kelvinSlider = ui.kelvinRow.GetComponentInChildren<Slider>(true);
        ui.gelRow = DropdownRow(rowTemplate, dropdownTemplate, lightsPanel, "Row_Gel", "Colour Gel", out ui.gelDropdown);
        ui.angleRow = SliderRow(rowTemplate, lightsPanel, "Row_Angle", "Angle", out ui.angleValue).gameObject;
        ui.angleSlider = ui.angleRow.GetComponentInChildren<Slider>(true);
        ui.distanceRow = SliderRow(rowTemplate, lightsPanel, "Row_Distance", "Distance", out ui.distanceValue).gameObject;
        ui.distanceSlider = ui.distanceRow.GetComponentInChildren<Slider>(true);
        ui.heightRow = SliderRow(rowTemplate, lightsPanel, "Row_Height", "Height", out ui.heightValue).gameObject;
        ui.heightSlider = ui.heightRow.GetComponentInChildren<Slider>(true);

        var aimRow = HRow("Row_Aim", lightsPanel, 40, 12);
        var aimLabel = Object.Instantiate(rowTemplate.GetChild(0).gameObject, aimRow, false);
        aimLabel.name = "Txt_Aim";
        aimLabel.GetComponent<TextMeshProUGUI>().text = "Aim";
        ui.aimButton = Clone(lightButton, aimRow, "Btn_Aim", "Auto-aim at model", 18);
        Layout(ui.aimButton.gameObject, flexibleWidth: 1, preferredHeight: 36);
        ui.aimButtonText = ui.aimButton.GetComponentInChildren<TextMeshProUGUI>(true);
        ui.aimRow = aimRow.gameObject;

        ui.tiltRow = SliderRow(rowTemplate, lightsPanel, "Row_Tilt", "Tilt", out ui.tiltValue).gameObject;
        ui.tiltSlider = ui.tiltRow.GetComponentInChildren<Slider>(true);
        ui.panRow = SliderRow(rowTemplate, lightsPanel, "Row_Pan", "Pan", out ui.panValue).gameObject;
        ui.panSlider = ui.panRow.GetComponentInChildren<Slider>(true);
        EditorUtility.SetDirty(ui);

        // ---- Tab bar
        var tabBar = HRow("TabBar", sidebar, 52, 8);
        tabBar.SetAsFirstSibling();
        var tabs = sidebar.gameObject.AddComponent<SidebarTabs>();
        tabs.tabs = new[]
        {
            Clone(darkButton, tabBar, "Tab_Camera", "Camera", 22),
            Clone(darkButton, tabBar, "Tab_Lights", "Lights", 22),
            Clone(darkButton, tabBar, "Tab_Model", "Model", 22),
        };
        foreach (var b in tabs.tabs)
        {
            Layout(b.gameObject, flexibleWidth: 1, preferredHeight: 52);
            foreach (var tmp in b.GetComponentsInChildren<TextMeshProUGUI>(true)) tmp.color = Color.white;
        }
        tabs.pages = new[] { camPanel.gameObject, lightsPanel.gameObject, posePanel.gameObject };
        tabs.startTab = 0;
        lightsPanel.gameObject.SetActive(false);
        posePanel.gameObject.SetActive(false);
        EditorUtility.SetDirty(tabs);
    }

    // White balance row + button colours. Safe to re-run.
    public static void ExtrasBatch()
    {
        var scene = EditorSceneManager.OpenScene(WorkspacePath, OpenSceneMode.Single);
        Extras(AllTransforms(scene));
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Phase2] Extras applied.");
    }

    static void Extras(Transform[] all)
    {
        var cam = Object.FindAnyObjectByType<CameraParameterController>(FindObjectsInactive.Include);
        if (!all.Any(t => t != null && t.name == "Row_WhiteBalance"))
        {
            var iso = (RectTransform)Find(all, "Row_ISO");
            var row = SliderRow(iso, iso.parent, "Row_WhiteBalance", "White Balance", out cam.whiteBalanceValueText);
            Layout(row.gameObject, preferredHeight: 44);
            row.SetSiblingIndex(iso.GetSiblingIndex() + 1);
            cam.whiteBalanceSlider = row.GetComponentInChildren<Slider>(true);
            EditorUtility.SetDirty(cam);
        }

        // Dark buttons start dark in the editor too (the scripts recolour them at runtime)
        var dark = new Color(0.22f, 0.24f, 0.28f, 1f);
        foreach (var t in all.Where(t => t != null && (t.name.StartsWith("Tab_") || t.name == "Btn_LightTemplate")))
        {
            var b = t.GetComponent<Button>();
            if (b != null && b.targetGraphic is Image img) img.color = dark;
            foreach (var tmp in t.GetComponentsInChildren<TextMeshProUGUI>(true)) tmp.color = Color.white;
        }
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

    static GameObject DropdownRow(RectTransform rowTemplate, RectTransform dropdownTemplate, Transform parent, string name, string label, out TMP_Dropdown dropdown)
    {
        var row = HRow(name, parent, 40, 12);
        var labelGo = Object.Instantiate(rowTemplate.GetChild(0).gameObject, row, false);
        labelGo.name = "Txt_" + name.Replace("Row_", "");
        labelGo.GetComponent<TextMeshProUGUI>().text = label;

        var dd = Object.Instantiate(dropdownTemplate.gameObject, row, false);
        dd.name = "Dropdown_" + name.Replace("Row_", "");
        dd.SetActive(true);
        dropdown = dd.GetComponent<TMP_Dropdown>();
        dropdown.onValueChanged = new TMP_Dropdown.DropdownEvent();
        foreach (var tmp in dd.GetComponentsInChildren<TextMeshProUGUI>(true)) tmp.fontSize = 18;
        Layout(dd, flexibleWidth: 1, preferredHeight: 36);
        return row.gameObject;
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

    // ---------------------------------------------------------------- helpers
    static Transform[] AllTransforms(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();

    static Transform Find(Transform[] all, string name)
    {
        var t = all.FirstOrDefault(x => x != null && x.name == name);
        if (t == null) Debug.LogError($"[Phase2] Could not find '{name}'.");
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

    static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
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

    static void Layout(GameObject go, float preferredHeight = -1, float flexibleHeight = -1, float flexibleWidth = -1)
    {
        if (!go.TryGetComponent(out LayoutElement le)) le = go.AddComponent<LayoutElement>();
        if (preferredHeight >= 0) le.preferredHeight = preferredHeight;
        if (flexibleHeight >= 0) le.flexibleHeight = flexibleHeight;
        if (flexibleWidth >= 0) le.flexibleWidth = flexibleWidth;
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
