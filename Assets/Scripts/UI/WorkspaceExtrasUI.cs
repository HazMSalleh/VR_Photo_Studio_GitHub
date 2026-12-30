using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Phase 5 additions to the workspace UI, built when the workspace opens:
//  - Undo / Redo / Reset All bar on the viewfinder (Reset All asks first)
//  - a Reset button on every sidebar tab
//  - the Studio tab (presets, backdrop, floor, accessories)
//  - rename fields for lights and models, model height and appearance
//  - scrolling sidebar pages, highlighted camera tool, top view map, Learning Mode guide
//
// These controls are saved in the scene (Tools > VR Photo Studio > Save Workspace Layout In Scene).
// At start-up the same code finds them there and only connects them to the studio.
[DefaultExecutionOrder(130)] // after the room, accessories and history
public class WorkspaceExtrasUI : MonoBehaviour
{
    [Tooltip("The layout and colours are saved in the scene, so they are not styled again when playing.")]
    public bool savedInScene;

    Canvas canvas;
    SidebarTabs tabs;
    CameraParameterController cam;
    RectTransform viewfinder;
    Button undoButton, redoButton;
    bool built;
    WorkspaceLayout layout;

    public static WorkspaceExtrasUI Instance { get; private set; }

    void Awake()
    {
        Instance = this;
        Build();
    }

    public void Build()
    {
        if (built) return;
        built = true;

        cam = FindAnyObjectByType<CameraParameterController>();
        tabs = FindAnyObjectByType<SidebarTabs>(FindObjectsInactive.Include);
        var anyText = tabs != null ? tabs.GetComponentInParent<Canvas>() : FindAnyObjectByType<Canvas>();
        canvas = anyText != null ? anyText.rootCanvas : null;
        if (canvas == null) { Debug.LogWarning("WorkspaceExtrasUI: no canvas."); return; }
        viewfinder = cam != null ? cam.viewfinderRect : null;
        var all = canvas.GetComponentsInChildren<RectTransform>(true);
        RectTransform Find(string n) => all.FirstOrDefault(t => t != null && t.name == n);

        // The theme is applied before the new controls are made (they come themed)
        if (!savedInScene)
        {
            UITheme.Apply(canvas.transform);
            UITheme.ApplySelectionColours(canvas.transform);
        }

        if (tabs != null) BuildSidebar(Find);
        if (viewfinder != null) BuildViewfinderBar(Find);

        // Panel sizes. This also shows the lesson panel in Learning Mode and hides it in Free Sandbox.
        if (viewfinder != null)
        {
            var map = BuildTopView();
            layout = SceneUI.Need<WorkspaceLayout>(gameObject);
            if (map != null) layout.Build(canvas, viewfinder, map, IsLearning);
        }

        if (IsLearning)
        {
            var left = Find("Panel_LeftSidebar");
            if (left != null) left.gameObject.AddComponent<LearningGuideUI>();
        }

        BuildGuideButton(Find);

        var history = StudioHistory.Instance;
        if (history != null) history.Changed += RefreshUndo;
        RefreshUndo();
        if (Application.isPlaying) StartCoroutine(AutoTour());
    }

    // ------------------------------------------------------------ guided tour
    static string TourKey => "VRPhotoStudio.TourSeen." + (IsLearning ? "Learning" : "Sandbox");
    static bool IsLearning => StudioSession.CurrentMode == StudioMode.Tutorial;

    System.Collections.IEnumerator AutoTour()
    {
        // First visit of each mode: show the tour once (Guide button shows it again)
        if (PlayerPrefs.GetInt(TourKey, 0) == 1) yield break;
        yield return new WaitForSecondsRealtime(0.8f);
        StartTour();
    }

    void BuildGuideButton(System.Func<string, RectTransform> Find)
    {
        var top = Find("Panel_TopBar");
        if (top == null) return;
        var b = UIKit.Button(top, "?  Guide", StartTour, UITheme.ButtonStyle.Secondary, 50, 140, "Btn_Guide", 20);
        if (SceneUI.Kept(b)) return;
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(176f, 0f);
        rt.sizeDelta = new Vector2(140f, 50f);
        var le = b.GetComponent<LayoutElement>();
        if (le != null) le.ignoreLayout = true;
    }

    RectTransform R(string n) => canvas == null ? null
        : canvas.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t != null && t.name == n);

    RectTransform[] Tab(string tab)
    {
        if (tabs == null) return new[] { R(tab) };
        int i = System.Array.FindIndex(tabs.tabs, t => t != null && t.name == tab);
        var page = i >= 0 && i < tabs.pages.Length && tabs.pages[i] != null ? tabs.pages[i].transform.parent as RectTransform : null;
        // The page may sit inside a scroll view: frame the visible scroll area
        var scroll = i >= 0 && tabs.pages[i] != null ? tabs.pages[i].GetComponentInParent<ScrollRect>(true) : null;
        return new[] { R(tab), scroll != null ? (RectTransform)scroll.transform : page };
    }

    GuidedTour.Step S(string title, string body, System.Func<RectTransform[]> targets = null, System.Action enter = null) =>
        new GuidedTour.Step { title = title, body = WebSupport.Text(body), targets = targets, onEnter = enter };

    public void StartTour()
    {
        PlayerPrefs.SetInt(TourKey, 1);
        PlayerPrefs.Save();
        if (ConfirmDialog.IsOpen) return;
        var steps = IsLearning ? LearningTour() : SandboxTour();
        GuidedTour.Show(steps, () => ShowTab("Tab_Camera"));
    }

    void ExpandCamPad()
    {
        var pad = R("ToolBar");
        var ui = pad != null ? pad.GetComponent<CameraPadUI>() : null;
        if (ui != null) ui.SetExpanded(true);
    }

    GuidedTour.Step ResizeStep() => S("Resize the panels",
        "Drag a grip like this one to make a panel bigger or smaller. The settings, the Top View map and the camera panel" +
        (IsLearning ? ", and this lesson panel," : "") + " each have one.\n<b>Double-click</b> a grip for the normal size.",
        () => layout != null ? layout.Handles.Take(1).ToArray() : null);

    GuidedTour.Step CamMoveStep() => S("Move the camera",
        "Hold an arrow here, or use the keyboard:\n<b>W / S</b>  forward / back\n<b>A / D</b>  left / right\n<b>Q / E</b>  down / up\nHold <b>Shift</b> to go faster. The button lights up while its key is pressed.",
        () => new[] { R("MovePad") }, ExpandCamPad);

    GuidedTour.Step CamAimStep() => S("Aim the camera",
        "<b>Drag</b> in the viewfinder to turn the camera left / right (pan) and up / down (tilt). The <b>arrow keys</b> do the same.\nDragging on a light or a model moves that instead.",
        () => new[] { viewfinder });

    GuidedTour.Step CamRollStep() => S("Roll (dutch angle)",
        "<b>Z</b> and <b>C</b> tip the picture sideways for a dramatic dutch angle.\n<b>Level</b> (or <b>X</b>) makes the horizon straight again.",
        () => new[] { R("RollRow") }, ExpandCamPad);

    GuidedTour.Step CamZoomStep() => S("Zoom and orbit",
        "<b>Mouse wheel</b> over the viewfinder zooms the lens (the focal length), like turning a zoom ring.\n<b>Alt + drag</b> swings the camera round the model while it keeps looking at it.",
        () => new[] { viewfinder });

    List<GuidedTour.Step> SandboxTour() => new List<GuidedTour.Step>
    {
        S("Welcome to the Free Sandbox",
          "A quick tour of the screen, one part at a time.\nPress Next (or Enter) to go on, Back to go back, or Skip tour."),
        S("Viewfinder",
          "This is what your camera sees. The photo you take is exactly this frame.\nClick a light or a model here to select it, then drag it to move it.",
          () => new[] { viewfinder }),
        S("Camera panel",
          "This panel moves and aims your camera. Everything works straight away: there is no tool to pick first.\nThe next steps show each part.",
          () => new[] { R("ToolBar") }, ExpandCamPad),
        CamMoveStep(), CamAimStep(), CamRollStep(), CamZoomStep(),
        S("Readout and quick buttons",
          "Shows the camera height, distance to the model, tilt, roll and lens.\n<b>Look at Model</b> points the camera at the face, <b>Focus</b> makes it sharp, <b>Reset View</b> puts the camera back to the start.",
          () => new[] { R("Txt_CamReadout"), R("Btn_Reset") }),
        S("Top View map",
          "The whole studio seen from above: lights (yellow), models (blue), accessories and the camera (white).\nClick an icon to select it, drag it to move it. The – button folds the map away.",
          () => new[] { R("TopViewMap") }),
        S("Undo, Redo, Reset All",
          "Undo or redo any change (Cmd/Ctrl + Z, Cmd/Ctrl + Shift + Z).\nReset All puts the whole studio back to the start. It asks you first.",
          () => new[] { R("UndoBar") }),
        S("Camera tab",
          "Focal length, aperture, shutter speed, ISO, white balance and focus: the same settings as a real camera.\nEvery tab has its own Reset button.",
          () => Tab("Tab_Camera"), () => ShowTab("Tab_Camera")),
        S("Lights tab",
          "Add lights and reflectors. Choose the modifier, power, colour temperature and gel, and where the light stands. You can rename each light.",
          () => Tab("Tab_Lights"), () => ShowTab("Tab_Lights")),
        S("Model tab",
          "Add up to 3 models. Turn them, pick a pose, set the height and change the skin, hair and clothes.",
          () => Tab("Tab_Model"), () => ShowTab("Tab_Model")),
        S("Studio tab",
          "Pick a studio look or backdrop, change its colour and distance, choose the floor and add accessories like a chair or flowers.",
          () => Tab("Tab_Studio"), () => ShowTab("Tab_Studio")),
        S("Exposure meter",
          "Tells you if the photo will be too dark (minus) or too bright (plus). Aim for 0 EV.",
          () => new[] { R("Txt_ExposureMeter") }, () => ShowTab("Tab_Camera")),
        S("Capture",
          "Takes the photo and saves it to your Desktop, then shows it for review.",
          () => new[] { R("Btn_Capture") }),
        ResizeStep(),
        S("That's it!",
          "Press Guide any time to see this tour again. Have fun shooting!",
          () => new[] { R("Btn_Guide") }),
    };

    RectTransform[] LessonMenu()
    {
        var panel = FindAnyObjectByType<TutorialPanelUI>(FindObjectsInactive.Include);
        var dd = panel != null && panel.lessonDropdown != null ? (RectTransform)panel.lessonDropdown.transform : R("Spn_ModuleOpt");
        return new[] { dd };
    }

    List<GuidedTour.Step> LearningTour()
    {
        var list = new List<GuidedTour.Step>
        {
            S("Welcome to Learning Mode",
              "Lessons teach classic portrait lighting, one small step at a time.\nThis short tour shows you where everything is."),
            S("Pick a lesson",
              "Open the Learning Module menu and choose a lesson. The lesson sets up the studio for you.",
              LessonMenu),
            S("Read the step",
              "During a lesson this panel tells you what to do. It shows a picture of the step (a diagram or the goal photo) and how close you are.",
              () => new[] { R("Panel_LeftSidebar") }),
            S("Follow the green glow",
              "Green glows show what to click. A green ring on the floor shows where a light should go: drag the light onto it in the viewfinder.",
              () => new[] { viewfinder }),
            CamMoveStep(), CamAimStep(), CamZoomStep(),
            S("Top View map",
              "Moving lights is often easier from above. Drag a light icon onto the green target here.",
              () => new[] { R("TopViewMap") }),
            S("Settings tabs",
              "Camera, Lights, Model and Studio settings. The tab you need for a step glows green.",
              () => Tab("Tab_Lights"), () => ShowTab("Tab_Lights")),
            S("Undo and Reset",
              "Made a mistake? Undo it, or press Restart in the left panel to begin the step again.",
              () => new[] { R("UndoBar") }, () => ShowTab("Tab_Camera")),
            S("Exposure and Capture",
              "Check the exposure meter (aim for 0 EV), then Capture the photo at the end of a lesson.",
              () => new[] { R("Txt_ExposureMeter"), R("Btn_Capture") }),
            ResizeStep(),
            S("Press Next when it turns green",
              "When a step is done its status turns green: press Next to go on. Press Guide (top left) to see this tour again.\nNow pick your first lesson from the Learning Module menu.",
              LessonMenu),
        };
        return list;
    }

    void OnDestroy()
    {
        if (StudioHistory.Instance != null) StudioHistory.Instance.Changed -= RefreshUndo;
    }

    // ------------------------------------------------------------ sidebar
    void BuildSidebar(System.Func<string, RectTransform> Find)
    {
        // Studio tab: copy of the Model tab button and a new page
        if (tabs.tabs.Length >= 3 && tabs.tabs.All(t => t.name != "Tab_Studio"))
        {
            var modelTab = tabs.tabs[tabs.tabs.Length - 1];
            var studioTab = Instantiate(modelTab, modelTab.transform.parent);
            studioTab.name = "Tab_Studio";
            studioTab.onClick = new Button.ButtonClickedEvent();
            UIKit.SetText(studioTab, "Studio");
            foreach (var t in tabs.tabs) foreach (var tmp in t.GetComponentsInChildren<TextMeshProUGUI>(true)) tmp.fontSize = Mathf.Min(tmp.fontSize, 20);

            var lastPage = tabs.pages[tabs.pages.Length - 1];
            var page = UIKit.Box("Panel_Studio", lastPage.transform.parent, UITheme.Surface);
            UIKit.Layout(page.gameObject, -1, -1, 1, 1);
            page.gameObject.AddComponent<StudioPanelUI>();
            page.gameObject.SetActive(false);

            tabs.tabs = tabs.tabs.Concat(new[] { studioTab }).ToArray();
            tabs.pages = tabs.pages.Concat(new[] { page.gameObject }).ToArray();
        }
        canvas.GetComponentInChildren<StudioPanelUI>(true)?.Build();

        // Reset buttons in the page titles
        ReplaceHeader(Find("Txt_CameraHeader"), "Camera Settings", "Camera", () =>
        {
            StudioHistory.Instance?.ResetToInitial(StudioState.Parts.Camera);
            Toast.Show("Camera reset");
        });
        ReplaceHeader(Find("Txt_LightsHeader"), "Lights", "Lights", () =>
        {
            StudioHistory.Instance?.ResetToInitial(StudioState.Parts.Lights);
            Toast.Show("Lights reset");
        });
        ReplaceHeader(Find("Txt_ModelsHeader"), "Models", "Models", () =>
        {
            StudioHistory.Instance?.ResetToInitial(StudioState.Parts.Models);
            Toast.Show("Models reset");
        });

        // Rename the selected light
        var lightPanel = FindAnyObjectByType<LightPanelUI>(FindObjectsInactive.Include);
        var lightTitle = Find("Txt_SelectedLight");
        if (lightPanel != null && lightTitle != null)
        {
            lightPanel.nameInput = UIKit.NameRow(lightTitle.parent, "LightName", "Name", null);
            if (!SceneUI.Kept(lightPanel.nameInput)) lightPanel.nameInput.transform.parent.SetSiblingIndex(lightTitle.GetSiblingIndex() + 1);
        }

        // Model name, height and appearance
        var modelPanel = FindAnyObjectByType<ModelPanelUI>(FindObjectsInactive.Include);
        var models = StudioModelManager.Instance;
        if (modelPanel != null && models != null)
        {
            var look = SceneUI.Need<ModelLookUI>(modelPanel.gameObject);
            look.Build(models, modelPanel.transform, Find("Txt_SelectedModel"), Find("Row_Facing"));
            var poseHeader = modelPanel.transform.Cast<Transform>().FirstOrDefault(t => t.name == "Text (TMP)");
            if (poseHeader != null && poseHeader.TryGetComponent(out TextMeshProUGUI ph)) ph.text = "Pose";
        }

        // Long pages scroll inside the sidebar
        for (int i = 0; i < tabs.pages.Length; i++)
            if (tabs.pages[i] != null && tabs.pages[i].GetComponentInParent<ScrollRect>(true) == null)
                tabs.pages[i] = UIKit.WrapInScroll(tabs.pages[i]);
    }

    static void ReplaceHeader(RectTransform oldHeader, string title, string name, UnityEngine.Events.UnityAction reset)
    {
        if (oldHeader == null) return;
        // The new title has the same name as the old one and stands in a row of its own
        if (oldHeader.parent.name == "Row_" + name + "Header") oldHeader = (RectTransform)oldHeader.parent;
        var btn = UIKit.HeaderWithButton(oldHeader.parent, title, "Reset", reset, name);
        if (SceneUI.Kept(btn)) return;
        btn.transform.parent.SetSiblingIndex(oldHeader.GetSiblingIndex());
        oldHeader.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------ top view map
    /// <summary>Makes the Top View map. WorkspaceLayout decides where it goes and how big it is.</summary>
    TopViewMap BuildTopView()
    {
        var area = viewfinder.parent as RectTransform;
        if (area == null) return null;
        if (area.name == "ViewfinderHolder") area = area.parent as RectTransform; // saved in the scene
        else
        {
            var holder = UIKit.Rect("ViewfinderHolder", area);
            UIKit.Stretch(holder);
            holder.SetSiblingIndex(viewfinder.GetSiblingIndex());
            viewfinder.SetParent(holder, false);
            if (viewfinder.TryGetComponent(out AspectRatioFitter fitter)) { fitter.enabled = false; fitter.enabled = true; }
        }

        // Saved in the scene it may be on the viewfinder already
        var saved = canvas.GetComponentInChildren<TopViewMap>(true);
        var mapRt = UIKit.Rect("TopViewMap", saved != null ? saved.transform.parent : area);
        var map = SceneUI.Need<TopViewMap>(mapRt.gameObject);
        map.Build(this);
        return map;
    }

    // ------------------------------------------------------------ viewfinder bar
    void BuildViewfinderBar(System.Func<string, RectTransform> Find)
    {
        var bar = UIKit.Box("UndoBar", viewfinder, new Color(UITheme.Panel.r, UITheme.Panel.g, UITheme.Panel.b, 0.88f));
        UIKit.Place(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -12), new Vector2(380, 52));
        bool saved = bar.TryGetComponent(out HorizontalLayoutGroup h);
        if (!saved) h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
        if (!saved) h.padding = new RectOffset(8, 8, 8, 8);
        if (!saved) h.spacing = 8;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        undoButton = UIKit.Button(bar.transform, "Undo", () => StudioHistory.Instance?.Undo(), UITheme.ButtonStyle.Secondary, 36, 104, "Btn_Undo", 16);
        redoButton = UIKit.Button(bar.transform, "Redo", () => StudioHistory.Instance?.Redo(), UITheme.ButtonStyle.Secondary, 36, 104, "Btn_Redo", 16);
        var sep = UIKit.Box("Separator", bar.transform, UITheme.Border, false);
        UIKit.Layout(sep.gameObject, -1, 2, 0);
        UIKit.Button(bar.transform, "Reset All", AskResetAll, UITheme.ButtonStyle.Danger, 36, 120, "Btn_ResetAll", 16);

        // Camera panel: move pad, roll, readout, Look at Model / Focus / Reset View
        var toolbar = Find("ToolBar");
        if (toolbar != null && cam != null) SceneUI.Need<CameraPadUI>(toolbar.gameObject).Build(cam, toolbar);
    }

    void AskResetAll()
    {
        var tutorial = TutorialManager.Instance;
        bool lesson = tutorial != null && tutorial.Lesson != null;
        ConfirmDialog.Show("Reset everything?",
            lesson
                ? "This restarts the lesson and puts the studio back to how the lesson set it up."
                : "This puts the camera, lights, models and studio back to how they were when you opened the workspace.\nYou can still press Undo afterwards.",
            "Reset All", () =>
            {
                if (lesson) tutorial.RestartLesson();
                else StudioHistory.Instance?.ResetToInitial(StudioState.Parts.All);
                Toast.Show("Studio reset");
            });
    }

    void RefreshUndo()
    {
        var h = StudioHistory.Instance;
        if (undoButton != null) undoButton.interactable = h != null && h.CanUndo;
        if (redoButton != null) redoButton.interactable = h != null && h.CanRedo;
    }

    void Update()
    {
        // History can change without an event (first change after a quiet period)
        RefreshUndo();
    }

    /// <summary>Open a sidebar tab by name (used by the top view map).</summary>
    public void ShowTab(string tabName)
    {
        if (tabs == null) return;
        for (int i = 0; i < tabs.tabs.Length; i++)
            if (tabs.tabs[i] != null && tabs.tabs[i].name == tabName) { tabs.Show(i); return; }
    }

    public CameraParameterController Cam => cam;
}
