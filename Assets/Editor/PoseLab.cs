using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Renders every pose preset (front and side view) into one contact sheet, to check the poses
// without entering Play mode. Tools > VR Photo Studio > Render Pose Sheet, or
// -executeMethod PoseLab.RenderSheet. Writes Logs/pose_sheet.png. Does not save the scene.
public static class PoseLab
{
    [MenuItem("Tools/VR Photo Studio/Render Pose Sheet")]
    public static void RenderSheet() => Render(PosePresets.All, "Logs/pose_sheet.png");

    static Dictionary<string, float> Arm(string side, float a, float b, float c, float d) => new Dictionary<string, float>
    {
        { side + " Arm Down-Up", a }, { side + " Arm Front-Back", b }, { side + " Arm Twist In-Out", c }, { side + " Forearm Stretch", d },
    };
    static Dictionary<string, float> M(params Dictionary<string, float>[] parts)
    {
        var r = new Dictionary<string, float>();
        foreach (var p in parts) foreach (var kv in p) r[kv.Key] = kv.Value;
        return r;
    }
    static PosePresets.Preset Both(string n, float a, float b, float c, float d, Dictionary<string, float> extra = null) =>
        new PosePresets.Preset(n, M(Arm("Left", a, b, c, d), Arm("Right", a, b, c, d), extra ?? new Dictionary<string, float>()));

    // Trial values while tuning new poses
    public static void RenderCandidates()
    {
        var walk = new Dictionary<string, float>
        {
            { "Left Upper Leg Front-Back", 0.1f }, { "Left Lower Leg Stretch", 0.95f },
            { "Right Upper Leg Front-Back", -0.14f }, { "Right Lower Leg Stretch", 0.75f }, { "Right Foot Up-Down", -0.35f },
        };
        var arms = M(Arm("Left", -0.68f, -0.3f, 0f, 0.85f), Arm("Right", -0.68f, 0.3f, 0f, 0.65f));
        var list = new[]
        {
            Both("Cross G", -0.6f, 0.15f, -0.4f, 0.0f),
            Both("Cross H", -0.55f, 0.25f, -0.55f, -0.2f),
            Both("Cross I", -0.6f, 0.3f, -0.3f, -0.3f),
            Both("Cross J", -0.5f, 0.35f, -0.6f, -0.1f),
            Both("Pocket E", -0.65f, 0.05f, -0.6f, 0.35f),
            Both("Pocket F", -0.7f, -0.1f, -0.7f, 0.45f),
            Both("Pocket G", -0.62f, 0.0f, -0.8f, 0.3f),
            Both("Pocket H", -0.72f, -0.2f, -0.5f, 0.55f),
            new PosePresets.Preset("Walk C", M(arms, walk)),
            new PosePresets.Preset("Walk D", M(arms, walk, new Dictionary<string, float> { { "Left Upper Leg Front-Back", 0.16f }, { "Right Upper Leg Front-Back", -0.2f }, { "Right Lower Leg Stretch", 0.6f } })),
            Both("Cross K", -0.6f, 0.2f, -0.5f, 0.15f),
            Both("Cross L", -0.55f, 0.4f, -0.45f, -0.05f),
        };
        Render(list, "Logs/pose_candidates.png");
    }

    // ------------------------------------------------------------ solver
    // Finds limb muscle values that put the hand / foot (and elbow / knee) on target points
    // given in the model's own space (x = model's right, y = up, z = forward).
    class Rig
    {
        public Animator animator; public Transform model, hips; public HumanPoseHandler handler; public HumanPose pose;
        public float[] rest; public Vector3 bodyPos, hipsPos; public Quaternion bodyRot, hipsRot;
        public Dictionary<string, int> names = new Dictionary<string, int>();

        public void Apply(Dictionary<string, float> values)
        {
            var m = (float[])rest.Clone();
            foreach (var kv in PosePresets.Baseline.Concat(values)) if (names.TryGetValue(kv.Key, out int i)) m[i] = kv.Value;
            pose.bodyPosition = bodyPos; pose.bodyRotation = bodyRot; pose.muscles = m;
            handler.SetHumanPose(ref pose);
            model.position = Vector3.zero; model.rotation = Quaternion.identity;
            hips.localPosition = hipsPos; hips.localRotation = hipsRot;
        }
        public Vector3 Bone(HumanBodyBones b) => model.InverseTransformPoint(animator.GetBoneTransform(b).position);
        public float RestValue(string muscle) => names.TryGetValue(muscle, out int i) ? rest[i] : 0f;
    }

    static Rig OpenRig()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Scene3_4_5_Workspace.unity", OpenSceneMode.Single);
        var r = new Rig();
        r.animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude).First(a => a.avatar != null && a.avatar.isHuman);
        r.model = r.animator.transform;
        r.model.position = Vector3.zero; r.model.rotation = Quaternion.identity;
        for (int i = 0; i < HumanTrait.MuscleCount; i++) r.names[HumanTrait.MuscleName[i]] = i;
        r.handler = new HumanPoseHandler(r.animator.avatar, r.model);
        r.pose = new HumanPose();
        r.handler.GetHumanPose(ref r.pose);
        r.rest = (float[])r.pose.muscles.Clone();
        r.bodyPos = r.pose.bodyPosition; r.bodyRot = r.pose.bodyRotation;
        r.hips = r.animator.GetBoneTransform(HumanBodyBones.Hips);
        r.hipsPos = r.hips.localPosition; r.hipsRot = r.hips.localRotation;
        return r;
    }

    static float[] Solve(Rig rig, Dictionary<string, float> fixedValues, string[] muscles, float[] start,
                         (HumanBodyBones bone, Vector3 target, float weight)[] goals)
    {
        var x = (float[])start.Clone();
        float Cost(float[] v)
        {
            var d = new Dictionary<string, float>(fixedValues);
            for (int i = 0; i < muscles.Length; i++) d[muscles[i]] = v[i];
            rig.Apply(d);
            float c = 0f;
            foreach (var g in goals) c += g.weight * (rig.Bone(g.bone) - g.target).sqrMagnitude;
            return c;
        }
        float best = Cost(x);
        for (float step = 0.25f; step > 0.004f; step *= 0.5f)
        {
            for (int iter = 0; iter < 40; iter++)
            {
                bool improved = false;
                for (int i = 0; i < x.Length; i++)
                    foreach (float dir in new[] { 1f, -1f })
                    {
                        var t = (float[])x.Clone();
                        t[i] = Mathf.Clamp(t[i] + dir * step, -1f, 1f);
                        float c = Cost(t);
                        if (c < best - 1e-7f) { best = c; x = t; improved = true; }
                    }
                if (!improved) break;
            }
        }
        Debug.Log($"[PoseLab] solved {string.Join(",", muscles.Select((m, i) => m + "=" + x[i].ToString("0.00")))}  cost={best:0.0000}");
        return x;
    }

    static string[] ArmMuscles(string side) => new[] { side + " Arm Down-Up", side + " Arm Front-Back", side + " Arm Twist In-Out", side + " Forearm Stretch" };
    static string[] LegMuscles(string side) => new[] { side + " Upper Leg Front-Back", side + " Lower Leg Stretch", side + " Foot Up-Down" };

    public static void SolvePoses()
    {
        var rig = OpenRig();
        rig.Apply(new Dictionary<string, float>());
        var lines = new List<string>();
        void Log(string s) { lines.Add(s); Debug.Log("[PoseLab] " + s); }
        foreach (var b in new[] { HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                                  HumanBodyBones.RightUpperArm, HumanBodyBones.RightHand, HumanBodyBones.Chest, HumanBodyBones.Hips,
                                  HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
            Log($"rest {b}: {rig.Bone(b):F3}");
        foreach (var n in LegMuscles("Left").Concat(LegMuscles("Right")).Concat(ArmMuscles("Left"))) Log($"rest muscle {n} = {rig.RestValue(n):0.00}");

        Vector3 ls = rig.Bone(HumanBodyBones.LeftUpperArm), rs = rig.Bone(HumanBodyBones.RightUpperArm);
        Vector3 lHip = rig.Bone(HumanBodyBones.LeftUpperLeg), rHip = rig.Bone(HumanBodyBones.RightUpperLeg);
        Vector3 lFoot = rig.Bone(HumanBodyBones.LeftFoot), rFoot = rig.Bone(HumanBodyBones.RightFoot);
        float chestY = ls.y - 0.22f;
        var none = new Dictionary<string, float>();

        // Crossed arms: right hand on the left upper arm, left hand tucked under the right elbow
        var right = Solve(rig, none, ArmMuscles("Right"), new[] { -0.6f, 0.3f, -0.3f, -0.2f }, new[]
        {
            (HumanBodyBones.RightHand, new Vector3(ls.x * 0.85f, chestY + 0.02f, 0.2f), 1f),
            (HumanBodyBones.RightLowerArm, new Vector3(rs.x * 1.15f, chestY - 0.1f, 0.14f), 0.6f),
        });
        var left = Solve(rig, none, ArmMuscles("Left"), new[] { -0.6f, 0.3f, -0.3f, -0.2f }, new[]
        {
            (HumanBodyBones.LeftHand, new Vector3(rs.x * 0.8f, chestY - 0.07f, 0.13f), 1f),
            (HumanBodyBones.LeftLowerArm, new Vector3(ls.x * 1.15f, chestY - 0.12f, 0.12f), 0.6f),
        });
        Log($"CROSS R {string.Join(", ", right.Select(v => v.ToString("0.00")))} | L {string.Join(", ", left.Select(v => v.ToString("0.00")))}");

        // Hands in front pockets: hand by the hip, a little forward; elbow out and slightly back
        var pr = Solve(rig, none, ArmMuscles("Right"), new[] { -0.7f, 0f, -0.5f, 0.4f }, new[]
        {
            (HumanBodyBones.RightHand, new Vector3(rHip.x + 0.04f * Mathf.Sign(rHip.x), rHip.y - 0.06f, 0.09f), 1f),
            (HumanBodyBones.RightLowerArm, new Vector3(rs.x * 1.35f, rHip.y + 0.22f, -0.06f), 0.5f),
        });
        Log($"POCKET R {string.Join(", ", pr.Select(v => v.ToString("0.00")))}");

        // Walking: left foot a step forward, right foot back with the heel up
        var lw = Solve(rig, none, LegMuscles("Left"), new[] { rig.RestValue("Left Upper Leg Front-Back"), 0.9f, 0f }, new[]
        {
            (HumanBodyBones.LeftFoot, new Vector3(lFoot.x, lFoot.y + 0.03f, lFoot.z + 0.28f), 1f),
        });
        var rw = Solve(rig, none, LegMuscles("Right"), new[] { rig.RestValue("Right Upper Leg Front-Back"), 0.7f, 0f }, new[]
        {
            (HumanBodyBones.RightFoot, new Vector3(rFoot.x, rFoot.y + 0.1f, rFoot.z - 0.3f), 1f),
            (HumanBodyBones.RightToes, new Vector3(rFoot.x, 0.03f, rFoot.z - 0.18f), 0.5f),
        });
        Log($"WALK L {string.Join(", ", lw.Select(v => v.ToString("0.00")))} | R {string.Join(", ", rw.Select(v => v.ToString("0.00")))}");
        File.WriteAllLines("Logs/pose_solve.txt", lines);
        rig.handler.Dispose();
    }

    static void Render(PosePresets.Preset[] presets, string outPath)
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Scene3_4_5_Workspace.unity", OpenSceneMode.Single);
        var animator = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude).First(a => a.avatar != null && a.avatar.isHuman);
        var model = animator.transform;
        model.position = Vector3.zero;
        model.rotation = Quaternion.identity;

        var names = new Dictionary<string, int>();
        for (int i = 0; i < HumanTrait.MuscleCount; i++) names[HumanTrait.MuscleName[i]] = i;

        var handler = new HumanPoseHandler(animator.avatar, model);
        var pose = new HumanPose();
        handler.GetHumanPose(ref pose);
        var rest = (float[])pose.muscles.Clone();
        Vector3 bodyPos = pose.bodyPosition;
        Quaternion bodyRot = pose.bodyRotation;
        var hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        Vector3 hipsPos = hips.localPosition;
        Quaternion hipsRot = hips.localRotation;

        // Plain lighting for the sheet
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude)) l.enabled = false;
        var lightGo = new GameObject("SheetLight");
        var sun = lightGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 2.2f;
        lightGo.transform.rotation = Quaternion.Euler(30, 150, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.5f);

        var camGo = new GameObject("SheetCamera");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 38f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.17f, 0.19f);
        const int tw = 240, th = 360, cols = 4;
        var rt = new RenderTexture(tw, th, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;

        int count = presets.Length;
        int rows = Mathf.CeilToInt(count / (float)cols);
        var sheet = new Texture2D(tw * 2 * cols, th * rows, TextureFormat.RGB24, false);
        var read = new Texture2D(tw, th, TextureFormat.RGB24, false);
        var missing = new HashSet<string>();

        for (int p = 0; p < count; p++)
        {
            var m = (float[])rest.Clone();
            foreach (var kv in PosePresets.Baseline.Concat(presets[p].muscles))
            {
                if (names.TryGetValue(kv.Key, out int idx)) m[idx] = kv.Value; else missing.Add(kv.Key);
            }
            pose.bodyPosition = bodyPos;
            pose.bodyRotation = bodyRot;
            pose.muscles = m;
            handler.SetHumanPose(ref pose);
            model.position = Vector3.zero;
            model.rotation = Quaternion.identity;
            hips.localPosition = hipsPos;
            hips.localRotation = hipsRot;

            // Skinning is not updated before an editor render: bake the posed meshes instead
            var baked = new List<GameObject>();
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh = new Mesh();
                smr.BakeMesh(mesh, true);
                var go = new GameObject("Baked");
                go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                smr.enabled = false;
                baked.Add(go);
            }
            if (p == 0) cam.Render(); // warm-up

            for (int view = 0; view < 2; view++)
            {
                Vector3 eye = view == 0 ? new Vector3(0, 1.0f, 3.6f) : new Vector3(3.6f, 1.0f, 0);
                cam.transform.position = eye;
                cam.transform.LookAt(new Vector3(0, 0.92f, 0));
                cam.Render();
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, tw, th), 0, 0);
                read.Apply();
                RenderTexture.active = null;
                int col = p % cols, row = rows - 1 - p / cols;
                sheet.SetPixels((col * 2 + view) * tw, row * th, tw, th, read.GetPixels());
            }
            foreach (var go in baked) Object.DestroyImmediate(go);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.enabled = true;
        }
        sheet.Apply();
        File.WriteAllBytes(outPath, sheet.EncodeToPNG());
        handler.Dispose();
        Debug.Log($"[PoseLab] wrote {outPath} ({count} poses). Missing muscles: {string.Join(", ", missing)}");
        if (missing.Count > 0) Debug.Log("[PoseLab] Muscle names: " + string.Join(" | ", HumanTrait.MuscleName));
    }
}
