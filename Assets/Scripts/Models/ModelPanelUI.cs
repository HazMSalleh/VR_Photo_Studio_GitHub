using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// "Model" page of the right sidebar: list of models, add / remove, turn, reset and
// pose of the selected model. While this page is open, models can be dragged in the viewfinder.
public class ModelPanelUI : MonoBehaviour
{
    public StudioModelManager manager;

    [Header("List")]
    public Button addButton;
    public Button removeButton;
    public Transform listContainer;
    public Button listButtonTemplate;
    public Color normalColor = new Color(0.22f, 0.24f, 0.28f, 1f);
    public Color selectedColor = new Color(0.20f, 0.55f, 0.35f, 1f);

    [Header("Selected model")]
    public TextMeshProUGUI selectedTitle;
    public Slider facingSlider;
    public TextMeshProUGUI facingValue;
    public Button faceCameraButton;
    public Button resetButton;

    [Header("Pose")]
    [Tooltip("One button per preset, in the same order as PosePresets.All.")]
    public Button[] poseButtons;

    readonly List<StudioModel> listed = new List<StudioModel>();
    readonly List<Button> listButtons = new List<Button>();
    bool started;

    StudioModel Sel => manager != null ? manager.Selected : null;

    void Start()
    {
        if (manager == null) manager = StudioModelManager.Instance;
        if (manager == null) { enabled = false; return; }

        if (listButtonTemplate != null) listButtonTemplate.gameObject.SetActive(false);
        // The list is filled from the studio; entries saved in the scene only show how it looks
        if (listContainer != null)
            for (int i = listContainer.childCount - 1; i >= 0; i--)
            {
                var c = listContainer.GetChild(i).gameObject;
                if (c.activeSelf && (listButtonTemplate == null || c != listButtonTemplate.gameObject)
                    && !listButtons.Exists(b => b != null && b.gameObject == c)) DestroyImmediate(c);
            }

        addButton?.onClick.AddListener(() => manager.AddModel());
        removeButton?.onClick.AddListener(manager.RemoveSelected);
        faceCameraButton?.onClick.AddListener(() => manager.SetFacing(0f));
        resetButton?.onClick.AddListener(manager.ResetSelected);

        if (facingSlider != null)
        {
            facingSlider.wholeNumbers = true;
            facingSlider.minValue = -180;
            facingSlider.maxValue = 180;
            facingSlider.onValueChanged.AddListener(v => manager.SetFacing(v));
        }

        EnsurePoseButtons();
        if (poseButtons != null)
        {
            for (int i = 0; i < poseButtons.Length; i++)
            {
                if (poseButtons[i] == null) continue;
                int index = i;
                poseButtons[i].onClick.AddListener(() => manager.SetPose(index));
            }
        }

        manager.Changed += Refresh;
        started = true;
        manager.SetEditing(isActiveAndEnabled);
        Refresh();
    }

    void OnEnable()
    {
        if (!started || manager == null) return;
        manager.SetEditing(true);
        Refresh();
    }

    void OnDisable()
    {
        if (manager != null) manager.SetEditing(false);
    }

    void OnDestroy()
    {
        if (manager != null) manager.Changed -= Refresh;
    }

    // One button per preset: copies the first button for poses added after the scene was set up
    void EnsurePoseButtons()
    {
        if (poseButtons == null || poseButtons.Length == 0 || poseButtons[0] == null) return;
        int count = PosePresets.All.Length;
        if (poseButtons.Length >= count) return;
        var list = new List<Button>(poseButtons);
        var grid = poseButtons[0].transform.parent;
        for (int i = poseButtons.Length; i < count; i++)
        {
            var b = Instantiate(poseButtons[0], grid);
            b.name = "Btn_Pose_" + i;
            b.onClick = new Button.ButtonClickedEvent();
            var label = b.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label != null) label.text = PosePresets.All[i].name;
            list.Add(b);
        }
        poseButtons = list.ToArray();
        // Grow the grid so every row of buttons is shown
        var g = grid.GetComponent<GridLayoutGroup>();
        var le = grid.GetComponent<LayoutElement>();
        if (g != null && le != null)
        {
            int cols = g.constraint == GridLayoutGroup.Constraint.FixedColumnCount ? g.constraintCount : 2;
            int rows = Mathf.CeilToInt(count / (float)cols);
            le.preferredHeight = le.minHeight = rows * g.cellSize.y + (rows - 1) * g.spacing.y + g.padding.vertical;
        }
    }

    // ------------------------------------------------------------ view
    public void Refresh()
    {
        if (manager == null) return;
        RefreshList();

        if (addButton != null) addButton.interactable = manager.Count < manager.maxModels;
        if (removeButton != null) removeButton.interactable = manager.Count > 1 && Sel != null;

        var m = Sel;
        if (selectedTitle != null)
            selectedTitle.text = m == null ? "No model selected." : $"{m.displayName}  -  {PoseName(m)}";

        if (m == null) return;
        float facing = m.Facing;
        facingSlider?.SetValueWithoutNotify(Mathf.Round(facing));
        if (facingValue != null) facingValue.text = FormatFacing(facing);

        int current = m.Poses != null ? m.Poses.CurrentPreset : -1;
        if (poseButtons != null)
            for (int i = 0; i < poseButtons.Length; i++)
                if (poseButtons[i] != null && poseButtons[i].targetGraphic is Image img)
                    img.color = i == current ? selectedColor : normalColor;
    }

    static string PoseName(StudioModel m)
    {
        int i = m.Poses != null ? m.Poses.CurrentPreset : -1;
        return i >= 0 && i < PosePresets.All.Length ? PosePresets.All[i].name : "Custom";
    }

    /// <summary>Which way the model is turned, as seen from the camera.</summary>
    public static string FormatFacing(float a)
    {
        if (Mathf.Abs(a) < 1f) return "Front";
        if (Mathf.Abs(a) > 179f) return "Back";
        return $"{Mathf.Abs(a):0}° {(a > 0 ? "left" : "right")}";
    }

    void RefreshList()
    {
        if (listContainer == null || listButtonTemplate == null) return;

        if (!listed.SequenceEqual(manager.Models))
        {
            foreach (var b in listButtons) if (b != null) Destroy(b.gameObject);
            listButtons.Clear();
            listed.Clear();
            foreach (var model in manager.Models)
            {
                var b = Instantiate(listButtonTemplate, listContainer);
                b.gameObject.SetActive(true);
                b.name = "Btn_" + model.displayName.Replace(" ", "");
                var target = model;
                b.onClick.AddListener(() => manager.Select(target));
                var tmp = b.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null) tmp.text = model.displayName;
                listButtons.Add(b);
                listed.Add(model);
            }
        }

        for (int i = 0; i < listButtons.Count; i++)
        {
            var tmp = listButtons[i].GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null) tmp.text = listed[i].displayName; // names can be changed
            if (listButtons[i].targetGraphic is Image img)
                img.color = listed[i] == Sel ? selectedColor : normalColor;
        }
    }
}
