using System.Collections.Generic;

// Predefined model poses as Humanoid muscle values (-1..1). The arm values were solved
// against hand/elbow targets on the Mixamo rig, and muscles are rig-independent, so the
// poses also work on other humanoid models. Right/left arm muscles are mirrored by Unity.
public static class PosePresets
{
    public class Preset
    {
        public readonly string name;
        public readonly Dictionary<string, float> muscles;
        public Preset(string name, Dictionary<string, float> muscles) { this.name = name; this.muscles = muscles; }
    }

    // Arm settings: Down-Up, Front-Back, Twist In-Out, Forearm Stretch
    static readonly float[] ArmRelaxed = { -0.7f, 0.1f, 0f, 0.9f };
    static readonly float[] ArmOnHip = { -0.4f, 0.2f, -0.75f, 0f };
    static readonly float[] ArmToChin = { -0.6f, -0.4f, -0.25f, -0.6f };
    static readonly float[] ArmAcrossWaist = { -0.7f, -0.2f, -0.5f, 0.4f };
    static readonly float[] ArmBehindHead = { 1f, -0.2f, 0.75f, -0.6f };
    // Solved with Tools > PoseLab against hand / elbow targets (see Assets/Editor/PoseLab.cs)
    static readonly float[] ArmCrossedRight = { -0.82f, -0.39f, -0.41f, 0.22f };
    static readonly float[] ArmCrossedLeft = { -0.88f, -0.29f, -0.57f, 0.26f };
    static readonly float[] ArmSwingFront = { -0.68f, 0.3f, 0f, 0.65f };
    static readonly float[] ArmSwingBack = { -0.68f, -0.3f, 0f, 0.85f };
    static readonly float[] ArmPocket = { -0.81f, 0.05f, -0.28f, 0.76f };
    static readonly float[] ArmRaised = { 1f, 0.35f, 0f, 1f };

    // Applied before every preset: arms down by the sides, legs straight
    public static readonly Dictionary<string, float> Baseline = Merge(Arm("Left", ArmRelaxed), Arm("Right", ArmRelaxed));

    public static readonly Preset[] All =
    {
        new Preset("Relaxed Stand", new Dictionary<string, float>()),

        new Preset("Hands on Hips", Merge(Arm("Left", ArmOnHip), Arm("Right", ArmOnHip))),

        new Preset("Thinking", Merge(Arm("Right", ArmToChin), Arm("Left", ArmAcrossWaist), new Dictionary<string, float>
        {
            { "Head Tilt Left-Right", 0.12f },
            { "Head Nod Down-Up", -0.15f },
        })),

        new Preset("Hand Behind Head", Merge(Arm("Left", ArmBehindHead), new Dictionary<string, float>
        {
            { "Head Tilt Left-Right", -0.15f },
            { "Spine Left-Right", 0.2f },
        })),

        new Preset("Contrapposto", Merge(Arm("Left", ArmOnHip), new Dictionary<string, float>
        {
            { "Spine Left-Right", 0.25f },
            { "Chest Left-Right", -0.2f },
            { "Head Tilt Left-Right", 0.15f },
            { "Right Upper Leg Front-Back", 0.4f },
            { "Right Upper Leg In-Out", -0.15f },
            { "Right Lower Leg Stretch", 0.8f },
        })),

        new Preset("Torso Twist", new Dictionary<string, float>
        {
            { "Spine Twist Left-Right", 0.6f },
            { "Chest Twist Left-Right", 0.6f },
            { "Head Turn Left-Right", -0.7f },
        }),

        // ---- iconic poses (Phase 5)
        // Turn the model away from the camera (Facing about 120-150°) so the face looks back over the shoulder
        new Preset("Over the Shoulder", Merge(Arm("Left", ArmRelaxed), new Dictionary<string, float>
        {
            { "Spine Twist Left-Right", 0.35f },
            { "Chest Twist Left-Right", 0.35f },
            { "UpperChest Twist Left-Right", 0.3f },
            { "Neck Turn Left-Right", 0.7f },
            { "Head Turn Left-Right", 0.9f },
            { "Head Tilt Left-Right", -0.1f },
            { "Left Shoulder Down-Up", 0.35f },
        })),

        new Preset("Crossed Arms", Merge(Arm("Left", ArmCrossedLeft), Arm("Right", ArmCrossedRight), new Dictionary<string, float>
        {
            { "Left Shoulder Front-Back", 0.4f },
            { "Right Shoulder Front-Back", 0.4f },
            { "Head Tilt Left-Right", 0.06f },
        })),

        // Chin up, eyes to the sky (the famous "looking up" meme pose)
        new Preset("Looking Up", Merge(Arm("Left", ArmRelaxed), Arm("Right", ArmRelaxed), new Dictionary<string, float>
        {
            { "Neck Nod Down-Up", 0.6f },
            { "Head Nod Down-Up", 0.85f },
            { "Head Tilt Left-Right", 0.08f },
            { "Chest Front-Back", -0.15f },
        })),

        // Mid-stride, frozen: left leg forward, right leg back, arms swinging the other way
        new Preset("Walking", Merge(Arm("Left", ArmSwingBack), Arm("Right", ArmSwingFront), new Dictionary<string, float>
        {
            // Upper Leg Front-Back is 0.6 when standing straight: lower = forward, higher = back
            { "Left Upper Leg Front-Back", 0.19f },
            { "Left Lower Leg Stretch", 1f },
            { "Right Upper Leg Front-Back", 0.84f },
            { "Right Lower Leg Stretch", 0.71f },
            { "Right Foot Up-Down", -0.2f },
            { "Spine Twist Left-Right", -0.12f },
            { "Chest Twist Left-Right", -0.1f },
        })),

        new Preset("Hands in Pockets", Merge(Arm("Left", ArmPocket), Arm("Right", ArmPocket), new Dictionary<string, float>
        {
            { "Left Shoulder Down-Up", 0.25f },
            { "Right Shoulder Down-Up", 0.25f },
            { "Head Tilt Left-Right", -0.08f },
            { "Spine Left-Right", 0.08f },
        })),

        new Preset("Arms Up", Merge(Arm("Left", ArmRaised), Arm("Right", ArmRaised), new Dictionary<string, float>
        {
            { "Head Nod Down-Up", 0.25f },
            { "Chest Front-Back", -0.2f },
        })),
    };

    static Dictionary<string, float> Arm(string side, float[] v) => new Dictionary<string, float>
    {
        { side + " Arm Down-Up", v[0] },
        { side + " Arm Front-Back", v[1] },
        { side + " Arm Twist In-Out", v[2] },
        { side + " Forearm Stretch", v[3] },
    };

    static Dictionary<string, float> Merge(params Dictionary<string, float>[] parts)
    {
        var result = new Dictionary<string, float>();
        foreach (var part in parts)
            foreach (var kv in part) result[kv.Key] = kv.Value;
        return result;
    }
}
