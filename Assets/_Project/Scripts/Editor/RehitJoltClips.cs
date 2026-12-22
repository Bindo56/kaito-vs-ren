using System.IO;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Builds the two additive re-hit flinches (head and chest snap back, turned left or right) and puts them in
    /// both fighters' animation sets. Muscle curves only, at rest on frame 0 (the additive reference), peaking on
    /// <see cref="FighterAnimator.RehitClipPeak"/> and back to rest by <see cref="FighterAnimator.RehitClipEnd"/>.
    /// </summary>
    public static class RehitJoltClips
    {
        public const string Folder = "Assets/_Project/Art/Animations/Additive";
        public static readonly string[] Names = { "RehitJoltLeft", "RehitJoltRight" };

        [MenuItem("Concept Haus/Animation/Build Re-hit Flinches")]
        public static void BuildAndAssign()
        {
            Directory.CreateDirectory(Folder);
            var clips = new AnimationClip[Names.Length];
            for (int i = 0; i < Names.Length; i++)
            {
                string path = $"{Folder}/{Names[i]}.anim";
                var built = Build(Names[i], i == 0 ? 1f : -1f);
                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (existing == null) AssetDatabase.CreateAsset(built, path);
                else { EditorUtility.CopySerialized(built, existing); built = existing; } // keeps the asset's GUID
                clips[i] = built;
            }
            foreach (var fighter in new[] { "Kaito", "Ren" })
            {
                var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));
                if (set == null) { Debug.LogWarning($"No animation set for {fighter}"); continue; }
                set.rehitJolts = clips;
                EditorUtility.SetDirty(set);
                Debug.Log($"{fighter}: re-hit flinches assigned");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>One flinch; <paramref name="side"/> +1 turns the chest and head one way, -1 the other.</summary>
        public static AnimationClip Build(string name, float side)
        {
            var clip = new AnimationClip { name = name, frameRate = 60f };
            // Positive front-back bends back, positive nod lifts the chin: the impact pushes the upper body back.
            Set(clip, "Spine Front-Back", 0.07f);
            Set(clip, "Chest Front-Back", 0.11f);
            Set(clip, "UpperChest Front-Back", 0.09f);
            Set(clip, "Neck Nod Down-Up", 0.12f);
            Set(clip, "Head Nod Down-Up", 0.15f);
            Set(clip, "Chest Twist Left-Right", 0.07f * side);
            Set(clip, "Head Turn Left-Right", 0.13f * side);
            Set(clip, "Head Tilt Left-Right", 0.07f * side);
            return clip;
        }

        /// <summary>Rest, snap to the peak in 2 frames, hold a frame, ease back to rest.</summary>
        static void Set(AnimationClip clip, string muscle, float peak)
        {
            float f = 1f / 60f;
            var curve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(FighterAnimator.RehitClipPeak * f, peak),
                new Keyframe((FighterAnimator.RehitClipPeak + 1) * f, peak * 0.9f),
                new Keyframe(FighterAnimator.RehitClipEnd * f, 0f));
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
            }
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), curve);
        }
    }
}
