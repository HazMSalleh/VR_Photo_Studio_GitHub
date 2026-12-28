using TMPro;
using UnityEngine;

// Adapts the shared workspace scene to the mode chosen in Scene2_ModeSelection.
public class WorkspaceModeController : MonoBehaviour
{
    [Header("UI References")]
    public TextMeshProUGUI modeTitleText;
    public TextMeshProUGUI instructionText;

    [Tooltip("Shown only in Tutorial mode (e.g. the learning module dropdown).")]
    public GameObject[] tutorialOnlyObjects;

    [Tooltip("Shown only in Sandbox mode.")]
    public GameObject[] sandboxOnlyObjects;

    [TextArea(4, 12)]
    public string sandboxInstructions =
        "<b>Free Sandbox</b>\n\n" +
        "Set up the shot however you like.\n\n" +
        "• Rotate / Pan / Zoom: pick a tool, then drag inside the viewfinder\n" +
        "• Pan mode: W / S moves the camera forward and back\n" +
        "• Focus: autofocus on the model\n" +
        "• Camera tab: focal length, aperture, shutter speed, ISO, white balance and focus. Aim for 0 EV on the exposure meter\n" +
        "• Lights tab: add lights and reflectors, choose a modifier, power, colour temperature and gel\n" +
        "• Click a light in the viewfinder to select it, drag it to move it around the model\n" +
        "• Model tab: add up to 3 models, turn them and choose a pose. With the Model tab open, drag a model in the viewfinder to move it\n" +
        "• Capture: take the photo and save it to the Desktop";

    [TextArea(4, 12)]
    public string tutorialInstructions =
        "<b>Learning Mode</b>\n\n" +
        "Choose a lighting lesson from the Learning Module menu.\n\n" +
        "Step-by-step guidance will appear here.";

    public StudioMode Mode => StudioSession.CurrentMode;

    void Start()
    {
        bool tutorial = Mode == StudioMode.Tutorial;

        if (modeTitleText != null)
            modeTitleText.text = tutorial ? "Learning Mode" : "Free Sandbox";

        if (instructionText != null)
            instructionText.text = WebSupport.Text(tutorial ? tutorialInstructions : sandboxInstructions);

        foreach (var go in tutorialOnlyObjects)
            if (go != null) go.SetActive(tutorial);

        foreach (var go in sandboxOnlyObjects)
            if (go != null) go.SetActive(!tutorial);
    }
}
