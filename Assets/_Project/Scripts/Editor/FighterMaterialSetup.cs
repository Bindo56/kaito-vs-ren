using System.IO;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Builds a URP Lit material per fighter from the baked atlases in Characters/&lt;Name&gt;/Textures
    /// and remaps the FBX's embedded material to it. Menu: Concept Haus > Setup Fighter Materials.
    /// </summary>
    public static class FighterMaterialSetup
    {
        const string Root = "Assets/_Project/Art/Characters";

        [MenuItem("Concept Haus/Setup Fighter Materials")]
        public static void SetupAll()
        {
            foreach (var dir in Directory.GetDirectories(Root))
            {
                var name = Path.GetFileName(dir);
                var fbx = $"{Root}/{name}/{name}.fbx";
                if (File.Exists(fbx) && File.Exists($"{Root}/{name}/Textures/{name}_BaseColor.png"))
                    Setup(name);
            }
        }

        public static Material Setup(string name)
        {
            string dir = $"{Root}/{name}", tex = $"{dir}/Textures";
            SetTexture($"{tex}/{name}_BaseColor.png", true, false);
            SetTexture($"{tex}/{name}_Normal.png", false, true);
            SetTexture($"{tex}/{name}_AO.png", false, false);

            var matPath = $"{dir}/{name}_Mat.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{tex}/{name}_BaseColor.png"));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{tex}/{name}_Normal.png"));
            mat.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{tex}/{name}_AO.png"));
            mat.SetFloat("_BumpScale", 1f);
            mat.SetFloat("_OcclusionStrength", 0.9f);
            mat.SetFloat("_Smoothness", 0.25f);
            mat.SetFloat("_Metallic", 0f);
            mat.EnableKeyword("_NORMALMAP");
            mat.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(mat);

            var fbx = $"{dir}/{name}.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(fbx);
            foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(fbx))
                if (o is Material m)
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mat);
            // FBX material may also be named <Name>_Mat
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), $"{name}_Mat"), mat);
            importer.SaveAndReimport();
            AssetDatabase.SaveAssets();
            return mat;
        }

        static void SetTexture(string path, bool srgb, bool normal)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return;
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = 1024;
            ti.SaveAndReimport();
        }
    }
}
