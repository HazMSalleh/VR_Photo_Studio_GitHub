using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Live top-down lighting diagram for the current lesson step, like the diagrams in photography
// books: the model in the middle, the camera at the bottom, the lights around, and the target
// position (green ring), facing (green arrow) and the path to it.
public class StepDiagram : MonoBehaviour
{
    TutorialManager manager;
    RectTransform area;
    readonly List<Image> images = new List<Image>();
    readonly List<TextMeshProUGUI> labels = new List<TextMeshProUGUI>();
    int usedImages, usedLabels;
    Vector2 center;
    float scale;

    static readonly Color LightColor = UITheme.Hex(0xFFC857), ModelColor = UITheme.Hex(0x5AB0FF), Green = UITheme.Success;

    public void Init(TutorialManager m)
    {
        manager = m;
        area = (RectTransform)transform;
    }

    void LateUpdate()
    {
        if (manager == null || manager.Lesson == null) return;
        usedImages = usedLabels = 0;

        var lights = manager.Lights;
        var models = manager.Models;
        Vector3 subject = lights != null ? lights.SubjectFloorPoint : Vector3.zero;
        // About 7 m wide, model a little above the middle, camera side at the bottom
        var r = area.rect;
        scale = Mathf.Min(r.width / 7.2f, r.height / 5.6f);
        center = new Vector2(-subject.x, -subject.z - 0.5f);

        float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 4f);
        var step = manager.Step;

        // Floor grid and backdrop
        for (int i = -4; i <= 4; i++)
        {
            Rect(P(subject + new Vector3(i, 0, 3.5f)) , P(subject + new Vector3(i, 0, -3.5f)), 1f, new Color(1, 1, 1, 0.05f));
            Rect(P(subject + new Vector3(4, 0, i)), P(subject + new Vector3(-4, 0, i)), 1f, new Color(1, 1, 1, 0.05f));
        }
        var room = StudioRoom.Instance;
        if (room != null)
        {
            var c = room.backdropColor; c.a = 1f;
            Rect(P(new Vector3(room.backdropWidth / 2f, 0, room.WallZ)), P(new Vector3(-room.backdropWidth / 2f, 0, room.WallZ)), 5f, c);
            Label(P(new Vector3(subject.x, 0, room.WallZ)) + new Vector2(0, -12), "backdrop", 11, UITheme.TextDim);
        }

        // Camera (always drawn at the bottom edge if it is further away)
        if (manager.Cam != null)
        {
            Vector2 cp = P(manager.Cam.transform.position);
            cp.y = Mathf.Max(cp.y, -r.height / 2f + 16f);
            cp.x = Mathf.Clamp(cp.x, -r.width / 2f + 16f, r.width / 2f - 16f);
            var fwd = manager.Cam.transform.forward;
            Icon(UITheme.Triangle, cp, new Vector2(18, 20), Color.white, Dir(fwd));
            Label(cp + new Vector2(0, -18), "camera", 11, UITheme.TextDim);
        }

        // Light beams towards the model, then the lights themselves
        StudioLight glow = step != null && !string.IsNullOrEmpty(step.glowLightRole) ? manager.Light(step.glowLightRole) : null;
        if (lights != null)
        {
            foreach (var l in lights.Lights)
            {
                if (l == null) continue;
                Vector2 lp = P(l.transform.position);
                Line(lp, P(subject), 2f, new Color(LightColor.r, LightColor.g, LightColor.b, 0.18f));
            }
            foreach (var l in lights.Lights)
            {
                if (l == null) continue;
                Vector2 lp = P(l.transform.position);
                bool refl = l.kind == StudioLight.Kind.Reflector;
                if (l == glow) Icon(UITheme.Ring, lp, Vector2.one * 34, new Color(Green.r, Green.g, Green.b, pulse), 0);
                Icon(refl ? UITheme.Rounded : UITheme.Circle, lp, refl ? new Vector2(20, 8) : Vector2.one * 18, refl ? UITheme.Hex(0xC9D1D9) : LightColor, refl ? Dir(l.Head.forward) + 90f : 0);
                Label(lp + new Vector2(0, -16), l.displayName, 12, UITheme.Text);
            }
        }

        // Models with their facing
        if (models != null)
            foreach (var m in models.Models)
            {
                if (m == null) continue;
                Vector2 mp = P(m.transform.position);
                if (step != null && step.glowModel && m == models.Selected) Icon(UITheme.Ring, mp, Vector2.one * 36, new Color(Green.r, Green.g, Green.b, pulse), 0);
                Icon(UITheme.Circle, mp, Vector2.one * 20, ModelColor, 0);
                float a = Dir(m.transform.forward);
                Icon(UITheme.Triangle, mp + Rot(a) * 16f, new Vector2(10, 9), Color.white, a);
            }

        if (step != null)
        {
            // Where the light should go
            if (step.hasLightTarget)
            {
                float rad = step.targetAngle * Mathf.Deg2Rad;
                Vector3 target = subject + new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)) * step.targetDistance;
                Vector2 tp = P(target);
                Icon(UITheme.Ring, tp, Vector2.one * 30, new Color(Green.r, Green.g, Green.b, 0.4f + 0.6f * pulse), 0);
                Line(tp, P(subject), 2f, new Color(Green.r, Green.g, Green.b, 0.35f));
                Label(tp + new Vector2(0, 22), $"{LightPanelUI.FormatAngle(step.targetAngle)}, {step.targetDistance:0.0} m", 12, Green, true);
                if (glow != null)
                {
                    // Dotted path from the light to its target
                    Vector2 from = P(glow.transform.position);
                    float d = Vector2.Distance(from, tp);
                    int dots = Mathf.Clamp(Mathf.FloorToInt(d / 10f), 0, 30);
                    for (int i = 1; i < dots; i++)
                        Icon(UITheme.Circle, Vector2.Lerp(from, tp, i / (float)dots), Vector2.one * 4, new Color(Green.r, Green.g, Green.b, 0.8f), 0);
                }
            }
            // Which way the model should face
            if (step.hasFacingTarget && models != null && models.Selected != null)
            {
                Vector2 mp = P(models.Selected.transform.position);
                Vector3 dir = Quaternion.Euler(0f, step.targetFacing, 0f) * Vector3.forward;
                float a = Dir(dir);
                Line(mp, mp + Rot(a) * 46f, 3f, Green);
                Icon(UITheme.Triangle, mp + Rot(a) * 50f, new Vector2(16, 14), Green, a);
                Label(mp + Rot(a) * 66f, "face here", 12, Green, true);
            }
        }

        for (int i = usedImages; i < images.Count; i++) images[i].enabled = false;
        for (int i = usedLabels; i < labels.Count; i++) labels[i].enabled = false;
    }

    // ------------------------------------------------------------ drawing helpers
    Vector2 P(Vector3 world) => (new Vector2(-world.x, -world.z) - center) * scale;

    /// <summary>Map angle (degrees, 0 = up on the picture) of a world direction.</summary>
    static float Dir(Vector3 worldDir)
    {
        Vector2 d = new Vector2(-worldDir.x, -worldDir.z);
        return d.sqrMagnitude < 1e-6f ? 0f : Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f;
    }

    static Vector2 Rot(float angle) => Quaternion.Euler(0, 0, angle) * Vector2.up;

    Image NextImage()
    {
        if (usedImages >= images.Count)
        {
            var img = UIKit.Box("Shape", area, Color.white, false);
            img.raycastTarget = false;
            images.Add(img);
        }
        var i = images[usedImages++];
        i.enabled = true;
        i.transform.SetAsLastSibling();
        return i;
    }

    void Icon(Sprite sprite, Vector2 pos, Vector2 size, Color color, float angle)
    {
        var img = NextImage();
        img.sprite = sprite;
        img.type = sprite == UITheme.Rounded ? Image.Type.Sliced : Image.Type.Simple;
        img.pixelsPerUnitMultiplier = sprite == UITheme.Rounded ? 3f : 1f;
        img.color = color;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localRotation = Quaternion.Euler(0, 0, angle);
    }

    void Line(Vector2 a, Vector2 b, float width, Color color)
    {
        var img = NextImage();
        img.sprite = null;
        img.type = Image.Type.Simple;
        img.color = color;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = (a + b) / 2f;
        rt.sizeDelta = new Vector2(width, Vector2.Distance(a, b));
        Vector2 d = b - a;
        rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f);
    }

    void Rect(Vector2 a, Vector2 b, float thickness, Color color) => Line(a, b, thickness, color);

    void Label(Vector2 pos, string text, float size, Color color, bool bold = false)
    {
        if (usedLabels >= labels.Count)
        {
            var t = UIKit.Label(area, "", size, color, TextAlignmentOptions.Center, false, "Label");
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            labels.Add(t);
        }
        var l = labels[usedLabels++];
        l.enabled = true;
        l.transform.SetAsLastSibling();
        l.text = text;
        l.fontSize = size;
        l.color = color;
        l.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        var rt = l.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(160, 18);
    }
}
