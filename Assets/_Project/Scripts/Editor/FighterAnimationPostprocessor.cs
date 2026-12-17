using System.IO;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Import rules for clip FBX files under Art/Animations (exported by ArtSource/Blender/anim/build_clips.py):
    /// Humanoid (same rig as the models) so every clip retargets to both fighters, one clip per file named after the
    /// file, root motion baked into the pose (the sim moves fighters, clips only pose them).
    /// The file name is the animation-set key: a state ("Idle") or a move id ("5LP").
    /// </summary>
    public class FighterAnimationPostprocessor : AssetPostprocessor
    {
        public const string AnimationsRoot = "Assets/_Project/Art/Animations/";

        static bool IsClip(string path) =>
            path.StartsWith(AnimationsRoot) && path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase);

        void OnPreprocessModel()
        {
            if (!IsClip(assetPath)) return;
            var importer = (ModelImporter)assetImporter;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true; // same as the character models
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = true;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.resampleCurves = false; // keys are already baked per frame at 60 fps

            // The clip files carry the same armature (same names, same rest pose) as the character models, so an
            // avatar built from the clip file maps the same muscles. CopyFromOther is not used: it demands the
            // FBX root carry the model's name, and Blender names the root after the file.
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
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
            // Blender's -Y (the rig's front) lands on Unity -Z with these export axes; turn the body round so the
            // clip faces the model's +Z, which FighterView points at the opponent. Keeps the stance's 3/4 turn.
            clip.rotationOffset = 180f;
            clip.keepOriginalPositionY = true;
            clip.keepOriginalPositionXZ = true;
            importer.clipAnimations = new[] { clip };
        }
    }
}
