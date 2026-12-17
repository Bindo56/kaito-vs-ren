using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Import rules for fighter character FBX files under Art/Characters:
    /// Humanoid avatar, no root motion baked into the model, materials extracted per character.
    /// </summary>
    public class FighterModelPostprocessor : AssetPostprocessor
    {
        const string CharactersRoot = "Assets/_Project/Art/Characters/";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(CharactersRoot) || !assetPath.EndsWith(".fbx")) return;
            var importer = (ModelImporter)assetImporter;
            if (importer.userData == "configured") return; // respect manual edits after first import

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true; // Blender Z-up -> Unity Y-up without a -90 X root rotation
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.userData = "configured";
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(CharactersRoot) || !assetPath.EndsWith(".fbx")) return;
            // ropes (belt / headband tails) carry Phys_* bone chains: give the model the spring solver
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith(ConceptHaus.Fighting.View.SpringBoneChain.Prefix)) continue;
                if (root.GetComponent<ConceptHaus.Fighting.View.SpringBoneChain>() == null)
                    root.AddComponent<ConceptHaus.Fighting.View.SpringBoneChain>();
                break;
            }
        }
    }
}
