using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Phase 5 (polish). The new features are added at runtime by Phase5Bootstrap, so the scenes
// do not need to change. This menu only makes Edit mode match Play mode:
//  - writes the theme sprites (rounded corners, circle, ring, triangle) to Assets/Resources/UI
//  - applies the dark theme to the four scenes and saves them
// Tools > VR Photo Studio > Apply Phase 5 Theme To Scenes, or -executeMethod Phase5SceneSetup.RunBatch.
public static class Phase5SceneSetup
{
    const string SpriteFolder = "Assets/Resources/UI";
    static readonly string[] Scenes =
    {
        "Assets/Scenes/Scene1_HomeMenu.unity",
        "Assets/Scenes/Scene2_ModeSelection.unity",
        "Assets/Scenes/Scene3_4_5_Workspace.unity",
        "Assets/Scenes/Scene6_7_PreviewEvaluation.unity",
    };

    [MenuItem("Tools/VR Photo Studio/Apply Phase 5 Theme To Scenes")]
    public static void RunFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Run();
    }

    public static void RunBatch() => Run();

    static void Run()
    {
        WriteSprites();
        foreach (var path in Scenes)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var canvas in root.GetComponentsInChildren<Canvas>(true))
                    if (canvas.isRootCanvas)
                    {
                        UITheme.Apply(canvas.transform);
                        UITheme.ApplySelectionColours(canvas.transform);
                    }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Phase5] Theme applied to " + path);
        }
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/VR Photo Studio/Write Phase 5 UI Sprites")]
    public static void WriteSprites()
    {
        Directory.CreateDirectory(SpriteFolder);
        foreach (var name in new[] { UITheme.RoundedName, UITheme.CircleName, UITheme.RingName, UITheme.TriangleName, UITheme.SquareName })
        {
            string file = $"{SpriteFolder}/{name}.png";
            var tex = UITheme.MakeTexture(name);
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(file, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(file);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.spriteBorder = UITheme.BorderFor(name);
            importer.SaveAndReimport();
        }
        Debug.Log("[Phase5] UI sprites written to " + SpriteFolder);
    }
}
