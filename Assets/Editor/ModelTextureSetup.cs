using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Model textures taken from the Ch31 FBX (Mixamo) and prepared outside Unity:
//  Ch31_Body_Albedo      original colours (face, eyes, clothes atlas)
//  Ch31_Body_SkinDetail  R = skin shading / 1.6, A = skin mask (eyes, brows and lips excluded)
//  Ch31_Cloth_Detail     fabric folds, multiplied with the chosen clothes colour
//  Ch31_Hair_Detail      hair strands with alpha
//  Ch31_Body_Normal      normal map
// This sets their import settings and creates the template materials that ModelAppearance
// copies at runtime (template assets keep the needed shader variants in a build).
public class ModelTextureSetup : AssetPostprocessor
{
    public const string Folder = "Assets/Resources/Models/Ch31";

    void OnPreprocessTexture()
    {
        if (!assetPath.Replace('\\', '/').StartsWith(Folder + "/")) return;
        var ti = (TextureImporter)assetImporter;
        string n = Path.GetFileNameWithoutExtension(assetPath);
        ti.maxTextureSize = 2048;
        ti.mipmapEnabled = true;
        if (n.EndsWith("_Normal"))
        {
            ti.textureType = TextureImporterType.NormalMap;
            return;
        }
        ti.textureType = TextureImporterType.Default;
        bool data = n.Contains("Detail");
        ti.sRGBTexture = !data;
        ti.alphaIsTransparency = n.Contains("Hair");
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        // Read on the CPU to recolour the skin
        bool readable = n.EndsWith("_Albedo") || n.EndsWith("_SkinDetail");
        ti.isReadable = readable;
        ti.textureCompression = readable ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
    }

    [InitializeOnLoadMethod]
    static void AutoCreate() => EditorApplication.delayCall += () => EnsureMaterials(false);

    [MenuItem("Tools/VR Photo Studio/Rebuild Model Materials")]
    static void RebuildFromMenu() => EnsureMaterials(true);

    public static void EnsureMaterials(bool force)
    {
        if (!AssetDatabase.IsValidFolder(Folder)) return;
        // Textures imported before this script existed get the right settings now
        foreach (var n in new[] { "Ch31_Body_Albedo", "Ch31_Body_SkinDetail", "Ch31_Body_Normal", "Ch31_Cloth_Detail", "Ch31_Hair_Detail" })
        {
            string path = $"{Folder}/{n}.png";
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                bool wantReadable = n.EndsWith("_Albedo") || n.EndsWith("_SkinDetail");
                bool wantNormal = n.EndsWith("_Normal");
                if (ti.isReadable != wantReadable || (ti.textureType == TextureImporterType.NormalMap) != wantNormal || ti.maxTextureSize != 2048)
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
        }
        var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Ch31_Body_Normal.png");
        var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Ch31_Body_Albedo.png");
        var cloth = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Ch31_Cloth_Detail.png");
        var hair = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Ch31_Hair_Detail.png");
        if (normal == null || albedo == null || cloth == null || hair == null) return;

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) return;

        Make("Ch31_SkinTemplate", force, m =>
        {
            m.SetTexture("_BaseMap", albedo);
            Bump(m, normal);
            m.SetFloat("_Smoothness", 0.38f);
        });
        Make("Ch31_ClothTemplate", force, m =>
        {
            m.SetTexture("_BaseMap", cloth);
            Bump(m, normal);
            m.SetFloat("_Smoothness", 0.12f);
        });
        Make("Ch31_HairTemplate", force, m =>
        {
            m.SetTexture("_BaseMap", hair);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.35f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.doubleSidedGI = true;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetFloat("_Smoothness", 0.4f);
        });

        void Make(string name, bool overwrite, System.Action<Material> setup)
        {
            string path = $"{Folder}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null && !overwrite) return;
            var m = existing != null ? existing : new Material(lit) { name = name };
            m.shader = lit;
            m.SetFloat("_Metallic", 0f);
            setup(m);
            if (existing == null) AssetDatabase.CreateAsset(m, path);
            else EditorUtility.SetDirty(m);
            Debug.Log("[ModelTextureSetup] material ready: " + path);
        }
        AssetDatabase.SaveAssets();
    }

    static void Bump(Material m, Texture2D normal)
    {
        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", 1f);
        m.EnableKeyword("_NORMALMAP");
    }

    // Batchmode: -executeMethod ModelTextureSetup.Batch
    public static void Batch()
    {
        AssetDatabase.ImportAsset(Folder, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        EnsureMaterials(true);
    }
}
