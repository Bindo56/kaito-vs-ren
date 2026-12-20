using System.IO;
using System.Linq;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Import rules for clip FBX files under Art/Animations (exported by ArtSource/Blender/anim/build_clips.py):
    /// Humanoid on Kaito's avatar (fingers included), so every clip retargets to both fighters; one clip per
    /// file, named after the file; root motion baked into the pose (the sim moves fighters, clips only pose them).
    /// The file name is the animation-set key: a state ("Idle") or a move id ("5LP").
    /// </summary>
    public class FighterAnimationPostprocessor : AssetPostprocessor
    {
        public const string AnimationsRoot = "Assets/_Project/Art/Animations/";
        /// <summary>The model whose avatar every clip uses. Clip files share its hierarchy (file root > armature > Hips).</summary>
        public const string SourceAvatarModel = "Assets/_Project/Art/Characters/Kaito/Kaito.fbx";

        static bool IsClip(string path) =>
            path.StartsWith(AnimationsRoot) && path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);

        public static Avatar SourceAvatar() =>
            AssetDatabase.LoadAllAssetsAtPath(SourceAvatarModel).OfType<Avatar>().FirstOrDefault();

        void OnPreprocessModel()
        {
            if (!IsClip(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = false; // must match the character model import, or bone frames differ
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.resampleCurves = false; // keys are already baked per frame at 60 fps

            var avatar = SourceAvatar();
            if (avatar != null)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
            }
            else
            {
                // a fresh checkout can import clips before the model; "Reimport Clips" fixes them afterwards
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                Debug.LogWarning($"{assetPath}: {SourceAvatarModel} has no avatar yet, reimport the clip after it");
            }
        }

        void OnPreprocessAnimation()
        {
            if (!IsClip(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;

            string key = Path.GetFileNameWithoutExtension(assetPath);
            var clip = clips[0];
            clip.name = key;
            clip.loopTime = FighterAnimationSet.Keys.LoopsByDefault(key);
            clip.loopPose = false;
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalOrientation = true;
            clip.keepOriginalPositionY = true;
            clip.keepOriginalPositionXZ = true;
            importer.clipAnimations = new[] { clip };
        }

        /// <summary>Reimports every clip, e.g. after the source model's avatar changed.</summary>
        [MenuItem("Concept Haus/Animation/Reimport Clips")]
        public static int ReimportClips()
        {
            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { AnimationsRoot.TrimEnd('/') }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!IsClip(path)) continue;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                count++;
            }
            return count;
        }
    }
}
