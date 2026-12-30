using UnityEngine;

// Every object that can be added while playing, standing in the scene where it can be seen and edited:
// light modifiers, reflectors, accessories, backdrops and floors. The studio copies these objects when
// one is added or chosen. The library itself is hidden while playing.
[DefaultExecutionOrder(-50)] // before anything asks for an object
public class StudioLibrary : MonoBehaviour
{
    [Tooltip("In the order of LightModifier: the part that is copied onto the light's head.")]
    public Transform[] modifiers;
    [Tooltip("In the order of ReflectorSurface: the part that is copied onto the reflector's head.")]
    public Transform[] reflectors;
    [Tooltip("In the order of StudioProp.Kind. Parts named Main take the chosen colour.")]
    public Transform[] accessories;
    [Tooltip("In the order of StudioRoom.Backdrop. The texture of the material is used.")]
    public Renderer[] backdrops;
    [Tooltip("In the order of StudioRoom.Floor. The texture of the material is used.")]
    public Renderer[] floors;

    static StudioLibrary current;

    void Awake()
    {
        current = this;
        gameObject.SetActive(false);
    }

    static StudioLibrary Current => current != null ? current
        : current = FindAnyObjectByType<StudioLibrary>(FindObjectsInactive.Include);

    static T Get<T>(T[] list, int i) where T : Object => list != null && i >= 0 && i < list.Length ? list[i] : null;

    // Each returns null when there is no library in the scene
    public static Transform Modifier(LightModifier m) { var l = Current; return l != null ? Get(l.modifiers, (int)m) : null; }
    public static Transform Reflector(ReflectorSurface s) { var l = Current; return l != null ? Get(l.reflectors, (int)s) : null; }
    public static Transform Accessory(StudioProp.Kind k) { var l = Current; return l != null ? Get(l.accessories, (int)k) : null; }
    public static Texture2D BackdropTexture(StudioRoom.Backdrop b) { var l = Current; return l != null ? TextureOf(Get(l.backdrops, (int)b)) : null; }
    public static Texture2D FloorTexture(StudioRoom.Floor f) { var l = Current; return l != null ? TextureOf(Get(l.floors, (int)f)) : null; }

    static Texture2D TextureOf(Renderer r) =>
        r != null && r.sharedMaterial != null ? r.sharedMaterial.GetTexture("_BaseMap") as Texture2D : null;
}
