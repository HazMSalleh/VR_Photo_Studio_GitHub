using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Step-by-step tour of the screen: dims everything except one part, puts a bright frame
// around it and explains it in a small bubble (Back / Next / Skip). One idea per step.
// Keys: Enter or Right arrow = Next, Left arrow = Back, Esc = Skip.
public class GuidedTour : MonoBehaviour
{
    public class Step
    {
        public string title, body;
        /// <summary>Parts to frame (their combined rectangle). None = bubble in the centre.</summary>
        public Func<RectTransform[]> targets;
        /// <summary>Runs before the step is shown (e.g. open a tab).</summary>
        public Action onEnter;
        /// <summary>Optional extra button on this step (e.g. "Start Lesson 1").</summary>
        public string actionLabel;
        public Action action;
    }

    public static GuidedTour Current { get; private set; }
    public static bool IsOpen => Current != null;

    List<Step> steps;
    int index;
    Action onFinish;
    RectTransform root, frame, bubble;
    readonly Image[] shades = new Image[4];
    readonly Image[] frameEdges = new Image[4];
    TextMeshProUGUI titleText, bodyText, counterText;
    Button backButton, nextButton, actionButton;
    TextMeshProUGUI nextLabel, actionLabel;
    Rect hole;
    float shownAt;

    const float Pad = 8f, BubbleWidth = 400f, Gap = 18f;
    static readonly Color Shade = new Color(0.01f, 0.01f, 0.02f, 0.74f);

    public static GuidedTour Show(List<Step> steps, Action onFinish = null)
    {
        if (Current != null) Current.Close(false);
        var go = new GameObject("GuidedTour", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var tour = go.AddComponent<GuidedTour>();
        tour.steps = steps;
        tour.onFinish = onFinish;
        tour.Build();
        Current = tour;
        tour.Go(0);
        return tour;
    }

    void Build()
    {
        root = (RectTransform)transform;
        // Catches clicks everywhere so the studio is not changed by accident during the tour
        var blocker = UIKit.Box("Blocker", root, new Color(0, 0, 0, 0.001f), false);
        UIKit.Stretch(blocker.rectTransform);
        for (int i = 0; i < 4; i++)
        {
            shades[i] = UIKit.Box("Shade" + i, root, Shade, false);
            var rt = shades[i].rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        frame = UIKit.Rect("Frame", root);
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
        // Four 3 px lines along the edges
        var edges = new[] { (new Vector2(0, 1), new Vector2(1, 1)), (new Vector2(0, 0), new Vector2(1, 0)), (new Vector2(0, 0), new Vector2(0, 1)), (new Vector2(1, 0), new Vector2(1, 1)) };
        for (int i = 0; i < 4; i++)
        {
            var e = UIKit.Box("Edge" + i, frame, UITheme.Accent, false);
            e.raycastTarget = false;
            var rt = e.rectTransform;
            rt.anchorMin = edges[i].Item1; rt.anchorMax = edges[i].Item2;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = i < 2 ? new Vector2(6, 3) : new Vector2(3, 6);
            frameEdges[i] = e;
        }

        var b = UIKit.Box("Bubble", root, UITheme.Surface);
        bubble = b.rectTransform;
        bubble.anchorMin = bubble.anchorMax = new Vector2(0.5f, 0.5f);
        bubble.pivot = new Vector2(0.5f, 0.5f);
        var outline = b.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(UITheme.Accent.r, UITheme.Accent.g, UITheme.Accent.b, 0.6f);
        outline.effectDistance = new Vector2(2, -2);
        var v = b.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(22, 22, 18, 18);
        v.spacing = 10;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true; v.childForceExpandHeight = false;
        var fit = b.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        bubble.sizeDelta = new Vector2(BubbleWidth, 200);

        counterText = UIKit.Label(bubble, "", 14, UITheme.Accent, TextAlignmentOptions.MidlineLeft, true, "Txt_TourCounter");
        counterText.characterSpacing = 1;
        titleText = UIKit.Label(bubble, "", 24, UITheme.Text, TextAlignmentOptions.TopLeft, true, "Txt_TourTitle");
        bodyText = UIKit.Label(bubble, "", 18, UITheme.TextDim, TextAlignmentOptions.TopLeft, false, "Txt_TourBody");
        foreach (var t in new[] { counterText, titleText, bodyText }) t.textWrappingMode = TextWrappingModes.Normal;

        var row = UIKit.HRow("Row_TourButtons", bubble, 44, 8);
        UIKit.Button(row, "Skip tour", () => Close(true), UITheme.ButtonStyle.Ghost, 40, 110, "Btn_TourSkip", 15);
        UIKit.Rect("Flex", row).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        backButton = UIKit.Button(row, "Back", () => Go(index - 1), UITheme.ButtonStyle.Secondary, 40, 90, "Btn_TourBack", 16);
        nextButton = UIKit.Button(row, "Next", Next, UITheme.ButtonStyle.Primary, 40, 110, "Btn_TourNext", 16);
        nextLabel = nextButton.GetComponentInChildren<TextMeshProUGUI>();
        actionButton = UIKit.Button(bubble, "", () => { var a = steps[index].action; Close(true); a?.Invoke(); }, UITheme.ButtonStyle.Primary, 44, -1, "Btn_TourAction", 17);
        actionLabel = actionButton.GetComponentInChildren<TextMeshProUGUI>();
    }

    void Next()
    {
        if (index >= steps.Count - 1) Close(true);
        else Go(index + 1);
    }

    void Go(int i)
    {
        index = Mathf.Clamp(i, 0, steps.Count - 1);
        var s = steps[index];
        s.onEnter?.Invoke();
        counterText.text = $"{index + 1} of {steps.Count}";
        titleText.text = s.title;
        bodyText.text = s.body;
        backButton.interactable = index > 0;
        nextLabel.text = index == steps.Count - 1 ? "Finish" : "Next";
        actionButton.gameObject.SetActive(!string.IsNullOrEmpty(s.actionLabel));
        if (actionLabel != null) actionLabel.text = s.actionLabel ?? "";
        shownAt = Time.unscaledTime;
        Canvas.ForceUpdateCanvases();
        Layout();
    }

    void LateUpdate()
    {
        // Keep following the target (panels can move or resize), and pulse the frame
        Layout();
        float k = 0.6f + 0.4f * Mathf.Sin((Time.unscaledTime - shownAt) * 4f);
        var c = UITheme.Accent; c.a = k;
        foreach (var e in frameEdges) e.color = c;

        if (Input.GetKeyDown(KeyCode.Escape)) Close(true);
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.RightArrow)) Next();
        else if (Input.GetKeyDown(KeyCode.LeftArrow) && index > 0) Go(index - 1);
    }

    void Layout()
    {
        if (steps == null || steps.Count == 0) return;
        Vector2 size = root.rect.size;
        bool any = TargetRect(steps[index], out hole);
        if (!any) hole = new Rect(0, 0, 0, 0);

        // Four shades around the hole (or one covering everything)
        float l = -size.x / 2f, r = size.x / 2f, bot = -size.y / 2f, top = size.y / 2f;
        if (!any)
        {
            SetBox(shades[0], new Rect(l, bot, size.x, size.y));
            for (int i = 1; i < 4; i++) shades[i].enabled = false;
            frame.gameObject.SetActive(false);
        }
        else
        {
            for (int i = 0; i < 4; i++) shades[i].enabled = true;
            SetBox(shades[0], Rect.MinMaxRect(l, hole.yMax, r, top));          // above
            SetBox(shades[1], Rect.MinMaxRect(l, bot, r, hole.yMin));          // below
            SetBox(shades[2], Rect.MinMaxRect(l, hole.yMin, hole.xMin, hole.yMax)); // left
            SetBox(shades[3], Rect.MinMaxRect(hole.xMax, hole.yMin, r, hole.yMax)); // right
            frame.gameObject.SetActive(true);
            frame.anchoredPosition = hole.center;
            frame.sizeDelta = hole.size + new Vector2(6, 6);
        }
        PlaceBubble(any, size);
    }

    static void SetBox(Image img, Rect r)
    {
        var rt = img.rectTransform;
        rt.anchoredPosition = r.center;
        rt.sizeDelta = new Vector2(Mathf.Max(0, r.width), Mathf.Max(0, r.height));
    }

    void PlaceBubble(bool any, Vector2 screen)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(bubble);
        Vector2 bs = bubble.rect.size;
        Vector2 pos;
        if (!any) pos = Vector2.zero;
        else
        {
            float halfW = screen.x / 2f, halfH = screen.y / 2f;
            // Try right, left, below, above; pick the first that fits
            var options = new[]
            {
                new Vector2(hole.xMax + Gap + bs.x / 2f, hole.center.y),
                new Vector2(hole.xMin - Gap - bs.x / 2f, hole.center.y),
                new Vector2(hole.center.x, hole.yMin - Gap - bs.y / 2f),
                new Vector2(hole.center.x, hole.yMax + Gap + bs.y / 2f),
            };
            pos = options[0];
            bool found = false;
            for (int k = 0; k < options.Length; k++)
            {
                var o = options[k];
                // Below / above may slide sideways to stay on screen (e.g. a menu in a corner)
                if (k >= 2) o.x = Mathf.Clamp(o.x, -halfW + bs.x / 2f + 10, halfW - bs.x / 2f - 10);
                if (o.x - bs.x / 2f >= -halfW + 10 && o.x + bs.x / 2f <= halfW - 10 && o.y - bs.y / 2f >= -halfH + 10 && o.y + bs.y / 2f <= halfH - 10)
                { pos = o; found = true; break; }
            }
            if (!found) pos = new Vector2(0, -halfH + bs.y / 2f + 30); // large targets: bottom centre
            pos.x = Mathf.Clamp(pos.x, -halfW + bs.x / 2f + 10, halfW - bs.x / 2f - 10);
            pos.y = Mathf.Clamp(pos.y, -halfH + bs.y / 2f + 10, halfH - bs.y / 2f - 10);
        }
        bubble.anchoredPosition = pos;
        bubble.SetAsLastSibling();
    }

    bool TargetRect(Step s, out Rect r)
    {
        r = default;
        var targets = s.targets?.Invoke();
        if (targets == null) return false;
        bool any = false;
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        var corners = new Vector3[4];
        foreach (var t in targets)
        {
            if (t == null || !t.gameObject.activeInHierarchy) continue;
            t.GetWorldCorners(corners);
            var canvas = t.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            foreach (var c in corners)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, c);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out var local);
                min = Vector2.Min(min, local); max = Vector2.Max(max, local);
                any = true;
            }
        }
        if (!any) return false;
        r = Rect.MinMaxRect(min.x - Pad, min.y - Pad, max.x + Pad, max.y + Pad);
        return true;
    }

    public void Close(bool finished)
    {
        if (Current == this) Current = null;
        Destroy(gameObject);
        if (finished) onFinish?.Invoke();
    }
}
