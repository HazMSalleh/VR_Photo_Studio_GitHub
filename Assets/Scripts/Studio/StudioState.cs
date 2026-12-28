using System;
using System.Collections.Generic;
using UnityEngine;

// A snapshot of everything the student can change in the studio: camera, lights, models,
// room and props. Used for undo / redo and for the reset buttons.
[Serializable]
public class StudioState
{
    [Flags]
    public enum Parts { Camera = 1, Lights = 2, Models = 4, Room = 8, Props = 16, All = 31 }

    [Serializable]
    public class CameraState
    {
        public Vector3 position;
        public Quaternion rotation;
        public float focalLength, whiteBalance, focus;
        public int aperture, shutter, iso;
    }

    [Serializable]
    public class LightState
    {
        public StudioLight.Kind kind;
        public string name, role;
        public LightModifier modifier;
        public int power, gel;
        public float kelvin;
        public ReflectorSurface surface;
        public float angle, distance, height, tilt, pan;
        public bool autoAim;
    }

    [Serializable]
    public class ModelState
    {
        public string name;
        public float x, z, facing, heightCm;
        public int pose;
        public Color[] colors;
        public int[] patterns;
    }

    [Serializable]
    public class RoomState
    {
        public int preset;
        public StudioRoom.Backdrop backdrop;
        public Color color;
        public StudioRoom.Floor floor;
        public float distance;
    }

    [Serializable]
    public class PropState
    {
        public StudioProp.Kind kind;
        public string name;
        public float x, z, yaw;
        public Color color;
    }

    /// <summary>While true, restored poses jump straight to the pose instead of blending.</summary>
    public static bool InstantPoses;

    public CameraState camera;
    public float roomLight;
    public List<LightState> lights = new List<LightState>();
    public List<ModelState> models = new List<ModelState>();
    public RoomState room;
    public List<PropState> props = new List<PropState>();

    // ------------------------------------------------------------ capture
    public static StudioState Capture()
    {
        var s = new StudioState();

        var cam = UnityEngine.Object.FindAnyObjectByType<CameraParameterController>();
        if (cam != null)
        {
            s.camera = new CameraState
            {
                position = Round(cam.transform.position),
                rotation = cam.transform.rotation,
                focalLength = Mathf.Round(cam.FocalLength * 10f) / 10f,
                aperture = cam.ApertureIndex,
                shutter = cam.ShutterIndex,
                iso = cam.IsoIndex,
                whiteBalance = cam.WhiteBalanceKelvin,
                focus = Mathf.Round(cam.FocusDistance * 100f) / 100f,
            };
        }

        var lights = StudioLightManager.Instance;
        if (lights != null)
        {
            s.roomLight = lights.roomLightLevel;
            foreach (var l in lights.Lights)
                s.lights.Add(new LightState
                {
                    kind = l.kind, name = l.displayName, role = l.role, modifier = l.modifier, power = l.powerIndex, gel = l.gelIndex,
                    kelvin = l.kelvin, surface = l.surface, angle = R(l.angle), distance = R(l.distance), height = R(l.height),
                    tilt = R(l.tilt), pan = R(l.pan), autoAim = l.autoAim,
                });
        }

        var models = StudioModelManager.Instance;
        if (models != null)
        {
            foreach (var m in models.Models)
            {
                var look = m.Appearance;
                s.models.Add(new ModelState
                {
                    name = m.displayName,
                    x = R(m.transform.position.x), z = R(m.transform.position.z), facing = R(m.Facing),
                    pose = m.Poses != null ? m.Poses.CurrentPreset : 0,
                    heightCm = look != null ? look.heightCm : 178f,
                    colors = look != null ? (Color[])look.colors.Clone() : null,
                    patterns = look != null ? (int[])look.patterns.Clone() : null,
                });
            }
        }

        var room = StudioRoom.Instance;
        if (room != null)
            s.room = new RoomState { preset = room.presetIndex, backdrop = room.backdrop, color = room.backdropColor, floor = room.floor, distance = R(room.backdropDistance) };

        var props = StudioPropManager.Instance;
        if (props != null)
            foreach (var p in props.Props)
                s.props.Add(new PropState { kind = p.kind, name = p.displayName, x = R(p.transform.position.x), z = R(p.transform.position.z), yaw = R(p.yaw), color = p.color });

        return s;
    }

    static float R(float v) => Mathf.Round(v * 1000f) / 1000f;
    static Vector3 Round(Vector3 v) => new Vector3(R(v.x), R(v.y), R(v.z));

    public string ToJson() => JsonUtility.ToJson(this);
    public static StudioState FromJson(string json) => JsonUtility.FromJson<StudioState>(json);

    // ------------------------------------------------------------ restore
    public void Apply(Parts parts = Parts.All)
    {
        // Models first: lights are placed around the middle of the models
        if (parts.HasFlag(Parts.Models)) ApplyModels();
        if (parts.HasFlag(Parts.Room)) ApplyRoom();
        if (parts.HasFlag(Parts.Lights)) ApplyLights();
        if (parts.HasFlag(Parts.Props)) ApplyProps();
        if (parts.HasFlag(Parts.Camera)) ApplyCamera();
    }

    void ApplyCamera()
    {
        var cam = UnityEngine.Object.FindAnyObjectByType<CameraParameterController>();
        if (cam == null || camera == null) return;
        cam.SetView(camera.position, camera.rotation);
        cam.SetSettings(camera.focalLength, camera.aperture, camera.shutter, camera.iso, camera.whiteBalance, camera.focus);
    }

    void ApplyLights()
    {
        var mgr = StudioLightManager.Instance;
        if (mgr == null) return;
        var selected = mgr.Selected != null ? mgr.Lights.IndexOf(mgr.Selected) : -1;

        // Same lights in the same order: edit them in place; otherwise rebuild the list
        bool sameShape = mgr.Lights.Count == lights.Count;
        for (int i = 0; sameShape && i < lights.Count; i++) sameShape = mgr.Lights[i].kind == lights[i].kind;
        if (!sameShape)
        {
            for (int i = mgr.Lights.Count - 1; i >= 0; i--) mgr.Remove(mgr.Lights[i]);
            foreach (var ls in lights)
            {
                if (ls.kind == StudioLight.Kind.Light) mgr.AddLight(ls.modifier, ls.angle, ls.distance, ls.height);
                else mgr.AddReflector(ls.angle, ls.distance, ls.height);
            }
        }

        for (int i = 0; i < lights.Count && i < mgr.Lights.Count; i++)
        {
            var l = mgr.Lights[i];
            var ls = lights[i];
            l.displayName = ls.name; l.gameObject.name = ls.name; l.role = ls.role;
            l.modifier = ls.modifier; l.powerIndex = ls.power; l.gelIndex = ls.gel; l.kelvin = ls.kelvin; l.surface = ls.surface;
            l.angle = ls.angle; l.distance = ls.distance; l.height = ls.height; l.tilt = ls.tilt; l.pan = ls.pan; l.autoAim = ls.autoAim;
            l.Refresh();
        }
        mgr.SetRoomLight(roomLight);
        mgr.Select(selected >= 0 && selected < mgr.Lights.Count ? mgr.Lights[selected] : (mgr.Lights.Count > 0 ? mgr.Lights[0] : null));
    }

    void ApplyModels()
    {
        var mgr = StudioModelManager.Instance;
        if (mgr == null || models.Count == 0) return;
        int selected = mgr.Selected != null ? mgr.Models.IndexOf(mgr.Selected) : 0;
        while (mgr.Count > models.Count) mgr.Remove(mgr.Models[mgr.Count - 1]);
        while (mgr.Count < models.Count && mgr.AddModel() != null) { }

        for (int i = 0; i < models.Count && i < mgr.Count; i++)
        {
            var m = mgr.Models[i];
            var ms = models[i];
            m.displayName = ms.name; m.gameObject.name = ms.name;
            m.SetFloorPosition(new Vector3(ms.x, 0f, ms.z));
            m.SetFacing(ms.facing);
            if (m.Poses != null && (InstantPoses || m.Poses.CurrentPreset != ms.pose)) m.Poses.SetPreset(ms.pose, InstantPoses);
            var look = m.Appearance;
            if (look != null)
            {
                if (ms.colors != null && ms.colors.Length == ModelAppearance.PartCount) look.colors = (Color[])ms.colors.Clone();
                if (ms.patterns != null && ms.patterns.Length == ModelAppearance.PartCount) look.patterns = (int[])ms.patterns.Clone();
                look.heightCm = ms.heightCm;
                look.Apply();
            }
        }
        mgr.Select(mgr.Models[Mathf.Clamp(selected, 0, mgr.Count - 1)]);
    }

    void ApplyRoom()
    {
        var room = StudioRoom.Instance;
        if (room == null || this.room == null) return;
        room.presetIndex = this.room.preset;
        room.backdrop = this.room.backdrop;
        room.backdropColor = this.room.color;
        room.floor = this.room.floor;
        room.backdropDistance = this.room.distance;
        room.Apply();
    }

    void ApplyProps()
    {
        var mgr = StudioPropManager.Instance;
        if (mgr == null) return;
        int selected = mgr.Selected != null ? mgr.Props.IndexOf(mgr.Selected) : -1;
        bool sameShape = mgr.Props.Count == props.Count;
        for (int i = 0; sameShape && i < props.Count; i++) sameShape = mgr.Props[i].kind == props[i].kind;
        if (!sameShape)
        {
            mgr.Clear();
            foreach (var ps in props) mgr.Add(ps.kind, new Vector3(ps.x, 0f, ps.z), ps.yaw, ps.color, ps.name);
        }
        for (int i = 0; i < props.Count && i < mgr.Props.Count; i++)
        {
            var p = mgr.Props[i];
            var ps = props[i];
            p.displayName = ps.name; p.gameObject.name = ps.name;
            p.SetFloorPosition(new Vector3(ps.x, 0f, ps.z));
            p.yaw = ps.yaw; p.color = ps.color;
            p.Apply();
        }
        mgr.Select(selected >= 0 && selected < mgr.Props.Count ? mgr.Props[selected] : null);
    }
}
