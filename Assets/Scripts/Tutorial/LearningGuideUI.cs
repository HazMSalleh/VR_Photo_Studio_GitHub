using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Learning Mode help for first-time users:
//  (the step-by-step guided tour of the screen is GuidedTour, started by WorkspaceExtrasUI)
//  - lesson buttons in the left panel while no lesson is running
//  - a picture for every step: a top-down diagram of where things go (with the target in
//    green), the control to use, and a "goal photo" of the finished lesson
public class LearningGuideUI : MonoBehaviour
{
    const float PictureHeight = 292f;

    TutorialManager manager;
    TutorialPanelUI panel;
    RectTransform guideRoot, pickerRoot, pictureRoot, diagramView, goalView;
    StepDiagram diagram;
    RawImage goalImage;
    AspectRatioFitter goalAspect;
    TextMeshProUGUI pathText, captionText, goalNote;
    RectTransform sliderMock, sliderKnob, sliderTarget;
    TextMeshProUGUI sliderNow, sliderGoal;
    List<Button> viewButtons;
    bool showGoal;
    TutorialLesson lastLesson;
    int lastStep = -2;

    void Awake()
    {
        manager = TutorialManager.Instance ?? FindAnyObjectByType<TutorialManager>();
        panel = GetComponent<TutorialPanelUI>();
        if (manager == null || panel == null) { enabled = false; return; }

        // Make room above the Back / Next buttons for the picture
        panel.controlsHeight += PictureHeight + 10f;

        BuildLeftPanel();
        manager.Changed += OnLessonChanged;
        OnLessonChanged();
    }

    void OnDestroy()
    {
        if (manager != null) manager.Changed -= OnLessonChanged;
    }

    // ------------------------------------------------------------ left panel
    void BuildLeftPanel()
    {
        guideRoot = UIKit.Rect("LearningGuide", transform);
        guideRoot.anchorMin = new Vector2(0, 0); guideRoot.anchorMax = new Vector2(1, 0); guideRoot.pivot = new Vector2(0.5f, 0);
        guideRoot.sizeDelta = new Vector2(-40, PictureHeight);
        guideRoot.anchoredPosition = new Vector2(0, 20 + (panel.controlsHeight - PictureHeight - 10f) + 10f);

        // ---- no lesson running: lessons are chosen from the Learning Module menu (top right)
        pickerRoot = UIKit.Rect("LessonPicker", guideRoot);
        UIKit.Stretch(pickerRoot);

        // ---- step picture (lesson running)
        pictureRoot = UIKit.Rect("StepPicture", guideRoot);
        UIKit.Stretch(pictureRoot);
        var pv = UIKit.VBox(pictureRoot, 6);
        pv.childAlignment = TextAnchor.UpperCenter;
        viewButtons = UIKit.Segmented(pictureRoot, "PictureView", new[] { "Step diagram", "Goal photo" }, i => { showGoal = i == 1; RefreshPicture(); }, 30, 0, 14);

        var frame = UIKit.Box("PictureFrame", pictureRoot, new Color(0.06f, 0.065f, 0.075f, 1f));
        UIKit.Layout(frame.gameObject, 190);
        frame.gameObject.AddComponent<RectMask2D>();

        diagramView = UIKit.Rect("Diagram", frame.transform);
        UIKit.Stretch(diagramView, new Vector2(4, 4), new Vector2(-4, -4));
        diagram = diagramView.gameObject.AddComponent<StepDiagram>();
        diagram.Init(manager);

        goalView = UIKit.Rect("Goal", frame.transform);
        UIKit.Stretch(goalView, new Vector2(4, 4), new Vector2(-4, -4));
        var holder = UIKit.Rect("GoalImage", goalView);
        UIKit.Stretch(holder);
        goalImage = holder.gameObject.AddComponent<RawImage>();
        goalImage.raycastTarget = false;
        goalAspect = holder.gameObject.AddComponent<AspectRatioFitter>();
        goalAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        goalAspect.aspectRatio = 16f / 9f;
        goalNote = UIKit.Label(goalView, "What the finished lesson looks like", 13, Color.white, TextAlignmentOptions.BottomLeft, false, "Txt_GoalNote");
        UIKit.Stretch(goalNote.rectTransform, new Vector2(8, 4), new Vector2(-8, 0));

        // Caption: which control to use
        pathText = UIKit.Label(pictureRoot, "", 14, UITheme.TextDim, TextAlignmentOptions.MidlineLeft, false, "Txt_PicturePath");
        UIKit.Layout(pathText.gameObject, 18);
        captionText = UIKit.Label(pictureRoot, "", 17, UITheme.Text, TextAlignmentOptions.MidlineLeft, true, "Txt_PictureCaption");
        UIKit.Layout(captionText.gameObject, 22);

        // Mock slider: where the value is now and where it should go
        sliderMock = UIKit.Rect("SliderMock", pictureRoot);
        UIKit.Layout(sliderMock.gameObject, 34);
        var track = UIKit.Box("Track", sliderMock, UITheme.Track);
        track.rectTransform.anchorMin = new Vector2(0, 0.62f); track.rectTransform.anchorMax = new Vector2(1, 0.82f);
        track.rectTransform.offsetMin = track.rectTransform.offsetMax = Vector2.zero;
        sliderTarget = UIKit.Box("Target", sliderMock, UITheme.Success, false).rectTransform;
        sliderTarget.anchorMin = sliderTarget.anchorMax = new Vector2(0, 0.72f);
        sliderTarget.sizeDelta = new Vector2(6, 22);
        sliderKnob = UIKit.Box("Now", sliderMock, Color.white, false).rectTransform;
        sliderKnob.GetComponent<Image>().sprite = UITheme.Circle;
        sliderKnob.anchorMin = sliderKnob.anchorMax = new Vector2(0, 0.72f);
        sliderKnob.sizeDelta = new Vector2(16, 16);
        sliderNow = UIKit.Label(sliderMock, "", 13, UITheme.Text, TextAlignmentOptions.BottomLeft, false, "Txt_Now");
        UIKit.Stretch(sliderNow.rectTransform, Vector2.zero, new Vector2(0, -22));
        sliderGoal = UIKit.Label(sliderMock, "", 13, UITheme.Success, TextAlignmentOptions.BottomRight, true, "Txt_Goal");
        UIKit.Stretch(sliderGoal.rectTransform, Vector2.zero, new Vector2(0, -22));
    }

    void OnLessonChanged()
    {
        bool running = manager.Lesson != null && !manager.Completed;
        pickerRoot.gameObject.SetActive(manager.Lesson == null);
        pictureRoot.gameObject.SetActive(manager.Lesson != null);

        if (manager.Lesson != null && manager.Lesson != lastLesson)
        {
            // New lesson: take its goal photo
            lastLesson = manager.Lesson;
            var tex = manager.RenderGoalPhoto();
            goalImage.texture = tex;
            if (tex != null) goalAspect.aspectRatio = (float)tex.width / tex.height;
        }
        if (manager.Lesson == null) lastLesson = null;

        if (manager.StepIndex != lastStep)
        {
            lastStep = manager.StepIndex;
            // Information steps show the goal; steps with something to do show the diagram
            var step = manager.Step;
            showGoal = manager.Completed || (step != null && step.IsInfo && !step.hasLightTarget);
        }
        if (!running && manager.Completed) showGoal = true;
        RefreshPicture();
    }

    void RefreshPicture()
    {
        UIKit.Highlight(viewButtons, showGoal ? 1 : 0, UITheme.ButtonStyle.Ghost);
        diagramView.gameObject.SetActive(!showGoal);
        goalView.gameObject.SetActive(showGoal);
        UpdateCaption();
    }

    void Update()
    {
        if (manager != null && manager.Lesson != null) UpdateCaption();
    }

    void UpdateCaption()
    {
        var step = manager.Step;
        if (manager.Completed || step == null)
        {
            pathText.text = manager.Completed ? "Lesson complete" : "";
            captionText.text = manager.Completed ? "Compare your photo with the goal" : "";
            sliderMock.gameObject.SetActive(false);
            return;
        }

        string path = step.controlPath;
        string caption = step.pictureIcon;
        if (string.IsNullOrEmpty(path) && step.hasLightTarget)
        {
            path = "Viewfinder  or  Top View map";
            caption = $"Drag the {step.glowLightRole} onto the green ring";
        }
        else if (step.hasLightTarget && string.IsNullOrEmpty(caption))
            caption = $"{step.glowLightRole} light: {step.targetHeight:0.0} m high";
        if (step.IsInfo) { path = "Read, look at the photo, then press Next"; caption = step.title; }
        pathText.text = path ?? "";
        captionText.text = caption ?? "";

        bool hasSlider = step.controlMax > step.controlMin && step.controlValue != null;
        sliderMock.gameObject.SetActive(hasSlider);
        if (!hasSlider) return;
        float now = step.controlValue(manager);
        float tNow = Mathf.InverseLerp(step.controlMin, step.controlMax, now);
        float tGoal = Mathf.InverseLerp(step.controlMin, step.controlMax, step.controlTarget);
        sliderKnob.anchorMin = sliderKnob.anchorMax = new Vector2(tNow, 0.72f);
        sliderTarget.anchorMin = sliderTarget.anchorMax = new Vector2(tGoal, 0.72f);
        sliderKnob.anchoredPosition = sliderTarget.anchoredPosition = Vector2.zero;
        sliderNow.text = "Now " + Format(now, step.controlUnit);
        sliderGoal.text = "Target " + Format(step.controlTarget, step.controlUnit);
        sliderTarget.GetComponent<Image>().color = manager.StepSatisfied ? UITheme.Success : new Color(UITheme.Success.r, UITheme.Success.g, UITheme.Success.b, 0.55f + 0.45f * Mathf.Sin(Time.time * 5f));
    }

    static string Format(float v, string unit) => unit switch
    {
        "m" => v.ToString("0.0") + " m",
        "mm" => Mathf.RoundToInt(v) + " mm",
        "%" => Mathf.RoundToInt(v) + "%",
        "°" => ModelPanelUI.FormatFacing(v),
        _ => v.ToString("0.#") + " " + unit,
    };
}
