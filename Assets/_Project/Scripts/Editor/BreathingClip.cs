using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// The additive breathing loop layered over walks, long recoveries and the floor: muscle curves only, zero on
    /// frame 0 (the additive reference) and at the loop point, so legs, arms and fists are never touched.
    /// A quick in-breath (40%) lifts the chest and both shoulders while the neck and head nod down to keep the eyes
    /// level, then a longer out-breath lets them settle.
    /// </summary>
    public static class BreathingClip
    {
        public const int Frames = 96;
        const float InhaleShare = 0.4f;
        const int KeyEvery = 4;

        /// <summary>Muscle and its value at full in-breath. Positive chest muscles bend back, positive shoulders lift.</summary>
        static readonly (string muscle, float peak)[] Muscles =
        {
            ("Spine Front-Back", 0.02f),
            ("Chest Front-Back", 0.05f),
            ("UpperChest Front-Back", 0.06f),
            ("Left Shoulder Down-Up", 0.10f),
            ("Right Shoulder Down-Up", 0.10f),
            // The upper arms give back most of the shoulder lift so the guard stays where the pose put it.
            ("Left Arm Down-Up", -0.04f),
            ("Right Arm Down-Up", -0.04f),
            ("Neck Nod Down-Up", -0.03f),
            ("Head Nod Down-Up", -0.025f),
        };

        /// <summary>The deep breath of a fighter who has nothing left: the whole trunk opens and falls in again, the shoulders carry the arms along.</summary>
        public const int HeaveFrames = 72;
        static readonly (string muscle, float peak)[] HeaveMuscles =
        {
            ("Spine Front-Back", 0.09f),
            ("Chest Front-Back", 0.17f),
            ("UpperChest Front-Back", 0.20f),
            ("Left Shoulder Down-Up", 0.42f),
            ("Right Shoulder Down-Up", 0.42f),
            ("Left Shoulder Front-Back", -0.16f),
            ("Right Shoulder Front-Back", -0.16f),
            ("Left Arm Down-Up", -0.05f),
            ("Right Arm Down-Up", -0.05f),
            ("Left Forearm Stretch", -0.05f),
            ("Right Forearm Stretch", -0.05f),
            ("Neck Nod Down-Up", 0.05f),
            ("Head Nod Down-Up", 0.09f),
        };
        /// <summary>Share of a breath by which the head and the arms come after the chest.</summary>
        static float Late(string muscle) => muscle.StartsWith("Head") ? 0.10f : muscle.StartsWith("Neck") ? 0.06f : muscle.Contains("rm ") ? 0.09f : muscle.Contains("Shoulder") ? 0.03f : 0f;

        public static AnimationClip BuildHeave()
        {
            var clip = new AnimationClip { name = "Heaving", frameRate = 60f };
            FillHeave(clip);
            return clip;
        }

        [MenuItem("Concept Haus/Animation/Rebuild Heaving Clip")]
        public static void RebuildHeave()
        {
            var clip = AnimationPhaseMarkers.GetOrCreateHeavingClip();
            clip.ClearCurves();
            FillHeave(clip);
            EditorUtility.SetDirty(clip);
            foreach (string fighter in new[] { "Kaito", "Ren" })
            {
                var set = AssetDatabase.LoadAssetAtPath<View.FighterAnimationSet>(AnimationSetGenerator.PathFor(fighter));
                if (set == null || set.heaving == clip) continue;
                set.heaving = clip;
                EditorUtility.SetDirty(set);
            }
            AssetDatabase.SaveAssets();
        }

        static void FillHeave(AnimationClip clip)
        {
            foreach (var (muscle, peak) in HeaveMuscles)
            {
                // additive clips are measured from their first frame
                float late = Late(muscle), rest = Amount(-late);
                Curve(clip, muscle, HeaveFrames, frame => peak * (Amount(frame / (float)HeaveFrames - late) - rest));
            }
            Loop(clip);
        }

        /// <summary>Breath amount 0..1 at a point of the cycle: eased in-breath, then a longer eased out-breath.</summary>
        public static float Amount(float phase)
        {
            phase = Mathf.Repeat(phase, 1f);
            return phase < InhaleShare
                ? (1f - Mathf.Cos(Mathf.PI * phase / InhaleShare)) * 0.5f
                : (1f + Mathf.Cos(Mathf.PI * (phase - InhaleShare) / (1f - InhaleShare))) * 0.5f;
        }

        public static AnimationClip Build()
        {
            var clip = new AnimationClip { name = "Breathing", frameRate = 60f };
            Fill(clip);
            return clip;
        }

        /// <summary>Rewrites the breathing asset in place (same GUID, so the animation sets keep pointing at it).</summary>
        [MenuItem("Concept Haus/Animation/Rebuild Breathing Clip")]
        public static void Rebuild()
        {
            var clip = AnimationPhaseMarkers.GetOrCreateBreathingClip();
            clip.ClearCurves();
            Fill(clip);
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
            Debug.Log($"Breathing clip rebuilt ({AnimationPhaseMarkers.BreathingPath})");
        }

        static void Fill(AnimationClip clip)
        {
            foreach (var (muscle, peak) in Muscles)
            {
                Curve(clip, muscle, Frames, frame => peak * Amount(frame / (float)Frames));
            }
            Loop(clip);
        }

        static void Curve(AnimationClip clip, string muscle, int frames, System.Func<int, float> value)
        {
            var curve = new AnimationCurve();
            for (int frame = 0; frame <= frames; frame += KeyEvery) curve.AddKey(frame / 60f, value(frame));
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), curve);
        }

        static void Loop(AnimationClip clip)
        {
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
        }
    }
}
