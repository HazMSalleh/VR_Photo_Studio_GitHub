using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds a macOS player for checking Phase 5 (run it with "-p5verify <folder>").
// -executeMethod Phase5Build.BuildMac -p5out <path to .app>
public static class Phase5Build
{
    public static void BuildMac()
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-p5out");
        string output = i >= 0 && i + 1 < args.Length ? args[i + 1] : "Builds/Phase5Verify/VRPhotoStudio.app";
        string[] scenes =
        {
            "Assets/Scenes/Scene1_HomeMenu.unity",
            "Assets/Scenes/Scene2_ModeSelection.unity",
            "Assets/Scenes/Scene3_4_5_Workspace.unity",
            "Assets/Scenes/Scene6_7_PreviewEvaluation.unity",
        };
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.Development,
        });
        Debug.Log($"[Phase5Build] {report.summary.result} -> {output} ({report.summary.totalErrors} errors)");
        foreach (var step in report.steps)
            foreach (var m in step.messages.Where(m => m.type == LogType.Error || m.type == LogType.Exception))
                Debug.Log("[Phase5Build] " + m.content);
    }
}
