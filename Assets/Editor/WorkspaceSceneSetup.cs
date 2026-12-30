using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Saves the finished layout in the scenes, so the Scene view shows what Play shows: panels, tabs and
// top view map, the studio backdrop and floor, the posed and dressed model, and the key light.
// It runs the same set-up code as Play and saves the result. When playing, the code finds these
// objects and connects to them (see SceneUI). Running it again keeps changes made by hand.
// Tools > VR Photo Studio > Save Workspace Layout In Scene, or -executeMethod WorkspaceSceneSetup.RunBatch.
public static partial class WorkspaceSceneSetup
{
    const string Workspace = "Assets/Scenes/Scene3_4_5_Workspace.unity";
    const string AssetFolder = "Assets/StudioScene";
    static readonly string[] Menus =
    {
        "Assets/Scenes/Scene1_HomeMenu.unity",
        "Assets/Scenes/Scene2_ModeSelection.unity",
        "Assets/Scenes/Scene6_7_PreviewEvaluation.unity",
    };

    [MenuItem("Tools/VR Photo Studio/Save Workspace Layout In Scene")]
    public static void RunFromMenu()
    {
        if (Application.isPlaying) { Debug.LogWarning("Stop Play mode first."); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        SetupWorkspace();
    }

    public static void RunBatch()
    {
        WriteSprites();
        foreach (var path in Menus) SetupMenu(path);
        SetupWorkspace();
    }

    // Runs a private start-up method (Awake / Start), which Unity only calls when playing
    static void Call(object target, string method)
    {
        var m = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, System.Type.EmptyTypes, null);
        if (m == null) { Debug.LogError($"[SceneSetup] {target.GetType().Name}.{method} not found"); return; }
        m.Invoke(target, null);
    }

    static T Find<T>() where T : Object => Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);

    static void WriteSprites()
    {
        Phase5SceneSetup.WriteSprites();
        const string file = "Assets/Resources/UI/UI_Soft.png";
        if (File.Exists(file)) return;
        File.WriteAllBytes(file, MenuScreens.MakeSoftTexture().EncodeToPNG());
        AssetDatabase.ImportAsset(file, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(file);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
    }

    // ------------------------------------------------------------ menus
    static void SetupMenu(string path)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        foreach (var canvas in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true)).Where(c => c.isRootCanvas).ToArray())
        {
            if (canvas.TryGetComponent(out SceneUI _)) continue; // done before
            Phase5Bootstrap.MakeResponsive(canvas);
            Canvas.ForceUpdateCanvases();
            UITheme.Apply(canvas.transform);
            UITheme.ApplySelectionColours(canvas.transform);
            MenuScreens.Apply(canvas);
            foreach (var glow in canvas.GetComponentsInChildren<TitleGlow>(true)) Call(glow, "Update");
            canvas.gameObject.AddComponent<SceneUI>();
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[SceneSetup] saved " + path);
    }

    // ------------------------------------------------------------ workspace
    static void SetupWorkspace()
    {
        if (!File.Exists("Assets/Resources/UI/UI_Rounded.png")) WriteSprites();
        var scene = EditorSceneManager.OpenScene(Workspace, OpenSceneMode.Single);
        foreach (var s in Object.FindObjectsByType<SceneUI>(FindObjectsInactive.Include)) s.claimed = s.kept = false;
        StudioSession.CurrentMode = StudioMode.Sandbox;

        // Same order as Play: managers, then room / accessories / history / UI, then every Start
        var lights = Find<StudioLightManager>();
        var models = Find<StudioModelManager>();
        var poses = models.sourceModel.GetComponent<PosePresetController>();
        poses.SaveRestPose();
        Call(poses, "Awake");
        Call(lights, "Awake");
        Call(models, "Awake");

        var room = Find<StudioRoom>();
        var extras = room != null ? room.gameObject : new GameObject("StudioExtras");
        room = SceneUI.Need<StudioRoom>(extras);
        var props = SceneUI.Need<StudioPropManager>(extras);
        props.highlightMaterial = lights.highlightMaterial;
        var history = SceneUI.Need<StudioHistory>(extras);
        var ui = SceneUI.Need<WorkspaceExtrasUI>(extras);

        room.Build();
        Call(props, "Awake");
        Call(history, "Awake");
        var cam = Find<CameraParameterController>();
        if (cam.targetCamera == null) cam.targetCamera = Camera.main;
        ui.Build();

        Call(poses, "Start");
        Call(lights, "Start");
        if (Find<StudioLibrary>() == null) BuildLibrary(lights); // kept as edited when it exists
        Call(Find<LightPanelUI>(), "Start");
        Call(Find<ModelPanelUI>(), "Start");
        models.SetEditing(false);
        Call(Find<SidebarTabs>(), "Start");
        Call(Find<WorkspaceModeController>(), "Start");
        var lessons = Find<TutorialPanelUI>();
        if (lessons != null && lessons.controlsRoot != null) lessons.controlsRoot.SetActive(false);
        cam.ShowStartSettings();

        Canvas.ForceUpdateCanvases();
        Call(Find<CameraPadUI>(), "Update");
        Call(Find<TopViewMap>(), "LateUpdate");

        // Objects that only exist while playing
        foreach (Transform t in models.sourceModel.transform.parent != null ? models.sourceModel.transform.parent.Cast<Transform>().ToArray()
                                                                             : scene.GetRootGameObjects().Select(g => g.transform).ToArray())
            if (t.name.EndsWith("(Template)")) Object.DestroyImmediate(t.gameObject);
        var ring = models.sourceModel.transform.Find("SelectionRing");
        if (ring != null) Object.DestroyImmediate(ring.gameObject);

        SaveGeneratedAssets(room, models.sourceModel);
        room.savedInScene = true;
        ui.savedInScene = true;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[SceneSetup] saved " + Workspace);
    }

    // Materials, the backdrop shape and the painted skin become project assets the scene refers to
    static void SaveGeneratedAssets(StudioRoom room, GameObject model)
    {
        Directory.CreateDirectory(AssetFolder);
        AssetDatabase.Refresh();

        var sweep = room.transform.Find("Backdrop_Sweep");
        var filter = sweep.GetComponent<MeshFilter>();
        if (!AssetDatabase.Contains(filter.sharedMesh))
        {
            filter.sharedMesh = Save(filter.sharedMesh, "BackdropSweep.asset");
            sweep.GetComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }
        var backdrop = Save(sweep.GetComponent<Renderer>().sharedMaterial, "Backdrop.mat");
        sweep.GetComponent<Renderer>().sharedMaterial = backdrop;
        room.transform.Find("Backdrop_Wall").GetComponent<Renderer>().sharedMaterial = backdrop;
        var floor = room.platformCenter.GetComponent<Renderer>();
        floor.sharedMaterial = Save(floor.sharedMaterial, "StudioFloor.mat");

        // ModelAppearance names its copies "<model>_<part>_<kind>"
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var m = r.sharedMaterial;
            if (AssetDatabase.Contains(m)) continue;
            var words = m.name.Split('_');
            int part = System.Array.IndexOf(ModelAppearance.PartNames, words[words.Length - 2]);
            string kind = words[words.Length - 1];
            var saved = Save(m, $"Model_Part{part}_{kind}.mat"); // only strands may have "hair" in the name
            foreach (var other in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                other.sharedMaterials = other.sharedMaterials.Select(x => x == m ? saved : x).ToArray();
        }
    }

    static T Save<T>(T obj, string file) where T : Object
    {
        if (AssetDatabase.Contains(obj)) return obj;
        string path = AssetFolder + "/" + file;
        if (obj is Material mat)
        {
            foreach (var prop in mat.GetTexturePropertyNames())
            {
                var tex = mat.GetTexture(prop) as Texture2D;
                if (tex == Texture2D.whiteTexture) { mat.SetTexture(prop, null); continue; } // no texture = plain white
                if (tex == null || EditorUtility.IsPersistent(tex)) continue;
                string png = path.Replace(".mat", prop + ".png");
                File.WriteAllBytes(png, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);
                if (file.StartsWith("Library_"))
                {
                    var importer = (TextureImporter)AssetImporter.GetAtPath(png);
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    importer.wrapMode = TextureWrapMode.Repeat;
                    importer.anisoLevel = 4;
                    importer.SaveAndReimport();
                }
                mat.SetTexture(prop, AssetDatabase.LoadAssetAtPath<Texture2D>(png));
            }
        }
        var existing = AssetDatabase.LoadAssetAtPath<T>(path);
        if (existing != null)
        {
            // Update in place, so references to it stay valid
            EditorUtility.CopySerialized(obj, existing);
            existing.name = Path.GetFileNameWithoutExtension(file);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        obj.name = Path.GetFileNameWithoutExtension(file);
        AssetDatabase.CreateAsset(obj, path);
        return obj;
    }
}
