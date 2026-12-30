using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

// Lays out the StudioLibrary: one of every object the studio can add, in labelled rows behind the
// studio camera (so it never shows in the viewfinder). See StudioLibrary for how they are used.
public static partial class WorkspaceSceneSetup
{
    static void BuildLibrary(StudioLightManager lights)
    {
        Directory.CreateDirectory(AssetFolder);
        AssetDatabase.Refresh();

        var root = new GameObject("StudioLibrary").transform;
        root.position = new Vector3(0f, 0f, 14f);
        var library = root.gameObject.AddComponent<StudioLibrary>();

        // ---- light modifiers and reflectors, on their stands
        var selected = lights.Selected;
        var row = Row(root, "Light Modifiers", 0f);
        library.modifiers = StudioLightData.Modifiers.Select((m, i) =>
            OnStand(lights, lights.AddLight((LightModifier)i), row, m.name, 5.4f - i * 1.8f)).ToArray();
        row = Row(root, "Reflectors", 0f);
        library.reflectors = StudioLightData.Surfaces.Select((s, i) =>
        {
            var r = lights.AddReflector();
            r.surface = (ReflectorSurface)i;
            r.Refresh();
            return OnStand(lights, r, row, s.name + " Reflector", -1.8f - i * 1.8f);
        }).ToArray();
        lights.Select(selected);

        // ---- accessories
        row = Row(root, "Accessories", 2.4f);
        library.accessories = StudioProp.KindNames.Select((name, i) =>
        {
            var item = Item(row, name, 5.6f - i * 1.6f, 1.5f);
            var parts = new GameObject("Parts").transform;
            parts.SetParent(item, false);
            var p = parts.gameObject.AddComponent<StudioProp>();
            p.kind = (StudioProp.Kind)i;
            p.color = StudioProp.DefaultColors[i];
            p.BuildParts();
            Object.DestroyImmediate(p);
            int n = 0;
            foreach (var group in parts.GetComponentsInChildren<Renderer>().GroupBy(r => r.sharedMaterial).ToArray())
            {
                var saved = Save(group.Key, $"Library_{(StudioProp.Kind)i}_{n++}.mat");
                foreach (var r in group) r.sharedMaterial = saved;
            }
            return parts;
        }).ToArray();

        // ---- backdrops and floors: a sample of each surface
        row = Row(root, "Backdrops", -2.6f);
        library.backdrops = StudioRoom.BackdropNames.Select((name, i) =>
        {
            var b = (StudioRoom.Backdrop)i;
            var preset = StudioRoom.Presets.First(p => p.backdrop == b || b == StudioRoom.Backdrop.WoodPanels);
            var color = b == StudioRoom.Backdrop.WoodPanels ? UITheme.Hex(0xC77B3E) : preset.color;
            return Sample(Item(row, name, 5f - i * 2.5f, 2.75f), new Vector3(0f, 1.2f, 0f), new Vector3(2.1f, 2.4f, 0.05f),
                          StudioRoom.BackdropTexture(b), color, $"Library_Backdrop_{b}.mat");
        }).ToArray();
        row = Row(root, "Floors", 4.6f);
        library.floors = StudioRoom.FloorNames.Select((name, i) =>
        {
            var f = (StudioRoom.Floor)i;
            return Sample(Item(row, name, 5f - i * 2.5f, 0.45f), new Vector3(0f, 0.03f, 0f), new Vector3(2.1f, 0.05f, 1.4f),
                          StudioRoom.FloorTexture(f), StudioRoom.FloorColor(f), $"Library_Floor_{f}.mat");
        }).ToArray();

        // ---- lamps that light only the library
        var lamps = new GameObject("Library Lamps").transform;
        lamps.SetParent(root, false);
        foreach (float z in new[] { 3.4f, 0.2f }) // in front of the accessories, and in front of the backdrops
        foreach (float x in new[] { -4f, 0f, 4f })
        {
            var lamp = new GameObject("Lamp").AddComponent<Light>();
            lamp.transform.SetParent(lamps, false);
            lamp.transform.localPosition = new Vector3(x, 3.6f, z);
            lamp.type = LightType.Point;
            lamp.range = 7f; // does not reach the studio
            lamp.intensity = 14f;
            lamp.shadows = LightShadows.None;
            lamp.lightmapBakeType = LightmapBakeType.Realtime;
        }
    }

    static Transform Row(Transform root, string name, float z)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root, false);
        t.localPosition = new Vector3(0f, 0f, z);
        return t;
    }

    static Transform Item(Transform row, string name, float x, float labelHeight)
    {
        var t = new GameObject(name).transform;
        t.SetParent(row, false);
        t.localPosition = new Vector3(x, 0f, 0f);

        var label = new GameObject("Label").AddComponent<TextMeshPro>();
        label.transform.SetParent(t, false);
        label.transform.SetLocalPositionAndRotation(new Vector3(0f, labelHeight, 0f), Quaternion.Euler(0f, 180f, 0f));
        label.rectTransform.sizeDelta = new Vector2(1.7f, 0.3f);
        label.text = name;
        label.fontSize = 1.3f;
        label.color = UITheme.Warning;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // Moves the stand and head of a finished light to the library; returns the part that is copied
    static Transform OnStand(StudioLightManager lights, StudioLight light, Transform row, string name, float x)
    {
        var item = Item(row, name, x, 2.2f);
        light.height = 1.55f;
        light.Refresh();
        var stand = light.transform.Find("Visual");
        var head = light.Head;
        stand.name = "Stand";
        stand.SetParent(item, false);
        head.SetParent(item, false);
        head.localRotation = Quaternion.identity; // facing the viewer
        lights.Lights.Remove(light);
        Object.DestroyImmediate(light.gameObject);

        var part = head.Find("Modifier");
        foreach (var l in part.GetComponentsInChildren<Light>()) l.enabled = false;
        foreach (var r in part.GetComponentsInChildren<Renderer>()) if (r.name == "Face") r.sharedMaterial = lights.faceMaterial;
        return part;
    }

    static Renderer Sample(Transform item, Vector3 pos, Vector3 size, Texture2D texture, Color color, string file)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Sample";
        go.transform.SetParent(item, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", texture);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0.1f);
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = Save(m, file);
        return r;
    }
}
