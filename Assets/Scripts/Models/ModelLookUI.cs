using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Extra controls on the Model page: name, height and appearance (colour and fabric pattern of
// skin, hair, top, trousers and shoes) of the selected model.
public class ModelLookUI : MonoBehaviour
{
    StudioModelManager manager;
    ModelAppearance.Part part = ModelAppearance.Part.Top;

    TMP_InputField nameInput;
    Slider heightSlider;
    TextMeshProUGUI heightValue;
    List<Button> partButtons, patternButtons;
    List<Button> swatches;
    RectTransform swatchHolder, patternHolder;
    UIKit.HsvPicker picker;
    bool built;

    /// <summary>Builds the controls into the Model page. nameAfter / heightAfter: rows to insert after.</summary>
    public void Build(StudioModelManager m, Transform page, Transform nameAfter, Transform heightAfter)
    {
        if (built) return;
        built = true;
        manager = m;

        // Name, right under the selected model's title
        nameInput = UIKit.NameRow(page, "ModelName", "Name", n => { if (manager != null) manager.Rename(manager.Selected, n); Refresh(); });
        if (nameAfter != null && !SceneUI.Kept(nameInput)) nameInput.transform.parent.SetSiblingIndex(nameAfter.GetSiblingIndex() + 1);

        // Height, next to the Facing slider
        heightSlider = UIKit.SliderRow(page, "ModelHeight", "Height", ModelAppearance.MinHeightCm, ModelAppearance.MaxHeightCm, true, v =>
        {
            var look = Look;
            if (look == null) return;
            look.SetHeight(v);
            manager.NotifyChanged();
        }, out heightValue);
        if (heightAfter != null && !SceneUI.Kept(heightSlider)) heightSlider.transform.parent.SetSiblingIndex(heightAfter.GetSiblingIndex() + 1);

        // Appearance, at the end of the page
        UIKit.Header(page, "Appearance");
        partButtons = UIKit.Segmented(page, "LookPart", ModelAppearance.PartNames, i => { part = (ModelAppearance.Part)i; Refresh(); }, 36, 5, 14);
        swatchHolder = UIKit.Rect("LookSwatches", page);
        UIKit.VBox(swatchHolder, 0);
        picker = new UIKit.HsvPicker(page, "Look", c =>
        {
            var look = Look;
            if (look == null) return;
            look.SetColor(part, c);
            MarkSwatch();
            manager.NotifyChanged();
        });
        patternHolder = UIKit.Rect("LookPattern", page);
        UIKit.VBox(patternHolder, 6);
        UIKit.Hint(patternHolder, "Fabric pattern:", 22);
        patternButtons = UIKit.Segmented(patternHolder, "LookPattern", ModelAppearance.PatternNames, i =>
        {
            var look = Look;
            if (look == null) return;
            look.SetPattern(part, i);
            manager.NotifyChanged();
            Refresh();
        }, 34, 3, 15);

        manager.Changed += Refresh;
        Refresh();
    }

    ModelAppearance Look => manager != null && manager.Selected != null ? manager.Selected.Appearance : null;

    void OnEnable() { if (built) Refresh(); }
    void OnDestroy() { if (manager != null) manager.Changed -= Refresh; }

    int swatchPart = -1;

    void Refresh()
    {
        if (!built) return;
        var look = Look;
        var m = manager != null ? manager.Selected : null;
        if (m != null && !nameInput.isFocused) nameInput.SetTextWithoutNotify(m.displayName);
        if (look == null) return;

        heightSlider.SetValueWithoutNotify(look.heightCm);
        heightValue.text = Mathf.RoundToInt(look.heightCm) + " cm";

        UIKit.Highlight(partButtons, (int)part);
        if (swatchPart != (int)part)
        {
            // Palette of the chosen part
            // (the first time, the swatches saved in the scene are used)
            if (swatchPart >= 0) foreach (Transform c in swatchHolder) Destroy(c.gameObject);
            var palette = ModelAppearance.Palettes[(int)part];
            swatches = UIKit.Swatches(swatchHolder, "Look", palette, i =>
            {
                var l = Look;
                if (l == null) return;
                l.SetColor(part, palette[i]);
                manager.NotifyChanged();
                Refresh();
            }, 32);
            int rows = Mathf.CeilToInt(palette.Length / (float)Mathf.Max(1, Mathf.FloorToInt((UIKit.ContentWidth + 6f) / 38f)));
            var le = SceneUI.Need<LayoutElement>(swatchHolder.gameObject);
            le.preferredHeight = le.minHeight = rows * 32 + (rows - 1) * 6;
            swatchPart = (int)part;
        }
        MarkSwatch();
        picker.Show(look.colors[(int)part]);

        bool pattern = ModelAppearance.HasPattern(part);
        patternHolder.gameObject.SetActive(pattern);
        if (pattern) UIKit.Highlight(patternButtons, look.patterns[(int)part]);
    }

    void MarkSwatch()
    {
        var look = Look;
        if (look == null || swatches == null) return;
        var palette = ModelAppearance.Palettes[(int)part];
        Color c = look.colors[(int)part];
        UIKit.MarkSwatch(swatches, System.Array.FindIndex(palette, p => Mathf.Abs(p.r - c.r) + Mathf.Abs(p.g - c.g) + Mathf.Abs(p.b - c.b) < 0.02f));
    }
}
