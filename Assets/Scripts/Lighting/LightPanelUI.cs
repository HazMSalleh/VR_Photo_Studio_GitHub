using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// "Lights" page of the right sidebar: list of lights, add / remove, and the
// settings of the selected light or reflector. Listeners are added in code.
public class LightPanelUI : MonoBehaviour
{
    public StudioLightManager manager;

    [Header("List")]
    public Button addLightButton;
    public Button addReflectorButton;
    public Button removeButton;
    public Transform listContainer;
    public Button listButtonTemplate;
    public Color normalColor = new Color(0.22f, 0.24f, 0.28f, 1f);
    public Color selectedColor = new Color(0.20f, 0.55f, 0.35f, 1f);

    [Header("Room light")]
    public Slider roomSlider;
    public TextMeshProUGUI roomValue;

    [Header("Selected light")]
    public TextMeshProUGUI selectedTitle;
    public GameObject modifierRow; public TMP_Dropdown modifierDropdown;
    public GameObject powerRow; public Slider powerSlider; public TextMeshProUGUI powerValue;
    public GameObject kelvinRow; public Slider kelvinSlider; public TextMeshProUGUI kelvinValue;
    public GameObject gelRow; public TMP_Dropdown gelDropdown;
    public GameObject surfaceRow; public TMP_Dropdown surfaceDropdown;
    public GameObject angleRow; public Slider angleSlider; public TextMeshProUGUI angleValue;
    public GameObject distanceRow; public Slider distanceSlider; public TextMeshProUGUI distanceValue;
    public GameObject heightRow; public Slider heightSlider; public TextMeshProUGUI heightValue;
    public GameObject aimRow; public Button aimButton; public TextMeshProUGUI aimButtonText;
    public GameObject tiltRow; public Slider tiltSlider; public TextMeshProUGUI tiltValue;
    public GameObject panRow; public Slider panSlider; public TextMeshProUGUI panValue;
    [Tooltip("Rename field for the selected light (added at runtime by WorkspaceExtrasUI).")]
    public TMP_InputField nameInput;

    readonly List<StudioLight> listedLights = new List<StudioLight>();
    readonly List<Button> listButtons = new List<Button>();

    StudioLight Sel => manager != null ? manager.Selected : null;

    void Start()
    {
        if (manager == null) manager = StudioLightManager.Instance;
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

        addLightButton?.onClick.AddListener(() => manager.AddLight());
        addReflectorButton?.onClick.AddListener(() => manager.AddReflector());
        removeButton?.onClick.AddListener(manager.RemoveSelected);

        Setup(roomSlider, 0, 100, true, v => { manager.SetRoomLight(v / 100f); Refresh(); });

        SetOptions(modifierDropdown, StudioLightData.Modifiers.Select(m => m.name));
        SetOptions(gelDropdown, StudioLightData.GelNames);
        SetOptions(surfaceDropdown, StudioLightData.Surfaces.Select(s => s.name));
        modifierDropdown?.onValueChanged.AddListener(i => Edit(l => l.modifier = (LightModifier)i));
        gelDropdown?.onValueChanged.AddListener(i => Edit(l => l.gelIndex = i));
        surfaceDropdown?.onValueChanged.AddListener(i => Edit(l => l.surface = (ReflectorSurface)i));

        Setup(powerSlider, 0, StudioLightData.PowerLabels.Length - 1, true, v => Edit(l => l.powerIndex = Mathf.RoundToInt(v)));
        Setup(kelvinSlider, StudioLightData.MinKelvin / 100f, StudioLightData.MaxKelvin / 100f, true, v => Edit(l => l.kelvin = v * 100f));
        Setup(angleSlider, -180, 180, true, v => Edit(l => l.angle = v));
        Setup(distanceSlider, StudioLight.MinDistance, StudioLight.MaxDistance, false, v => Edit(l => l.distance = v));
        Setup(heightSlider, StudioLight.MinHeight, StudioLight.MaxHeight, false, v => Edit(l => l.height = v));
        Setup(tiltSlider, -45, 90, true, v => Edit(l => l.tilt = v));
        Setup(panSlider, -90, 90, true, v => Edit(l => l.pan = v));

        aimButton?.onClick.AddListener(() => Edit(l =>
        {
            // Keep the current direction when switching to manual so the head does not jump
            if (l.autoAim) { l.tilt = Mathf.Round(l.CurrentTilt); l.pan = 0f; }
            l.autoAim = !l.autoAim;
        }));

        nameInput?.onEndEdit.AddListener(n => { if (Sel != null) manager.Rename(Sel, n); Refresh(); });

        manager.Changed += Refresh;
        Refresh();
    }

    void OnDestroy()
    {
        if (manager != null) manager.Changed -= Refresh;
    }

    void OnEnable()
    {
        if (manager != null) Refresh();
    }

    static void Setup(Slider s, float min, float max, bool whole, UnityEngine.Events.UnityAction<float> onChange)
    {
        if (s == null) return;
        s.wholeNumbers = whole;
        s.minValue = min;
        s.maxValue = max;
        s.onValueChanged.AddListener(onChange);
    }

    static void SetOptions(TMP_Dropdown d, IEnumerable<string> options)
    {
        if (d == null) return;
        d.ClearOptions();
        d.AddOptions(options.ToList());
    }

    void Edit(System.Action<StudioLight> change)
    {
        var l = Sel;
        if (l == null) return;
        change(l);
        l.Refresh();
        Refresh();
    }

    // ------------------------------------------------------------ view
    public void Refresh()
    {
        if (manager == null) return;
        RefreshList();

        if (roomSlider != null) roomSlider.SetValueWithoutNotify(Mathf.Round(manager.roomLightLevel * 100f));
        if (roomValue != null) roomValue.text = Mathf.RoundToInt(manager.roomLightLevel * 100f) + "%";

        if (addLightButton != null) addLightButton.interactable = manager.LightCount < manager.maxLights;
        if (addReflectorButton != null) addReflectorButton.interactable = manager.ReflectorCount < manager.maxReflectors;
        if (removeButton != null) removeButton.interactable = Sel != null;

        var l = Sel;
        bool any = l != null;
        bool isLight = any && l.kind == StudioLight.Kind.Light;
        bool isReflector = any && l.kind == StudioLight.Kind.Reflector;

        if (selectedTitle != null)
            selectedTitle.text = !any ? "No light selected. Add one, or click a light in the viewfinder."
                               : isLight ? $"{l.displayName}  -  {l.Spec.name}" : $"{l.displayName}  -  {l.surface} bounce";

        if (nameInput != null)
        {
            nameInput.transform.parent.gameObject.SetActive(any);
            if (any && !nameInput.isFocused) nameInput.SetTextWithoutNotify(l.displayName);
        }
        Show(modifierRow, isLight); Show(powerRow, isLight); Show(kelvinRow, isLight); Show(gelRow, isLight);
        Show(surfaceRow, isReflector);
        Show(angleRow, any); Show(distanceRow, any); Show(heightRow, any); Show(aimRow, any);
        Show(tiltRow, any && !l.autoAim); Show(panRow, any && !l.autoAim);
        if (!any) return;

        if (isLight)
        {
            modifierDropdown?.SetValueWithoutNotify((int)l.modifier);
            gelDropdown?.SetValueWithoutNotify(l.gelIndex);
            powerSlider?.SetValueWithoutNotify(l.powerIndex);
            if (powerValue != null) powerValue.text = StudioLightData.PowerLabels[l.powerIndex];
            kelvinSlider?.SetValueWithoutNotify(Mathf.Round(l.kelvin / 100f));
            if (kelvinValue != null) kelvinValue.text = Mathf.RoundToInt(l.kelvin) + " K";
        }
        else
        {
            surfaceDropdown?.SetValueWithoutNotify((int)l.surface);
        }

        float a = Mathf.DeltaAngle(0f, l.angle);
        angleSlider?.SetValueWithoutNotify(Mathf.Round(a));
        if (angleValue != null) angleValue.text = FormatAngle(a);
        distanceSlider?.SetValueWithoutNotify(l.distance);
        if (distanceValue != null) distanceValue.text = l.distance.ToString("0.0") + " m";
        heightSlider?.SetValueWithoutNotify(l.height);
        if (heightValue != null) heightValue.text = l.height.ToString("0.0") + " m";
        if (aimButtonText != null) aimButtonText.text = l.autoAim ? "Auto-aim at model" : "Manual aim";
        tiltSlider?.SetValueWithoutNotify(l.tilt);
        if (tiltValue != null) tiltValue.text = l.tilt >= 0 ? $"{l.tilt:0}° down" : $"{-l.tilt:0}° up";
        panSlider?.SetValueWithoutNotify(l.pan);
        if (panValue != null) panValue.text = Mathf.Abs(l.pan) < 0.5f ? "0°" : $"{Mathf.Abs(l.pan):0}° {(l.pan > 0 ? "R" : "L")}";
    }

    /// <summary>Angle around the model as seen from the camera side.</summary>
    public static string FormatAngle(float a)
    {
        if (Mathf.Abs(a) < 1f) return "Front";
        if (Mathf.Abs(a) > 179f) return "Behind";
        return $"{Mathf.Abs(a):0}° {(a > 0 ? "left" : "right")}";
    }

    static void Show(GameObject go, bool on)
    {
        if (go != null && go.activeSelf != on) go.SetActive(on);
    }

    void RefreshList()
    {
        if (listContainer == null || listButtonTemplate == null) return;

        if (!listedLights.SequenceEqual(manager.Lights))
        {
            foreach (var b in listButtons) if (b != null) Destroy(b.gameObject);
            listButtons.Clear();
            listedLights.Clear();
            foreach (var l in manager.Lights)
            {
                var b = Instantiate(listButtonTemplate, listContainer);
                b.gameObject.SetActive(true);
                b.name = "Btn_" + l.displayName;
                b.GetComponentInChildren<TextMeshProUGUI>(true).text = l.displayName;
                var target = l;
                b.onClick.AddListener(() => manager.Select(target));
                listButtons.Add(b);
                listedLights.Add(l);
            }
        }

        for (int i = 0; i < listButtons.Count; i++)
        {
            listButtons[i].GetComponentInChildren<TextMeshProUGUI>(true).text = listedLights[i].displayName; // names can be changed
            if (listButtons[i].targetGraphic is Image img)
                img.color = listedLights[i] == manager.Selected ? selectedColor : normalColor;
        }
    }
}
