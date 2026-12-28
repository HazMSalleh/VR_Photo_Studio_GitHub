using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The camera panel on the left of the viewfinder (replaces the old Rotate / Pan / Zoom tools).
// Every control works at any time, no tool to pick first:
//   MOVE  pad (hold) or W/S forward-back, A/D left-right, Q/E down-up
//   AIM   drag in the viewfinder or the arrow keys (pan / tilt), roll with Z / C, X = level
//   Look at Model, Focus, Reset View, and a readout of height, distance, tilt, roll and lens.
// The pad buttons light up while their key is held, so the keys are learnt by using them.
public class CameraPadUI : MonoBehaviour
{
    CameraParameterController cam;
    RectTransform body;
    Button collapseButton;
    TextMeshProUGUI readout;

    class PadKey { public HoldButton hold; public Image img; public KeyCode key; public Vector3 move; public float roll; }
    readonly List<PadKey> keys = new List<PadKey>();

    const float Inner = 168f, Cell = 40f, Gap = 2f;

    /// <summary>Rebuilds the "ToolBar" panel. Keeps Btn_Focus and Btn_Reset (lessons point at them).</summary>
    public void Build(CameraParameterController camera, RectTransform toolbar)
    {
        cam = camera;
        var rt = (RectTransform)transform;
        rt.sizeDelta = new Vector2(Inner + 16f, rt.sizeDelta.y);
        var vlg = GetComponent<VerticalLayoutGroup>() ?? gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(8, 8, 6, 8);
        vlg.spacing = 4;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        if (GetComponent<ContentSizeFitter>() == null)
            gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Button focus = null, reset = null;
        foreach (Transform c in toolbar)
        {
            if (c.name == "Btn_Focus") focus = c.GetComponent<Button>();
            else if (c.name == "Btn_Reset") reset = c.GetComponent<Button>();
            else c.gameObject.SetActive(false); // Rotate / Pan / Zoom are gone
        }

        // Title row with a collapse button
        var head = UIKit.HRow("CamHeader", transform, 26, 4);
        var title = UIKit.Label(head, "CAMERA", 14, UITheme.TextDim, TextAlignmentOptions.MidlineLeft, true, "Txt_CamTitle");
        title.characterSpacing = 6f;
        UIKit.Layout(title.gameObject, 26, -1, 1);
        collapseButton = UIKit.Button(head, "–", ToggleBody, UITheme.ButtonStyle.Ghost, 24, 28, "Btn_CamCollapse", 16);

        body = UIKit.Rect("CamBody", transform);
        UIKit.VBox(body, 4);
        UIKit.Layout(body.gameObject);

        // ---- MOVE
        Section("MOVE   W A S D · Q E");
        var pad = UIKit.Rect("MovePad", body);
        UIKit.Layout(pad.gameObject, Cell * 3 + Gap * 2);
        float x0 = 0f, step = Cell + Gap;
        PadButton(pad, "Btn_CamForward", "W", 0f, new Vector2(x0 + step, 0), new Vector2(Cell, Cell), KeyCode.W, Vector3.forward);
        PadButton(pad, "Btn_CamLeft", "A", 90f, new Vector2(x0, step), new Vector2(Cell, Cell), KeyCode.A, Vector3.left);
        PadButton(pad, "Btn_CamRight", "D", -90f, new Vector2(x0 + step * 2, step), new Vector2(Cell, Cell), KeyCode.D, Vector3.right);
        PadButton(pad, "Btn_CamBack", "S", 180f, new Vector2(x0 + step, step * 2), new Vector2(Cell, Cell), KeyCode.S, Vector3.back);
        var centre = UIKit.Label(pad, "move", 11, UITheme.TextDim, TextAlignmentOptions.Center, false, "Txt_PadCentre");
        Put(centre.rectTransform, new Vector2(x0 + step, step), new Vector2(Cell, Cell));
        float colX = Inner - Cell, half = (Cell * 3 + Gap) / 2f;
        PadButton(pad, "Btn_CamUp", "E", 0f, new Vector2(colX, 0), new Vector2(Cell, half), KeyCode.E, Vector3.up, "Up");
        PadButton(pad, "Btn_CamDown", "Q", 180f, new Vector2(colX, half + Gap), new Vector2(Cell, half), KeyCode.Q, Vector3.down, "Down");

        // ---- AIM
        Section("AIM   drag view · arrow keys");
        Section("ROLL   Z · C   level X");
        var rollRow = UIKit.HRow("RollRow", body, 32, 4);
        RollButton(rollRow, "Btn_RollLeft", "Z", 1f, 90f);
        UIKit.Button(rollRow, "Level  X", () => cam.LevelHorizon(), UITheme.ButtonStyle.Secondary, 32, -1, "Btn_CamLevel", 14);
        RollButton(rollRow, "Btn_RollRight", "C", -1f, -90f);

        // ---- readout
        readout = UIKit.Label(body, "", 13, UITheme.Text, TextAlignmentOptions.TopLeft, false, "Txt_CamReadout");
        readout.overflowMode = TextOverflowModes.Overflow;
        readout.lineSpacing = -6f;
        UIKit.Layout(readout.gameObject, 62);

        // ---- actions
        UIKit.Button(body, "Look at Model", () => cam.LookAtModel(), UITheme.ButtonStyle.Secondary, 32, -1, "Btn_LookAtModel", 15);
        foreach (var b in new[] { focus, reset })
        {
            if (b == null) continue;
            b.transform.SetParent(body, false);
            UIKit.Layout(b.gameObject, 32);
            foreach (var t in b.GetComponentsInChildren<TextMeshProUGUI>(true)) t.fontSize = 15;
        }
        if (reset != null) UIKit.SetText(reset, "Reset View");

        var tip = UIKit.Label(body, "Wheel = zoom lens\nAlt + drag = orbit model\nShift = faster", 12, UITheme.TextDim, TextAlignmentOptions.TopLeft, false, "Txt_CamTips");
        tip.lineSpacing = -8f;
        UIKit.Layout(tip.gameObject, 46);
    }

    void Section(string text)
    {
        var t = UIKit.Label(body, text, 11, UITheme.TextDim, TextAlignmentOptions.BottomLeft, true, "Txt_CamSection");
        t.characterSpacing = 2f;
        UIKit.Layout(t.gameObject, 18);
    }

    static void Put(RectTransform rt, Vector2 topLeft, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
        rt.sizeDelta = size;
    }

    PadKey MakeHold(Transform parent, string name, string keyLetter, float arrowAngle, string word, float height, float width)
    {
        var b = UIKit.Button(parent, "", null, UITheme.ButtonStyle.Secondary, height, width, name, 12);
        var label = b.GetComponentInChildren<TextMeshProUGUI>(true);
        var arrow = UIKit.Rect("Arrow", b.transform).gameObject.AddComponent<Image>();
        arrow.sprite = UITheme.Triangle;
        arrow.color = UITheme.Text;
        arrow.raycastTarget = false;
        var art = arrow.rectTransform;
        art.anchorMin = art.anchorMax = new Vector2(0.5f, word != null ? 0.62f : 0.56f);
        art.sizeDelta = new Vector2(14, 12);
        art.localEulerAngles = new Vector3(0, 0, arrowAngle);
        if (label != null)
        {
            label.text = word != null ? $"{word}\n<size=10><color=#8B95A3>{keyLetter}</color></size>" : $"<size=10><color=#8B95A3>{keyLetter}</color></size>";
            label.alignment = TextAlignmentOptions.Bottom;
            label.fontSize = 12;
            label.lineSpacing = -14f;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.rectTransform.offsetMin = new Vector2(0, 1);
        }
        var pk = new PadKey { hold = b.gameObject.AddComponent<HoldButton>(), img = b.targetGraphic as Image };
        keys.Add(pk);
        return pk;
    }

    void PadButton(RectTransform pad, string name, string letter, float angle, Vector2 pos, Vector2 size, KeyCode key, Vector3 move, string word = null)
    {
        var pk = MakeHold(pad, name, letter, angle, word, size.y, size.x);
        pk.key = key;
        pk.move = move;
        var le = pk.hold.GetComponent<LayoutElement>();
        if (le != null) le.ignoreLayout = true;
        Put((RectTransform)pk.hold.transform, pos, size);
    }

    void RollButton(RectTransform row, string name, string letter, float roll, float angle)
    {
        var pk = MakeHold(row, name, letter, angle, null, 32, 42);
        pk.key = roll > 0 ? KeyCode.Z : KeyCode.C;
        pk.roll = roll;
        // A curved hint: the arrow sits high and the key letter under it
    }

    void ToggleBody() => SetExpanded(!body.gameObject.activeSelf);

    public void SetExpanded(bool show)
    {
        if (body == null) return;
        body.gameObject.SetActive(show);
        UIKit.SetText(collapseButton, show ? "–" : "+");
    }

    void Update()
    {
        if (cam == null) return;
        bool keysLive = !UIKit.TypingInField() && !GuidedTour.IsOpen && !ConfirmDialog.IsOpen;
        bool cmd = Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand) ||
                   Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        Vector3 move = Vector3.zero;
        float roll = 0f;
        foreach (var k in keys)
        {
            bool held = k.hold != null && k.hold.Held;
            if (held) { move += k.move; roll += k.roll; }
            bool lit = held || (keysLive && !cmd && Input.GetKey(k.key));
            if (k.img != null) k.img.color = lit ? UITheme.Accent : UITheme.Control;
        }
        cam.uiMove = move;
        cam.uiRoll = roll;

        if (readout != null && body.gameObject.activeSelf)
        {
            var p = cam.transform.position;
            float d = cam.DistanceToModel;
            readout.text =
                $"Height  <b>{p.y:0.00} m</b>\n" +
                (d > 0f ? $"To model  <b>{d:0.0} m</b>\n" : "") +
                $"Tilt  <b>{-cam.Pitch:+0;-0;0}°</b>   Roll  <b>{cam.Roll:+0;-0;0}°</b>\n" +
                $"Lens  <b>{cam.FocalLength:0} mm</b>";
        }
    }

    void OnDisable()
    {
        if (cam != null) { cam.uiMove = Vector3.zero; cam.uiRoll = 0f; }
    }
}

/// <summary>A button that reports whether it is being held down (for move / roll pads).</summary>
public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public bool Held { get; private set; }
    public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) Held = true; }
    public void OnPointerUp(PointerEventData e) => Held = false;
    public void OnPointerExit(PointerEventData e) => Held = false;
    void OnDisable() => Held = false;
}
