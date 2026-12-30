using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Learning Mode UI: the lesson menu in the top bar, the step text in the left panel,
// live feedback, Back / Next / Restart, and a green outline on the control to use.
public class TutorialPanelUI : MonoBehaviour
{
    public TutorialManager manager;
    public TMP_Dropdown lessonDropdown;
    public TextMeshProUGUI instructionText;
    public GameObject controlsRoot;
    public TextMeshProUGUI statusText;
    public Button backButton;
    public Button nextButton;
    public TextMeshProUGUI nextButtonText;
    public Button restartButton;
    [Tooltip("Space kept free under the instruction text for the controls.")]
    public float controlsHeight = 210f;

    public Color glowColor = new Color(0.25f, 1f, 0.45f, 1f);
    public Color doneColor = new Color(0.45f, 0.9f, 0.55f);
    public Color hintColor = new Color(1f, 0.85f, 0.4f);

    const string ChooseLesson = "Choose a lesson...";

    Canvas canvas;
    SidebarTabs tabs;
    readonly Dictionary<string, RectTransform> uiByName = new Dictionary<string, RectTransform>();
    readonly List<RectTransform> frames = new List<RectTransform>();

    IEnumerator Start()
    {
        if (manager == null) manager = TutorialManager.Instance;
        bool tutorial = StudioSession.CurrentMode == StudioMode.Tutorial;
        if (controlsRoot != null) controlsRoot.SetActive(tutorial);
        if (!tutorial || manager == null) { enabled = false; yield break; }

        canvas = GetComponentInParent<Canvas>().rootCanvas;
        tabs = FindAnyObjectByType<SidebarTabs>();
        foreach (var rt in canvas.GetComponentsInChildren<RectTransform>(true))
            if (!uiByName.ContainsKey(rt.name)) uiByName[rt.name] = rt;

        if (instructionText != null)
        {
            instructionText.fontStyle = FontStyles.Normal; // bold is kept for headings in the text
            // The panel can be made narrower: long steps then use smaller text instead of running into the picture
            instructionText.fontSizeMax = instructionText.fontSize;
            instructionText.fontSizeMin = 13f;
            instructionText.enableAutoSizing = true;
            var r = instructionText.rectTransform;
            r.offsetMin = new Vector2(r.offsetMin.x, controlsHeight + 24f);
        }

        if (lessonDropdown != null)
        {
            lessonDropdown.ClearOptions();
            lessonDropdown.AddOptions(new List<string> { ChooseLesson }.Concat(manager.Lessons.Select(l => l.name)).ToList());
            lessonDropdown.SetValueWithoutNotify(0);
            lessonDropdown.onValueChanged.AddListener(i =>
            {
                if (i <= 0) manager.StopLesson(); else manager.StartLesson(i - 1);
            });
        }

        backButton?.onClick.AddListener(manager.PreviousStep);
        nextButton?.onClick.AddListener(manager.NextStep);
        restartButton?.onClick.AddListener(manager.RestartLesson);

        manager.Changed += Refresh;
        yield return null; // let WorkspaceModeController write its text first
        Refresh();
    }

    void OnDestroy()
    {
        if (manager != null) manager.Changed -= Refresh;
    }

    // ------------------------------------------------------------ text
    void Refresh()
    {
        if (manager == null) return;
        var lesson = manager.Lesson;

        if (lesson == null)
        {
            if (instructionText != null)
                instructionText.text = "<b>Learning Mode</b>\n\nEach lesson sets up the studio for you and guides you step by step.\n\n" +
                    "• Pick a lesson from the <b>Learning Module</b> menu at the top right.\n" +
                    "• Do what the step says. <color=#3FB868>Green glows</color> show what to click and where things go.\n" +
                    "• When the status turns green, press <b>Next</b>.\n\n" +
                    "Press <b>? Guide</b> for a tour of the screen.";
        }
        else if (manager.Completed)
        {
            if (instructionText != null)
                instructionText.text = $"<b>{lesson.name}</b>\n\n<b>Lesson complete!</b>\n\n{lesson.completeText}\n\nPress Restart to try again, or choose another lesson from the Learning Module menu.";
        }
        else
        {
            var step = manager.Step;
            if (instructionText != null)
                instructionText.text = $"<b>{lesson.name}</b>\nStep {manager.StepIndex + 1} of {lesson.steps.Count}\n\n<b>{step.title}</b>\n{step.text}";
        }

        // Keep the menu in step when a lesson starts from code (e.g. Restart)
        if (lessonDropdown != null) lessonDropdown.SetValueWithoutNotify(lesson == null ? 0 : manager.Lessons.IndexOf(lesson) + 1);

        bool running = lesson != null;
        if (backButton != null) { backButton.gameObject.SetActive(running); backButton.interactable = running && manager.StepIndex > 0; }
        if (restartButton != null) restartButton.gameObject.SetActive(running);
        if (nextButton != null)
        {
            nextButton.gameObject.SetActive(running);
            nextButton.interactable = running && !manager.Completed;
        }
        if (nextButtonText != null) nextButtonText.text = "Next";
    }

    void Update()
    {
        var step = manager != null ? manager.Step : null;

        if (statusText != null)
        {
            if (step == null) statusText.text = manager != null && manager.Completed ? "Well done!" : "";
            else if (step.IsInfo) statusText.text = "Press Next when you are ready.";
            else if (manager.StepSatisfied) statusText.text = "Done! Press Next to continue.";
            else statusText.text = manager.Feedback;
            statusText.color = step == null || manager.StepSatisfied ? doneColor : hintColor;
        }

        UpdateFrames(step);
    }

    // ------------------------------------------------------------ green outline on UI
    void UpdateFrames(TutorialStep step)
    {
        var targets = new List<RectTransform>();
        // Target reached: point the learner at Next instead of the control
        if (step != null && manager.StepSatisfied && nextButton != null)
            targets.Add((RectTransform)nextButton.transform);
        else if (step != null && step.uiTargets != null)
        {
            foreach (var name in step.uiTargets)
            {
                if (!uiByName.TryGetValue(name, out var rt) || rt == null) continue;
                // A control on a hidden sidebar page: point at its tab instead
                var tab = TabFor(rt);
                if (tab != null) { if (!targets.Contains(tab)) targets.Add(tab); }
                else if (rt.gameObject.activeInHierarchy) targets.Add(rt);
            }
        }

        if (targets.Count > 0 && (step != lastScrolledStep || targets[0] != lastScrolledTarget))
        {
            lastScrolledStep = step;
            lastScrolledTarget = targets[0];
            ScrollIntoView(targets[0]);
        }

        while (frames.Count < targets.Count) frames.Add(NewFrame());
        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 5f);
        for (int i = 0; i < frames.Count; i++)
        {
            bool on = i < targets.Count;
            frames[i].gameObject.SetActive(on);
            if (!on) continue;
            Fit(frames[i], targets[i]);
            foreach (var img in frames[i].GetComponentsInChildren<Image>())
                img.color = new Color(glowColor.r, glowColor.g, glowColor.b, pulse);
        }
    }

    TutorialStep lastScrolledStep;
    RectTransform lastScrolledTarget;

    // Controls on long sidebar pages may be scrolled out of sight: bring the first target into view
    static void ScrollIntoView(RectTransform target)
    {
        var scroll = target.GetComponentInParent<ScrollRect>();
        if (scroll == null || scroll.content == null || scroll.viewport == null) return;
        Canvas.ForceUpdateCanvases();
        var content = scroll.content;
        float contentH = content.rect.height, viewH = scroll.viewport.rect.height;
        if (contentH <= viewH) return;
        // Target's top, measured down from the top of the content
        Vector3 top = content.InverseTransformPoint(target.TransformPoint(new Vector3(0, target.rect.yMax, 0)));
        float fromTop = content.rect.yMax - top.y;
        float y = Mathf.Clamp(fromTop - 40f, 0f, contentH - viewH);
        scroll.verticalNormalizedPosition = 1f - y / (contentH - viewH);
    }

    RectTransform TabFor(RectTransform rt)
    {
        if (tabs == null || tabs.pages == null) return null;
        for (int i = 0; i < tabs.pages.Length; i++)
        {
            var page = tabs.pages[i];
            if (page != null && !page.activeSelf && rt.IsChildOf(page.transform) && i < tabs.tabs.Length)
                return (RectTransform)tabs.tabs[i].transform;
        }
        return null;
    }

    RectTransform NewFrame()
    {
        var go = new GameObject("TutorialUIGlow", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(canvas.transform, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        const float w = 4f;
        Edge(rt, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, w));  // top
        Edge(rt, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, w));  // bottom
        Edge(rt, new Vector2(0, 0), new Vector2(0, 1), new Vector2(w, 0));  // left
        Edge(rt, new Vector2(1, 0), new Vector2(1, 1), new Vector2(w, 0));  // right
        return rt;
    }

    static void Edge(RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 size)
    {
        var go = new GameObject("Edge", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;
        go.GetComponent<Image>().raycastTarget = false;
    }

    void Fit(RectTransform frame, RectTransform target)
    {
        frame.SetAsLastSibling();
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        var parent = (RectTransform)frame.parent;
        Vector3 min = parent.InverseTransformPoint(corners[0]);
        Vector3 max = parent.InverseTransformPoint(corners[2]);
        const float pad = 6f;
        frame.localPosition = (min + max) / 2f;
        frame.sizeDelta = new Vector2(max.x - min.x + pad * 2f, max.y - min.y + pad * 2f);
        frame.localRotation = Quaternion.identity;
        frame.localScale = Vector3.one;
    }
}
