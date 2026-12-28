using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Automatic check of the Phase 5 features in a built player. Only runs when the player is
// started with "-p5verify <folder>": it walks through the screens, takes screenshots, tests
// undo / redo / reset, writes a report and quits. Does nothing in normal use.
public class Phase5Verify : MonoBehaviour
{
    string folder;
    bool faceMode;
    readonly List<string> report = new List<string>();
    int errors;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-p5verify");
        int f = System.Array.IndexOf(args, "-p5face");
        if ((i < 0 || i + 1 >= args.Length) && (f < 0 || f + 1 >= args.Length)) return;
        var go = new GameObject("Phase5Verify");
        DontDestroyOnLoad(go);
        var v = go.AddComponent<Phase5Verify>();
        v.faceMode = f >= 0;
        v.folder = args[v.faceMode ? f + 1 : i + 1];
    }

    void Awake()
    {
        Application.runInBackground = true;
        Application.logMessageReceived += (msg, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errors++;
                report.Add($"[{type}] {msg}\n{stack}");
            }
        };
        // The tour is tested on purpose below; it must not pop up by itself in the other checks
        PlayerPrefs.SetInt("VRPhotoStudio.TourSeen.Sandbox", 1);
        PlayerPrefs.SetInt("VRPhotoStudio.TourSeen.Learning", 1);
    }

    void Start() => StartCoroutine(faceMode ? FaceTest() : Run());

    // Face close-ups of one Dome key light with different shadow settings
    IEnumerator FaceTest()
    {
        Directory.CreateDirectory(folder);
        yield return Load("Scene3_4_5_Workspace", "Sandbox");
        var lights = StudioLightManager.Instance;
        var models = StudioModelManager.Instance;
        var cam = FindAnyObjectByType<CameraParameterController>();
        var model = models.Selected;
        var head = model.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head).position + Vector3.up * 0.06f;
        cam.SetSettings(85f, 3, 4, 0, 5500f, 1.1f);
        cam.SetView(head + new Vector3(0, 0, 1.1f), Quaternion.LookRotation(Vector3.back));
        while (lights.Lights.Count > 0) lights.Remove(lights.Lights[0]);
        var key = lights.AddLight(LightModifier.Dome, 45f, 1.6f, 2.1f);
        lights.SetRoomLight(0.08f);
        yield return new WaitForSeconds(1f);
        var basePos = key.Sources.Select(l => l.transform.localPosition).ToArray();
        float[] spreads = { 1f, 0.35f, 0.35f, 0f, 1f };
        int[] res = { 0, 0, 2048, 2048, 2048 };
        float[] angles = { 45f, 70f };
        foreach (float ang in angles)
        {
            key.angle = ang;
            lights.UpdateNow();
            for (int v = 0; v < spreads.Length; v++)
            {
                for (int k = 0; k < key.Sources.Count; k++)
                {
                    var lp = basePos[k];
                    key.Sources[k].transform.localPosition = new Vector3(lp.x * spreads[v], lp.y * spreads[v], lp.z);
                    var d = key.Sources[k].GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                    if (d == null) d = key.Sources[k].gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
                    var field = typeof(UnityEngine.Rendering.Universal.UniversalAdditionalLightData).GetField("m_AdditionalLightsShadowResolutionTier",
                        System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    field?.SetValue(d, res[v] > 0 ? -1 : 2);
                    if (res[v] > 0) key.Sources[k].shadowCustomResolution = res[v];
                }
                yield return Shot($"face_a{ang:0}_v{v}_spread{spreads[v]:0.00}_res{res[v]}");
            }
        }
        File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
        Application.Quit();
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForSeconds(0.4f);
        yield return new WaitForEndOfFrame();
        var tex = ScreenCapture.CaptureScreenshotAsTexture();
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());
        Destroy(tex);
        report.Add("shot " + name);
    }

    // Opens the guided tour and takes a picture of the given steps
    IEnumerator Tour(string tag, int[] shots)
    {
        WorkspaceExtrasUI.Instance.StartTour();
        yield return new WaitForSeconds(0.3f);
        Check("tour open " + tag, GuidedTour.IsOpen);
        int at = 0;
        foreach (int target in shots)
        {
            while (at < target) { Click("Btn_TourNext"); at++; yield return null; }
            yield return Shot($"tour_{tag}_{target:00}");
        }
        Click("Btn_TourSkip");
        yield return new WaitForSeconds(0.2f);
        Check("tour closed " + tag, !GuidedTour.IsOpen);
    }

    void Check(string what, bool ok) => report.Add((ok ? "PASS " : "FAIL ") + what);

    IEnumerator Load(string scene, string mode = null)
    {
        if (mode != null) StudioSession.SetMode(mode);
        SceneManager.LoadScene(scene);
        yield return new WaitForSeconds(1.5f);
    }

    static T Find<T>(string name) where T : Component =>
        FindObjectsByType<T>(FindObjectsInactive.Include).FirstOrDefault(c => c.name == name);

    static void Click(string name)
    {
        var b = Find<Button>(name);
        if (b != null) b.onClick.Invoke(); else Debug.LogError("Phase5Verify: button not found " + name);
    }

    IEnumerator Run()
    {
        Directory.CreateDirectory(folder);
        yield return new WaitForSeconds(1.5f);
        report.Add($"screen {Screen.width}x{Screen.height}");
        yield return Shot("01_home");
        yield return Load("Scene2_ModeSelection");
        yield return Shot("02_mode");
        foreach (var sc in FindObjectsByType<UnityEngine.UI.CanvasScaler>(FindObjectsSortMode.None))
            Check($"menu canvas scales with screen ({sc.name})", sc.uiScaleMode == UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize);

        // ---------------- Sandbox
        yield return Load("Scene3_4_5_Workspace", "Sandbox");
        yield return Shot("03_sandbox_camera");
        yield return Tour("sandbox", new[] { 2, 3, 5, 7 });
        {
            // Drone controls: pad forward, roll, level, look at model
            var c = FindAnyObjectByType<CameraParameterController>();
            Vector3 p0 = c.transform.position;
            c.padMove = Vector3.forward; yield return new WaitForSecondsRealtime(0.5f); c.padMove = Vector3.zero;
            Vector3 p1 = c.transform.position;
            Check($"pad forward moves camera ({Vector3.Distance(p0, p1):0.00} m, height same {Mathf.Abs(p1.y - p0.y) < 0.01f})", Vector3.Distance(p0, p1) > 0.2f && Mathf.Abs(p1.y - p0.y) < 0.01f);
            c.padMove = Vector3.up; yield return new WaitForSecondsRealtime(0.3f); c.padMove = Vector3.zero;
            Check($"pad up raises camera ({c.transform.position.y - p1.y:0.00} m)", c.transform.position.y - p1.y > 0.1f);
            c.padRoll = 1f; yield return new WaitForSecondsRealtime(0.5f); c.padRoll = 0f;
            Check($"roll ({c.Roll:0} deg)", Mathf.Abs(c.Roll) > 5f);
            yield return Shot("03b_camera_rolled");
            c.LevelHorizon();
            Check($"level horizon ({c.Roll:0} deg)", Mathf.Abs(c.Roll) < 0.5f);
            c.LookAtModel();
            var head = StudioModelManager.Instance.Selected.Head.position;
            float ang = Vector3.Angle(c.transform.forward, head - c.transform.position);
            Check($"look at model ({ang:0.0} deg off)", ang < 1f);
            Check("old tool buttons hidden", GameObject.Find("Btn_Rotate") == null);
            Check("camera pad built", GameObject.Find("MovePad") != null && GameObject.Find("Btn_LookAtModel") != null);
            yield return Shot("03c_camera_pad");
            c.ResetCameraPosition();
            yield return new WaitForSecondsRealtime(0.3f);
        }
        var tabs = FindAnyObjectByType<SidebarTabs>();
        Check("Studio tab added", tabs != null && tabs.tabs.Length == 4);

        tabs.Show(1);
        var lights = StudioLightManager.Instance;
        var history = StudioHistory.Instance;
        Check("history exists", history != null);
        yield return new WaitForSeconds(0.5f);
        var key = lights.Lights[0];
        float before = key.angle;
        lights.MoveTo(key, new Vector3(-2.5f, 0f, 1.5f));
        yield return new WaitForSeconds(0.6f);
        float moved = key.angle;
        Check($"light moved ({before:0} -> {moved:0})", Mathf.Abs(Mathf.DeltaAngle(before, moved)) > 5f);
        history.Undo();
        yield return new WaitForSeconds(0.3f);
        Check($"undo restores angle ({lights.Lights[0].angle:0} == {before:0})", Mathf.Abs(Mathf.DeltaAngle(lights.Lights[0].angle, before)) < 1f);
        history.Redo();
        yield return new WaitForSeconds(0.3f);
        Check($"redo re-applies angle ({lights.Lights[0].angle:0} == {moved:0})", Mathf.Abs(Mathf.DeltaAngle(lights.Lights[0].angle, moved)) < 1f);
        lights.AddLight(LightModifier.HoneycombGrid, -60f, 2.5f, 2.2f);
        lights.AddReflector();
        lights.Rename(lights.Selected, "Hair Bounce");
        yield return new WaitForSeconds(0.6f);
        yield return Shot("04_lights");

        tabs.Show(2);
        yield return new WaitForSeconds(0.3f);
        yield return Shot("05_model");
        var models = StudioModelManager.Instance;
        var look = models.Selected.Appearance;
        Check("model appearance", look != null);
        look.SetColor(ModelAppearance.Part.Top, ModelAppearance.Palettes[2][4]);
        look.SetPattern(ModelAppearance.Part.Top, 1);
        look.SetHeight(165f);
        models.SetPose(7); // Crossed Arms
        var second = models.AddModel();
        if (second != null) { models.Select(second); models.SetPose(9); models.SetFacing(-40f); }
        models.Rename(models.Selected, "Aisyah");
        models.Selected.Appearance.SetColor(ModelAppearance.Part.Skin, ModelAppearance.Palettes[0][6]);
        models.Selected.Appearance.SetColor(ModelAppearance.Part.Hair, ModelAppearance.Palettes[1][4]);
        yield return new WaitForSeconds(0.8f);
        var scroll = tabs.pages[2].GetComponent<ScrollRect>();
        if (scroll != null) scroll.verticalNormalizedPosition = 0f;
        yield return Shot("06_model_custom");

        tabs.Show(3);
        var room = StudioRoom.Instance;
        room.ApplyPreset(4);
        var props = StudioPropManager.Instance;
        props.Add(StudioProp.Kind.Chair);
        props.Add(StudioProp.Kind.Plant);
        props.Add(StudioProp.Kind.FlowerVase);
        yield return new WaitForSeconds(0.8f);
        yield return Shot("07_studio_loft");
        room.ApplyPreset(7);
        room.SetBackdrop(StudioRoom.Backdrop.PaintedMuslin);
        room.SetBackdropColor(StudioRoom.BackdropPalette[13]);
        scroll = tabs.pages[3].GetComponent<ScrollRect>();
        if (scroll != null) scroll.verticalNormalizedPosition = 0f;
        yield return new WaitForSeconds(0.8f);
        yield return Shot("08_studio_muslin");

        room.ApplyPreset(1);
        yield return new WaitForSeconds(0.8f);
        yield return Shot("08b_studio_highkey");

        // Picking next to a light (screen-space fallback)
        var cam = FindAnyObjectByType<CameraParameterController>();
        Check("viewfinder screen mapping", cam.WorldToViewfinderScreen(lights.Lights[0].Head.position, out var sp));
        report.Add($"key light on screen at {sp}");

        Click("Btn_ResetAll");
        yield return new WaitForSeconds(0.3f);
        Check("confirm dialog open", ConfirmDialog.IsOpen);
        yield return Shot("09_confirm_reset");
        Click("Btn_DialogConfirm");
        yield return new WaitForSeconds(0.8f);
        Check($"reset all: lights {lights.Lights.Count}, models {models.Count}, props {props.Props.Count}",
              lights.Lights.Count == 1 && models.Count == 1 && props.Props.Count == 0);
        Check("reset all: backdrop back to paper", room.backdrop == StudioRoom.Backdrop.SeamlessPaper);
        history.Undo();
        yield return new WaitForSeconds(0.6f);
        Check($"undo after reset brings back props ({props.Props.Count})", props.Props.Count == 3);
        tabs.Show(1);
        yield return Shot("10_after_undo_reset");

        // ---------------- Learning Mode
        yield return Load("Scene3_4_5_Workspace", "Tutorial");
        yield return Shot("12_learning_picker");
        yield return Tour("learning", new[] { 1, 4, 6, 7 });
        FindAnyObjectByType<TutorialPanelUI>().lessonDropdown.value = 1; // Learning Module menu
        yield return new WaitForSeconds(0.8f);
        var tm = TutorialManager.Instance;
        Check("lesson started", tm.Lesson != null);
        Check("goal photo rendered", tm.GoalPhoto != null);
        yield return Shot("13_lesson_info_goal");
        tm.NextStep(); tm.NextStep();
        yield return new WaitForSeconds(0.8f);
        yield return Shot("14_lesson_move_diagram");
        tm.NextStep();
        yield return new WaitForSeconds(0.8f);
        yield return Shot("15_lesson_height");
        tm.StartLesson(3); // short lighting: facing step
        tm.NextStep(); tm.NextStep();
        yield return new WaitForSeconds(0.8f);
        yield return Shot("16_lesson_facing");

        yield return Load("Scene6_7_PreviewEvaluation");
        yield return Shot("17_preview_scene");

        report.Add($"errors logged: {errors}");
        File.WriteAllLines(Path.Combine(folder, "report.txt"), report);
        Application.Quit();
    }
}
