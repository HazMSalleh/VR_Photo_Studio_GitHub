using UnityEngine;

// Lookup tables for the studio lighting system: power stops, modifiers, gels, reflector surfaces.
// URP has no real-time area lights, so soft modifiers are approximated by several spot lights
// spread over the modifier's face (this gives real soft shadow edges) with a wide, smooth beam.

public enum LightModifier { StandardReflector, Softbox, Dome, HoneycombGrid }
public enum ReflectorSurface { White, Silver, Gold }

public static class StudioLightData
{
    // Strobe power like a real flash head: 1/64 .. full power
    public static readonly string[] PowerLabels = { "1/64", "1/32", "1/16", "1/8", "1/4", "1/2", "1/1" };
    public static float PowerFraction(int index) => Mathf.Pow(2f, index - (PowerLabels.Length - 1));

    /// <summary>Spot light intensity (candela-like, inverse-square) of a bare head at full power.</summary>
    public const float FullPowerIntensity = 48f;

    public struct ModifierSpec
    {
        public string name;
        public float outerAngle, innerAngle;  // beam
        public float efficiency;              // light lost in diffusion
        public float faceSize;                // width of the light-emitting face (m)
        public int sources;                   // spot lights spread over the face
        public bool round;
    }

    public static readonly ModifierSpec[] Modifiers =
    {
        new ModifierSpec { name = "Standard Reflector", outerAngle = 60f,  innerAngle = 40f, efficiency = 1.0f,  faceSize = 0.36f, sources = 1, round = true },
        new ModifierSpec { name = "Softbox (Diffuser)", outerAngle = 120f, innerAngle = 20f, efficiency = 0.4f,  faceSize = 0.8f,  sources = 4, round = false },
        new ModifierSpec { name = "Dome / Beauty Dish", outerAngle = 100f, innerAngle = 30f, efficiency = 0.55f, faceSize = 0.7f,  sources = 4, round = true },
        new ModifierSpec { name = "Honeycomb Grid",     outerAngle = 24f,  innerAngle = 16f, efficiency = 0.8f,  faceSize = 0.36f, sources = 1, round = true },
    };

    public static readonly string[] GelNames = { "None", "CTO (warm)", "CTB (cool)", "Red", "Orange", "Yellow", "Green", "Teal", "Blue", "Purple", "Magenta" };
    public static readonly Color[] GelColors =
    {
        Color.white,
        new Color(1f, 0.72f, 0.45f),
        new Color(0.62f, 0.76f, 1f),
        new Color(1f, 0.12f, 0.1f),
        new Color(1f, 0.45f, 0.08f),
        new Color(1f, 0.9f, 0.2f),
        new Color(0.2f, 1f, 0.3f),
        new Color(0.15f, 0.9f, 0.85f),
        new Color(0.15f, 0.3f, 1f),
        new Color(0.55f, 0.2f, 1f),
        new Color(1f, 0.15f, 0.75f),
    };

    public struct SurfaceSpec
    {
        public string name;
        public float reflectivity;
        public float beamAngle;   // silver is more specular, so the bounce is narrower and harder
        public Color tint;
    }

    public static readonly SurfaceSpec[] Surfaces =
    {
        new SurfaceSpec { name = "White",  reflectivity = 0.6f,  beamAngle = 130f, tint = Color.white },
        new SurfaceSpec { name = "Silver", reflectivity = 0.85f, beamAngle = 70f,  tint = new Color(0.95f, 0.97f, 1f) },
        new SurfaceSpec { name = "Gold",   reflectivity = 0.75f, beamAngle = 90f,  tint = new Color(1f, 0.78f, 0.45f) },
    };

    public const float MinKelvin = 2700f, MaxKelvin = 10000f, DaylightKelvin = 5500f;
}
