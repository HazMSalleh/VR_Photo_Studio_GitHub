using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// "Studio" page of the right sidebar: studio presets, backdrop type / colour / distance,
// floor, and accessories. Builds its own controls.
public class StudioPanelUI : MonoBehaviour
{
    StudioRoom room;
    StudioPropManager props;

    List<Button> presetButtons, backdropButtons, floorButtons, swatches, propSwatches, propListButtons = new List<Button>();
    UIKit.HsvPicker backdropPicker;
    Slider distanceSlider, turnSlider;
    TextMeshProUGUI distanceValue, turnValue, selectedTitle;
    TMP_InputField propName;
    RectTransform propList, propDetails;
    Button removeProp;
    readonly List<StudioProp> listed = new List<StudioProp>();
    bool built;

    void Awake() => Build();

    public void Build()
    {
        if (built) return;
        built = true;
        room = StudioRoom.Instance;
        props = StudioPropManager.Instance;
        var page = (RectTransform)transform;
        UIKit.VBox(page, 8, 14).childAlignment = TextAnchor.UpperLeft;

        UIKit.HeaderWithButton(page, "Studio", "Reset", () =>
        {
            StudioHistory.Instance?.ResetToInitial(StudioState.Parts.Room | StudioState.Parts.Props);
            Toast.Show("Studio reset");
        }, "Studio");

        // ---- presets
        UIKit.Header(page, "Studio presets");
        presetButtons = UIKit.Segmented(page, "Preset", StudioRoom.Presets.Select(p => p.name).ToList(), i => { room?.ApplyPreset(i); Refresh(); }, 38, 2, 16);

        // ---- backdrop
        UIKit.Header(page, "Backdrop");
        backdropButtons = UIKit.Segmented(page, "Backdrop", StudioRoom.BackdropNames, i => { room?.SetBackdrop((StudioRoom.Backdrop)i); Refresh(); }, 38, 2, 16);
        UIKit.Hint(page, "Colour (tints the paper or wall):", 24);
        swatches = UIKit.Swatches(page, "Backdrop", StudioRoom.BackdropPalette, i => { room?.SetBackdropColor(StudioRoom.BackdropPalette[i]); Refresh(); }, 32);
        backdropPicker = new UIKit.HsvPicker(page, "Backdrop", c => { room?.SetBackdropColor(c); RefreshSwatches(); });
        distanceSlider = UIKit.SliderRow(page, "BackdropDistance", "Distance", StudioRoom.MinDistance, StudioRoom.MaxDistance, false,
                                         x => { room?.SetDistance(x); Refresh(); }, out distanceValue);
        UIKit.Hint(page, "Further away = darker, softer background.", 24);

        // ---- floor
        UIKit.Header(page, "Floor");
        floorButtons = UIKit.Segmented(page, "Floor", StudioRoom.FloorNames, i => { room?.SetFloor((StudioRoom.Floor)i); Refresh(); }, 36, 5, 15);

        // ---- accessories
        UIKit.Header(page, "Accessories");
        UIKit.Segmented(page, "AddProp", StudioProp.KindNames.Select(n => "+ " + n).ToList(), i => props?.Add((StudioProp.Kind)i), 36, 2, 15);
        propList = UIKit.Rect("PropList", page);
        var g = SceneUI.Need<GridLayoutGroup>(propList.gameObject);
        g.cellSize = new Vector2(118, 34);
        g.spacing = new Vector2(6, 6);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;
        UIKit.Layout(propList.gameObject, 0);

        propDetails = UIKit.Rect("PropDetails", page);
        UIKit.VBox(propDetails, 8);
        selectedTitle = UIKit.Label(propDetails, "", 19, UITheme.Text, TextAlignmentOptions.MidlineLeft, true, "Txt_SelectedProp");
        UIKit.Layout(selectedTitle.gameObject, 30);
        propName = UIKit.NameRow(propDetails, "PropName", "Name", n =>
        {
            if (props?.Selected == null || string.IsNullOrWhiteSpace(n)) { Refresh(); return; }
            props.Selected.displayName = n.Trim();
            props.Selected.gameObject.name = n.Trim();
            props.NotifyChanged();
        });
        turnSlider = UIKit.SliderRow(propDetails, "PropTurn", "Turn", -180, 180, true, x =>
        {
            if (props?.Selected == null) return;
            props.Selected.yaw = x;
            props.Selected.Apply();
            props.NotifyChanged();
        }, out turnValue);
        propSwatches = UIKit.Swatches(propDetails, "Prop", StudioProp.Palette, i =>
        {
            if (props?.Selected == null) return;
            props.Selected.color = StudioProp.Palette[i];
            props.Selected.Apply();
            props.NotifyChanged();
        }, 32);
        removeProp = UIKit.Button(propDetails, "Remove Accessory", () => props?.RemoveSelected(), UITheme.ButtonStyle.Danger, 38, -1, "Btn_RemoveProp");
        UIKit.Hint(page, "With this tab open, drag accessories in the viewfinder or on the top view.", 44);

        if (room != null) room.Changed += Refresh;
        if (props != null) props.Changed += Refresh;
        Refresh();
    }

    void OnEnable()
    {
        if (props != null) props.SetEditing(true);
        if (built) Refresh();
    }

    void OnDisable()
    {
        if (props != null) props.SetEditing(false);
    }

    void OnDestroy()
    {
        if (room != null) room.Changed -= Refresh;
        if (props != null) props.Changed -= Refresh;
    }

    void Refresh()
    {
        if (room != null)
        {
            UIKit.Highlight(presetButtons, room.presetIndex);
            UIKit.Highlight(backdropButtons, (int)room.backdrop);
            UIKit.Highlight(floorButtons, (int)room.floor);
            RefreshSwatches();
            backdropPicker.Show(room.backdropColor);
            distanceSlider.SetValueWithoutNotify(room.backdropDistance);
            distanceValue.text = room.backdropDistance.ToString("0.0") + " m";
        }
        RefreshProps();
    }

    void RefreshSwatches()
    {
        if (room == null) return;
        int idx = System.Array.FindIndex(StudioRoom.BackdropPalette, c => Same(c, room.backdropColor));
        UIKit.MarkSwatch(swatches, idx);
    }

    static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

    void RefreshProps()
    {
        if (props == null) return;
        if (!listed.SequenceEqual(props.Props))
        {
            foreach (var b in propListButtons) if (b != null) Destroy(b.gameObject);
            propListButtons.Clear();
            listed.Clear();
            foreach (var p in props.Props)
            {
                var target = p;
                var b = UIKit.Button(propList, p.displayName, () => props.Select(target), UITheme.ButtonStyle.Secondary, 34, -1, "Btn_Prop", 15);
                propListButtons.Add(b);
                listed.Add(p);
            }
            int rows = Mathf.CeilToInt(listed.Count / 3f);
            var le = SceneUI.Need<LayoutElement>(propList.gameObject);
            le.preferredHeight = le.minHeight = rows == 0 ? 0 : rows * 34 + (rows - 1) * 6;
        }
        for (int i = 0; i < listed.Count; i++)
        {
            UIKit.SetText(propListButtons[i], listed[i].displayName);
            if (propListButtons[i].targetGraphic is Image img) img.color = listed[i] == props.Selected ? UITheme.Accent : UITheme.Control;
        }

        var s = props.Selected;
        propDetails.gameObject.SetActive(s != null);
        if (s == null) return;
        selectedTitle.text = $"{s.displayName}  -  {StudioProp.KindNames[(int)s.kind]}";
        if (!propName.isFocused) propName.SetTextWithoutNotify(s.displayName);
        turnSlider.SetValueWithoutNotify(Mathf.Round(Mathf.DeltaAngle(0f, s.yaw)));
        turnValue.text = Mathf.RoundToInt(Mathf.DeltaAngle(0f, s.yaw)) + "°";
        UIKit.MarkSwatch(propSwatches, System.Array.FindIndex(StudioProp.Palette, c => Same(c, s.color)));
    }
}
