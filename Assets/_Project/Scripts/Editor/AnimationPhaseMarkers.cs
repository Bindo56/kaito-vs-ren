using System.IO;
using ConceptHaus.Fighting.View;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Writes the timing markers the sampler retimes clips with into both fighters' animation sets, plus the
    /// additive breathing clip and the blend table. Safe to re-run: it only touches the keys listed here and keeps
    /// the clips, loops and timings already assigned.
    /// </summary>
    public static class AnimationPhaseMarkers
    {
        public const string BlendTablePath = AnimationSetGenerator.Folder + "/BlendTable.asset";
        public const string BreathingFolder = "Assets/_Project/Art/Animations/Additive";
        public const string BreathingPath = BreathingFolder + "/Breathing.anim";

        /// <summary>Frame data each shared normal clip was keyed from (Kaito's), as startup / active / recovery.</summary>
        public struct ClipTiming
        {
            public string Key;
            public int Startup, Active, Recovery;

            public ClipTiming(string key, int startup, int active, int recovery)
            {
                Key = key;
                Startup = startup;
                Active = active;
                Recovery = recovery;
            }

            /// <summary>Clip length in frames: the move's total.</summary>
            public int Frames => Startup + Active - 1 + Recovery;
            /// <summary>Clip frame of the strike key, shown on the first active frame (move()'s "hit").</summary>
            public int StrikeStart => Startup - 1;
            /// <summary>Clip frame where the held strike key ends, shown on the last active frame.</summary>
            public int StrikeEnd => Startup - 1 + Active - 1;
        }

        /// <summary>
        /// Mirrors ArtSource/Blender/anim/clips_normals.py: move() keys the strike at hit = startup - 1 and holds it
        /// to hit + active - 1, over startup + active - 1 + recovery frames. Update together with the clip source.
        /// </summary>
        public static readonly ClipTiming[] Normals =
        {
            new ClipTiming("5LP", 4, 3, 7),
            new ClipTiming("5LK", 5, 3, 11),
            new ClipTiming("5MP", 6, 4, 11),
            new ClipTiming("5MK", 9, 3, 18),
            new ClipTiming("5HP", 10, 5, 18),
            new ClipTiming("5HK", 12, 4, 20),
            new ClipTiming("2LP", 4, 2, 9),
            new ClipTiming("2LK", 5, 2, 10),
            new ClipTiming("2MP", 6, 4, 13),
            new ClipTiming("2MK", 8, 3, 19),
            new ClipTiming("2HP", 9, 6, 22),
            new ClipTiming("2HK", 9, 3, 23),
        };

        /// <summary>
        /// Reactions open on their impact key (clips_core.py: stance at 0, snap at 2, hold at 9, stance at 20), so
        /// the victim shows the hit pose through hitstop and each combo hit re-snaps.
        /// </summary>
        public const int ReactionSnapFrame = 2;
        public static readonly string[] Reactions = { FighterAnimationSet.Keys.HitStand, FighterAnimationSet.Keys.HitCrouch };

        [MenuItem("Concept Haus/Animation/Apply Phase Markers And Blending")]
        public static void ApplyAll()
        {
            var table = GetOrCreateBlendTable();
            var breathing = GetOrCreateBreathingClip();
            foreach (var fighter in new[] { "Kaito", "Ren" })
            {
                string path = AnimationSetGenerator.PathFor(fighter);
                var set = AssetDatabase.LoadAssetAtPath<FighterAnimationSet>(path);
                if (set == null) { Debug.LogWarning($"No animation set at {path}"); continue; }
                int marked = Apply(set);
                set.blendTable = table;
                set.breathing = breathing;
                EditorUtility.SetDirty(set);
                Debug.Log($"{fighter}: phase markers on {marked} entries, blend table and breathing assigned ({path})");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Sets the markers on the entries this set has; returns how many were set.</summary>
        public static int Apply(FighterAnimationSet set)
        {
            int marked = 0;
            foreach (var t in Normals)
            {
                int i = set.entries.FindIndex(e => e.key == t.Key);
                if (i < 0) continue;
                var e = set.entries[i];
                e.strikeMarkers = true;
                e.strikeStart = t.StrikeStart;
                e.strikeEnd = t.StrikeEnd;
                e.startFrame = 0;
                set.entries[i] = e;
                marked++;
                if (e.clip != null)
                {
                    int clipFrames = Mathf.RoundToInt(e.clip.length * 60f);
                    if (clipFrames != t.Frames)
                        Debug.LogWarning($"{set.name} {t.Key}: clip is {clipFrames} frames, markers assume {t.Frames}; " +
                                         "check the timing in clips_normals.py");
                }
            }
            foreach (var key in Reactions)
            {
                int i = set.entries.FindIndex(e => e.key == key);
                if (i < 0) continue;
                var e = set.entries[i];
                e.strikeMarkers = false;
                e.startFrame = ReactionSnapFrame;
                set.entries[i] = e;
                marked++;
            }
            return marked;
        }

        static AnimationBlendTable GetOrCreateBlendTable()
        {
            var table = AssetDatabase.LoadAssetAtPath<AnimationBlendTable>(BlendTablePath);
            if (table != null) return table;
            Directory.CreateDirectory(AnimationSetGenerator.Folder);
            table = ScriptableObject.CreateInstance<AnimationBlendTable>();
            table.Reset();
            AssetDatabase.CreateAsset(table, BlendTablePath);
            return table;
        }

        /// <summary>
        /// A 96-frame additive loop: chest and upper chest open slightly on the in-breath and the neck nods down
        /// to keep the head level (positive chest muscles bend back). Muscle curves only, starting and ending at zero.
        /// A humanoid is placed by its centre of mass, so the feet still drift by a few millimetres at full breath.
        /// </summary>
        public static AnimationClip GetOrCreateBreathingClip()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(BreathingPath);
            if (clip != null) return clip;
            Directory.CreateDirectory(BreathingFolder);
            clip = BuildBreathingClip();
            AssetDatabase.CreateAsset(clip, BreathingPath);
            return clip;
        }

        public const int BreathingFrames = 96;

        public static AnimationClip BuildBreathingClip()
        {
            var clip = new AnimationClip { name = "Breathing", frameRate = 60f };
            Set(clip, "Chest Front-Back", 0.05f);
            Set(clip, "UpperChest Front-Back", 0.06f);
            Set(clip, "Neck Nod Down-Up", -0.04f);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        /// <summary>0 at both ends, <paramref name="peak"/> half way: (1 - cos) / 2, sampled every 8 frames.</summary>
        static void Set(AnimationClip clip, string muscle, float peak)
        {
            var curve = new AnimationCurve();
            for (int frame = 0; frame <= BreathingFrames; frame += 8)
            {
                float phase = frame / (float)BreathingFrames;
                curve.AddKey(frame / 60f, peak * (1f - Mathf.Cos(phase * 2f * Mathf.PI)) * 0.5f);
            }
            for (int i = 0; i < curve.length; i++) curve.SmoothTangents(i, 0f);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), curve);
        }
    }
}
