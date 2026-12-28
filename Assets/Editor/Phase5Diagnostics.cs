using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Read-only dump of the workspace scene (hierarchy, room objects, model materials) for planning Phase 5.
public static class Phase5Diagnostics
{
    public static void Dump()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Scene3_4_5_Workspace.unity", OpenSceneMode.Single);
        var sb = new StringBuilder();
        foreach (var root in scene.GetRootGameObjects()) Walk(root.transform, 0, sb);

        sb.AppendLine("\n=== Renderers (non-UI) ===");
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            if (r is LineRenderer) continue;
            var b = r.bounds;
            sb.AppendLine($"{Path(r.transform)}  [{r.GetType().Name}] bounds c={b.center} s={b.size}");
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) { sb.AppendLine("   mat: null"); continue; }
                var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
                string col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "";
                sb.AppendLine($"   mat: {m.name} shader={m.shader.name} tex={(tex != null ? tex.name + " " + AssetDatabase.GetAssetPath(tex) : "-")} col={col} path={AssetDatabase.GetAssetPath(m)}");
            }
            if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                sb.AppendLine($"   mesh: {smr.sharedMesh.name} submeshes={smr.sharedMesh.subMeshCount}");
        }
        System.IO.File.WriteAllText("Logs/phase5_dump.txt", sb.ToString());
        Debug.Log("[Phase5Diag] wrote Logs/phase5_dump.txt");
    }

    static void Walk(Transform t, int depth, StringBuilder sb)
    {
        if (depth > 7) return;
        var comps = string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name));
        string extra = "";
        if (!(t is RectTransform)) extra = $" pos={t.position} scl={t.lossyScale}";
        sb.AppendLine(new string(' ', depth * 2) + t.name + (t.gameObject.activeSelf ? "" : " (off)") + " {" + comps + "}" + extra);
        // Don't descend into the skeleton
        if (t.GetComponent<Animator>() != null) { foreach (Transform c in t) if (c.GetComponent<Renderer>() != null) sb.AppendLine(new string(' ', depth * 2 + 2) + c.name + " {renderer}"); return; }
        foreach (Transform c in t) Walk(c, depth + 1, sb);
    }

    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
}
