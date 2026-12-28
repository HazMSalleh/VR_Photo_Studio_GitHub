using System;
using System.Collections.Generic;
using UnityEngine;

// One step of a lesson. A step with no check is an information step (the student presses Next).
public class TutorialStep
{
    public string title;
    public string text;
    public Func<TutorialManager, bool> check;
    /// <summary>Live hint shown under the instruction, e.g. how far the light is from its spot.</summary>
    public Func<TutorialManager, string> feedback;

    [Header("Guides")]
    public string glowLightRole;        // light / reflector to glow green
    public bool glowModel;              // glow the selected model
    public bool hasLightTarget;         // ghost light at angle / distance / height around the model
    public float targetAngle, targetDistance, targetHeight;
    public bool hasFacingTarget;        // arrow showing which way the model should face
    public float targetFacing;
    public string[] uiTargets;          // UI elements (by name) to outline in green

    [Header("Picture of the step (left panel)")]
    public string controlPath;          // e.g. "Lights tab > Height": the control to use
    public float controlMin, controlMax, controlTarget;
    public string controlUnit = "";
    public Func<TutorialManager, float> controlValue; // current value shown on the picture's slider
    public string pictureIcon;          // short caption for steps without a slider, e.g. "Click Focus"

    /// <summary>Does this step's job (used to render the "goal" photo of a lesson).</summary>
    public Action<TutorialManager> applyGoal;

    public bool IsInfo => check == null;
}

public class TutorialLesson
{
    public string name;
    public string summary;
    public Action<TutorialManager> setup;
    public readonly List<TutorialStep> steps = new List<TutorialStep>();
    public string completeText;
}

// The lighting lessons. Angles: 0 = camera side, + = camera left, - = camera right, 180 = behind.
public static class TutorialLessons
{
    const float AngleTolerance = 10f, DistanceTolerance = 0.35f, HeightTolerance = 0.2f;

    public static List<TutorialLesson> Build() => new List<TutorialLesson>
    {
        Rembrandt(), Loop(), Split(), ShortLighting(), ThreePoint(),
    };

    // ---------------------------------------------------------------- lessons
    static TutorialLesson Rembrandt()
    {
        var l = new TutorialLesson
        {
            name = "Rembrandt Lighting",
            summary = "One light high and to the side. It leaves a small triangle of light on the cheek in shadow, like the painter Rembrandt's portraits.",
            setup = t =>
            {
                t.ResetStudio();
                t.SpawnLight("Key", LightModifier.Dome, -70f, 2.6f, 1.5f, 4);
                t.SetFocus(3f);
            },
            completeText = "You made a Rembrandt portrait: one light, 45° to the side and above the eyes. Look for the small triangle of light under the eye on the shadow side.",
        };
        l.steps.Add(Info("Rembrandt lighting", l.summary + "\n\nThe studio has one light, the <b>Key</b> light (a beauty dish). It is glowing green."));
        l.steps.Add(SelectLight("Key"));
        l.steps.Add(MoveLight("Key", 45f, 1.8f, 2.3f, "The key light goes about 45° to the side of the model."));
        l.steps.Add(SetHeight("Key", 2.3f, 45f, 1.8f, "Raise the light above the eyes so it shines down at about 45°. The shadow of the nose then falls across the cheek."));
        l.steps.Add(Info("Find the triangle", "Look at the cheek away from the light: there should be a small <b>triangle of light</b> under the eye.\n\nIf the triangle is missing, move the light a little more to the front. If the whole cheek is lit, move it further round to the side."));
        l.steps.Add(FocalLength(85f));
        l.steps.Add(Focus());
        l.steps.Add(Capture());
        return l;
    }

    static TutorialLesson Loop()
    {
        var l = new TutorialLesson
        {
            name = "Loop Lighting",
            summary = "The most common portrait light. The key light is a little to the side, so the nose casts a small loop-shaped shadow towards the corner of the mouth.",
            setup = t =>
            {
                t.ResetStudio();
                t.SpawnLight("Key", LightModifier.Softbox, -70f, 2.6f, 1.5f, 4);
                t.SpawnReflector("Fill", -110f, 2.4f, 1.2f);
            },
            completeText = "Loop lighting: key light 30° to the side and a bit above the eyes, with a reflector filling the shadows. It flatters most faces.",
        };
        l.steps.Add(Info("Loop lighting", l.summary + "\n\nYou have a softbox <b>Key</b> light and a white <b>reflector</b>."));
        l.steps.Add(MoveLight("Key", 30f, 1.8f, 2.0f, "Drag the key light so it is about 30° to the side, closer to the camera than for Rembrandt."));
        l.steps.Add(SetHeight("Key", 2.0f, 30f, 1.8f, "Raise the light a little above the eyes."));
        l.steps.Add(Info("Look at the nose shadow", "The nose shadow now makes a small <b>loop</b> pointing down towards the corner of the mouth. It should not touch the cheek shadow (that would be Rembrandt)."));
        l.steps.Add(MoveLight("Fill", -50f, 1.3f, 1.2f, "Bring the reflector to the other side of the model. It bounces the key light back into the shadows (fill light)."));
        l.steps.Add(Capture());
        return l;
    }

    static TutorialLesson Split()
    {
        var l = new TutorialLesson
        {
            name = "Split Lighting",
            summary = "The light is directly to the side, so exactly half of the face is lit and the other half is in shadow. Dramatic and moody.",
            setup = t =>
            {
                t.ResetStudio();
                t.SpawnLight("Key", LightModifier.Softbox, -60f, 2.6f, 2.4f, 4);
            },
            completeText = "Split lighting: a hard light at 90° and eye height, with the room dark. Half the face is lit, half is in shadow.",
        };
        l.steps.Add(Info("Split lighting", l.summary));
        l.steps.Add(MoveLight("Key", 90f, 1.5f, 1.6f, "Drag the key light to the side of the model, at 90°."));
        l.steps.Add(SetHeight("Key", 1.6f, 90f, 1.5f, "Lower the light to eye height so the line of light runs straight down the middle of the face."));
        l.steps.Add(Modifier("Key", LightModifier.StandardReflector, "A small, <b>hard</b> light gives a sharper line between light and shadow. Change the modifier to the <b>Standard Reflector</b>."));
        l.steps.Add(RoomLight(0f, "Turn the room light off so the shadow side stays dark."));
        l.steps.Add(Capture());
        return l;
    }

    static TutorialLesson ShortLighting()
    {
        var l = new TutorialLesson
        {
            name = "Short Lighting & Posing",
            summary = "Turn the model, then light the side of the face that is turned <b>away</b> from the camera. The face looks slimmer and more shaped.",
            setup = t =>
            {
                t.ResetStudio();
                t.SpawnLight("Key", LightModifier.Softbox, 80f, 2.6f, 1.6f, 4);
            },
            completeText = "Short lighting: the model is turned 30° and the light hits the far side of the face. Lighting the near side instead is called broad lighting.",
        };
        l.steps.Add(Info("Short lighting", l.summary));
        l.steps.Add(Pose(4, "A relaxed pose with the weight on one leg (<b>Contrapposto</b>) looks natural. Open the Model tab and choose it."));
        l.steps.Add(Facing(-30f, "Turn the model <b>30° to the right</b> with the Facing slider."));
        l.steps.Add(MoveLight("Key", -45f, 1.8f, 2.1f, "Now the side of the face turned away from the camera is on the right. Drag the key light to that side, at 45°."));
        l.steps.Add(SetHeight("Key", 2.1f, -45f, 1.8f, "Raise the light a little above the eyes."));
        l.steps.Add(Capture());
        return l;
    }

    static TutorialLesson ThreePoint()
    {
        var l = new TutorialLesson
        {
            name = "Three-Point Lighting",
            summary = "The classic set-up: a <b>Key</b> light shapes the face, a weaker <b>Fill</b> light softens the shadows and a <b>Rim</b> light from behind separates the model from the background.",
            setup = t =>
            {
                t.ResetStudio();
                t.SpawnLight("Key", LightModifier.Softbox, 100f, 2.6f, 1.6f, 4);
                t.SpawnLight("Fill", LightModifier.Softbox, -100f, 2.6f, 1.6f, 4);
                t.SpawnLight("Rim", LightModifier.HoneycombGrid, 75f, 3.0f, 1.6f, 4);
            },
            completeText = "Three-point lighting: key at 45°, fill on the other side 2 stops weaker, rim from behind. Try changing the fill power to see how dark the shadows become.",
        };
        l.steps.Add(Info("Three-point lighting", l.summary));
        l.steps.Add(MoveLight("Key", 45f, 2.0f, 2.1f, "Start with the key light at 45° to the left."));
        l.steps.Add(MoveLight("Fill", -45f, 2.4f, 1.6f, "Put the fill light on the other side, a bit further away."));
        l.steps.Add(PowerBelow("Fill", "Key", 2, "The fill must be weaker than the key, or there are no shadows to shape the face. Select the Fill light and set its <b>Power</b> at least 2 stops lower than the key (e.g. key 1/4, fill 1/16)."));
        l.steps.Add(MoveLight("Rim", 150f, 1.8f, 2.3f, "Drag the rim light <b>behind</b> the model on the left. It lights the edge of the hair and shoulder."));
        l.steps.Add(SetHeight("Rim", 2.3f, 150f, 1.8f, "Raise the rim light above the head."));
        l.steps.Add(ShallowDepth());
        l.steps.Add(Capture());
        return l;
    }

    // ---------------------------------------------------------------- step builders
    static TutorialStep Info(string title, string text) => new TutorialStep { title = title, text = text };

    static TutorialStep SelectLight(string role) => new TutorialStep
    {
        title = $"Select the {role} light",
        text = $"<b>Click</b> the glowing {role} light in the viewfinder to select it. A green ring appears under the selected light.",
        check = t => t.Lights.Selected != null && t.Lights.Selected.role == role,
        glowLightRole = role,
        controlPath = "Viewfinder  or  Top View map", pictureIcon = $"Click the {role} light",
    };

    static TutorialStep MoveLight(string role, float angle, float distance, float height, string why) => new TutorialStep
    {
        title = $"Place the {role} {(role == "Fill" && distance < 1.5f ? "reflector" : "light")}",
        text = why + $"\n\n<b>Drag</b> it in the viewfinder onto the green marker on the floor ({LightPanelUI.FormatAngle(angle)}, {distance:0.0} m).\nYou can also use the Angle and Distance sliders in the Lights tab.",
        check = t => t.LightNear(role, angle, distance, AngleTolerance, DistanceTolerance),
        feedback = t => t.PlacementFeedback(role, angle, distance),
        glowLightRole = role,
        hasLightTarget = true, targetAngle = angle, targetDistance = distance, targetHeight = height,
        applyGoal = t => { var l = t.Light(role); if (l != null) { l.angle = angle; l.distance = distance; l.Refresh(); } },
    };

    static TutorialStep SetHeight(string role, float height, float angle, float distance, string why) => new TutorialStep
    {
        title = $"Set the {role} light height",
        text = why + $"\n\nSelect the {role} light, open the <b>Lights</b> tab and set <b>Height</b> to {height:0.0} m. The green ghost shows where the head should be.",
        check = t => { var l = t.Light(role); return l != null && Mathf.Abs(l.height - height) <= HeightTolerance; },
        feedback = t => { var l = t.Light(role); return l == null ? "" : $"Height: {l.height:0.0} m  (target {height:0.0} m)"; },
        glowLightRole = role,
        hasLightTarget = true, targetAngle = angle, targetDistance = distance, targetHeight = height,
        uiTargets = new[] { "Row_Height" },
        controlPath = "Lights tab  >  Height", controlMin = StudioLight.MinHeight, controlMax = StudioLight.MaxHeight, controlTarget = height, controlUnit = "m",
        controlValue = t => { var l = t.Light(role); return l != null ? l.height : StudioLight.MinHeight; },
        applyGoal = t => { var l = t.Light(role); if (l != null) { l.height = height; l.Refresh(); } },
    };

    static TutorialStep Modifier(string role, LightModifier modifier, string why) => new TutorialStep
    {
        title = "Change the modifier",
        text = why + $"\n\nSelect the {role} light, then in the <b>Lights</b> tab change <b>Modifier</b>.",
        check = t => { var l = t.Light(role); return l != null && l.modifier == modifier; },
        glowLightRole = role,
        uiTargets = new[] { "Row_Modifier" },
        controlPath = "Lights tab  >  Modifier", pictureIcon = StudioLightData.Modifiers[(int)modifier].name,
        applyGoal = t => { var l = t.Light(role); if (l != null) { l.modifier = modifier; l.Refresh(); } },
    };

    static TutorialStep PowerBelow(string role, string reference, int stops, string why) => new TutorialStep
    {
        title = $"Make the {role} weaker",
        text = why,
        check = t =>
        {
            var l = t.Light(role); var r = t.Light(reference);
            return l != null && r != null && l.powerIndex <= r.powerIndex - stops;
        },
        feedback = t =>
        {
            var l = t.Light(role); var r = t.Light(reference);
            return l == null || r == null ? "" : $"{reference}: {StudioLightData.PowerLabels[r.powerIndex]}   {role}: {StudioLightData.PowerLabels[l.powerIndex]}";
        },
        glowLightRole = role,
        uiTargets = new[] { "Row_Power" },
        controlPath = $"Select {role}  >  Lights tab  >  Power", pictureIcon = $"{role}: {stops} stops below {reference}",
        applyGoal = t =>
        {
            var l = t.Light(role); var r = t.Light(reference);
            if (l != null && r != null) { l.powerIndex = Mathf.Max(0, r.powerIndex - stops); l.Refresh(); }
        },
    };

    static TutorialStep RoomLight(float level, string why) => new TutorialStep
    {
        title = "Room light",
        text = why + "\n\nIn the <b>Lights</b> tab set <b>Room Light</b> to 0%.",
        check = t => t.Lights.roomLightLevel <= level + 0.02f,
        uiTargets = new[] { "Row_RoomLight" },
        controlPath = "Lights tab  >  Room Light", controlMin = 0, controlMax = 100, controlTarget = level * 100f, controlUnit = "%",
        controlValue = t => t.Lights.roomLightLevel * 100f,
        applyGoal = t => t.Lights.SetRoomLight(level),
    };

    static TutorialStep Pose(int preset, string why) => new TutorialStep
    {
        title = "Pose the model",
        text = why,
        check = t => t.Models.Selected != null && t.Models.Selected.Poses != null && t.Models.Selected.Poses.CurrentPreset == preset,
        glowModel = true,
        uiTargets = new[] { "Btn_Pose_" + preset },
        controlPath = "Model tab  >  Pose", pictureIcon = PosePresets.All[preset].name,
        applyGoal = t => { if (t.Models.Selected != null && t.Models.Selected.Poses != null) t.Models.Selected.Poses.SetPreset(preset, true); },
    };

    static TutorialStep Facing(float facing, string why) => new TutorialStep
    {
        title = "Turn the model",
        text = why + " The green arrow on the floor shows the direction.",
        check = t => t.Models.Selected != null && Mathf.Abs(Mathf.DeltaAngle(t.Models.Selected.Facing, facing)) <= 6f,
        feedback = t => t.Models.Selected == null ? "" : $"Facing: {ModelPanelUI.FormatFacing(t.Models.Selected.Facing)}  (target {ModelPanelUI.FormatFacing(facing)})",
        glowModel = true,
        hasFacingTarget = true, targetFacing = facing,
        uiTargets = new[] { "Row_Facing" },
        controlPath = "Model tab  >  Facing", controlMin = -180, controlMax = 180, controlTarget = facing, controlUnit = "°",
        controlValue = t => t.Models.Selected != null ? t.Models.Selected.Facing : 0f,
        applyGoal = t => { if (t.Models.Selected != null) t.Models.Selected.SetFacing(facing); },
    };

    static TutorialStep FocalLength(float mm) => new TutorialStep
    {
        title = "Use a portrait lens",
        text = $"Portraits look most natural with a longer lens: it does not stretch the nose and face. In the <b>Camera</b> tab set <b>Focal Length</b> to about {mm:0} mm.",
        check = t => t.Cam != null && Mathf.Abs(t.Cam.FocalLength - mm) <= 6f,
        feedback = t => t.Cam == null ? "" : $"Focal length: {t.Cam.FocalLength:0} mm  (target {mm:0} mm)",
        uiTargets = new[] { "Row_FocalLength" },
        controlPath = "Camera tab  >  Focal Length", controlMin = 24, controlMax = 200, controlTarget = mm, controlUnit = "mm",
        controlValue = t => t.Cam != null ? t.Cam.FocalLength : 50f,
        applyGoal = t => { if (t.Cam != null) t.Cam.SetSettings(mm, t.Cam.ApertureIndex, t.Cam.ShutterIndex, t.Cam.IsoIndex, t.Cam.WhiteBalanceKelvin, t.Cam.FocusDistance); },
    };

    static TutorialStep Focus() => new TutorialStep
    {
        title = "Focus on the eyes",
        text = "The lens is focused in front of the model, so the face is soft. Press <b>Focus</b> (or use the Focus Distance slider) to focus on the model. Sharp eyes are the most important part of a portrait.",
        check = t => t.FocusIsOnModel(),
        uiTargets = new[] { "Btn_Focus" },
        controlPath = "Viewfinder tools  >  Focus", pictureIcon = "Press Focus",
        applyGoal = t => { if (t.Cam != null) t.Cam.FocusOnModel(); },
    };

    static TutorialStep ShallowDepth() => new TutorialStep
    {
        title = "Blur the background",
        text = "A wide aperture (small f-number) blurs the background. In the <b>Camera</b> tab set <b>Aperture</b> to f/2.8 or wider, then make the <b>shutter speed</b> faster until the exposure meter shows <b>0 EV</b> again.",
        check = t => t.Cam != null && t.Cam.Aperture <= 2.81f && Mathf.Abs(t.Cam.ExposureOffsetEV) < 0.34f,
        feedback = t => t.Cam == null ? "" : $"Aperture f/{t.Cam.Aperture:0.#}   Exposure {t.Cam.ExposureOffsetEV:+0.0;-0.0;0.0} EV",
        uiTargets = new[] { "Row_Aperture", "Row_Shutter" },
        controlPath = "Camera tab  >  Aperture, then Shutter", pictureIcon = "f/2.8  +  faster shutter  =  0 EV",
        applyGoal = t =>
        {
            if (t.Cam == null) return;
            // f/2.8 is two stops wider than f/5.6, so the shutter is two stops faster (1/500)
            t.Cam.SetSettings(t.Cam.FocalLength, 2, 3, t.Cam.IsoIndex, t.Cam.WhiteBalanceKelvin, t.Cam.FocusDistance);
        },
    };

    static TutorialStep Capture() => new TutorialStep
    {
        title = "Take the photo",
        text = WebSupport.Text("Everything is set. Press <b>Capture</b> to take the photo. You can save it to the Desktop from the preview."),
        check = t => t.CapturedThisStep,
        uiTargets = new[] { "Btn_Capture" },
        controlPath = "Bottom bar  >  Capture", pictureIcon = "Press Capture",
    };
}
