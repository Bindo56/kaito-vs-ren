using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Import settings of the paint meshes and mask made by ArtSource/Blender/vfx: plain meshes in game axes with all
    /// their UV sets, and a linear, tiling mask.
    /// </summary>
    sealed class PaintAssetPostprocessor : AssetPostprocessor
    {
        public override uint GetVersion() => 4;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(DriveImpactEffects.MeshFolder) && !assetPath.StartsWith(DriveImpactEffects.RushMeshFolder) &&
                !assetPath.StartsWith(DriveImpactEffects.SparkMeshFolder)) return;
            var m = (ModelImporter)assetImporter;
            m.bakeAxisConversion = true;
            m.globalScale = 1f;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = m.importCameras = m.importLights = m.importBlendShapes = m.importVisibility = false;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.None;
            m.meshCompression = ModelImporterMeshCompression.Off;
            m.isReadable = false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.EndsWith($"/{DriveImpactEffects.Mask}.png")) return;
            var t = (TextureImporter)assetImporter;
            t.sRGBTexture = false;
            t.wrapMode = TextureWrapMode.Repeat;
            t.mipmapEnabled = true;
            t.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            t.maxTextureSize = 1024;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
