using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Builds the browser version. Menu: Tools > VR Photo Studio > Build Web Version, or
// -executeMethod WebBuild.Build -webout <folder>
// Needs the project on an APFS / NTFS drive (player builds fail on exFAT because of "._" files).
public static class WebBuild
{
    [MenuItem("Tools/VR Photo Studio/Build Web Version")]
    public static void Build()
    {
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-webout");
        string output = i >= 0 && i + 1 < args.Length ? args[i + 1] : "WebBuild";

        PlayerSettings.WebGL.template = "PROJECT:VRPhotoStudio";
        // Gzip + fallback loads on any web server, even one without special compression headers
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.WebGL, Il2CppCodeGeneration.OptimizeSize);

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = output,
            target = BuildTarget.WebGL,
            targetGroup = BuildTargetGroup.WebGL,
            options = BuildOptions.None,
        });
        Debug.Log($"[WebBuild] {report.summary.result} -> {Path.GetFullPath(output)} ({report.summary.totalErrors} errors)");
        foreach (var step in report.steps)
            foreach (var m in step.messages.Where(m => m.type == LogType.Error || m.type == LogType.Exception))
                Debug.Log("[WebBuild] " + m.content);
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
