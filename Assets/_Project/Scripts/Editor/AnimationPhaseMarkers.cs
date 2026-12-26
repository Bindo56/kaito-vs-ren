using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        /// <summary>
        /// How a move clip was built: its length and the clip frames of its strike, the span shown over the move's
        /// active frames. Most clips are keyed from frame data by move() (or cyclone()), which strikes at
        /// hit = startup - 1 and holds to hit + active - 1 over startup + active - 1 + recovery frames.
        /// </summary>
        public struct ClipTiming
        {
            public string Key;
            /// <summary>Clip length in frames.</summary>
            public int Frames;
            /// <summary>Clip frame of the strike key, shown on the first active frame.</summary>
            public int StrikeStart;
            /// <summary>Clip frame where the strike ends (the last hit of a multi-hit move), shown on the last active frame.</summary>
            public int StrikeEnd;

            /// <summary>A clip keyed by move() from this frame data.</summary>
            public ClipTiming(string key, int startup, int active, int recovery)
            {
                Key = key;
                Frames = startup + active - 1 + recovery;
                StrikeStart = startup - 1;
                StrikeEnd = startup - 1 + active - 1;
            }

            /// <summary>A hand-keyed clip: its length and the frames of its first and last hit.</summary>
            public static ClipTiming Keyed(string key, int frames, int strikeStart, int strikeEnd) =>
                new ClipTiming { Key = key, Frames = frames, StrikeStart = strikeStart, StrikeEnd = strikeEnd };
        }

        /// <summary>
        /// Mirrors ArtSource/Blender/anim/clips_normals.py (5MP, 5HP and 5HK: clips_feel.py, same frames): move() keys the strike at hit = startup - 1 and holds it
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
        /// Shared move clips in Art/Animations/Shared (clips_moves.py), built with Kaito's frame data. Ren uses the
        /// same clips (his j.LP, j.MP, 214LK and 214KK have other frame data; the retiming fits them).
        /// </summary>
        public static readonly ClipTiming[] SharedMoves =
        {
            new ClipTiming("Throw", 5, 3, 23),
            new ClipTiming("BackThrow", 5, 3, 23),
            new ClipTiming("j.LP", 4, 4, 10),
            new ClipTiming("j.MP", 8, 4, 12),
            new ClipTiming("j.HP", 9, 5, 14),
            new ClipTiming("j.LK", 6, 5, 10),
            new ClipTiming("j.MK", 7, 5, 12),
            new ClipTiming("j.HK", 10, 6, 14),
            new ClipTiming("DI", 26, 2, 35),
            new ClipTiming("236LP", 16, 1, 30),
            new ClipTiming("236MP", 14, 1, 30),
            new ClipTiming("236HP", 12, 1, 30),
            new ClipTiming("236PP", 12, 1, 30),
            new ClipTiming("623LP", 5, 10, 30),
            new ClipTiming("623MP", 6, 7, 40),
            new ClipTiming("623HP", 7, 8, 44),
            new ClipTiming("623PP", 6, 8, 44),
            new ClipTiming("214LK", 12, 6, 20), // cyclone(): spins through the active frames
            new ClipTiming("214MK", 14, 6, 20),
            new ClipTiming("214HK", 16, 8, 22),
            new ClipTiming("214KK", 13, 6, 18),
        };

        /// <summary>Kaito's own clips in Art/Animations/Kaito (clips_kaito_moves.py).</summary>
        public static readonly ClipTiming[] KaitoMoves =
        {
            new ClipTiming("236LK", 14, 3, 22),
            new ClipTiming("236MK", 18, 3, 22),
            new ClipTiming("236HK", 27, 3, 20),
            new ClipTiming("236KK", 17, 3, 30),
            new ClipTiming("SA1", 7, 1, 40),
            ClipTiming.Keyed("SA3", 57, 4, 16), // four rising hits keyed on frames 4, 8, 12, 16
            ClipTiming.Keyed("CA", 57, 4, 16),
        };

        /// <summary>Ren's own clips in Art/Animations/Ren (clips_ren_moves.py).</summary>
        public static readonly ClipTiming[] RenMoves =
        {
            new ClipTiming("236LK", 12, 3, 20),
            new ClipTiming("236MK", 16, 3, 18),
            new ClipTiming("236HK", 25, 3, 16),
            new ClipTiming("236KK", 13, 3, 20),
            ClipTiming.Keyed("SA1", 52, 6, 15), // kicks keyed on frames 6, 9, 12, 15
            new ClipTiming("SA3", 7, 13, 40),   // four rising hits on frames 6, 10, 14, 18
            new ClipTiming("CA", 7, 13, 40),
        };

        /// <summary>Every marked clip in a fighter's set: normals, shared moves and the fighter's own.</summary>
        public static IEnumerable<ClipTiming> For(string fighter) =>
            Normals.Concat(SharedMoves).Concat(fighter == "Ren" ? RenMoves : KaitoMoves);

        /// <summary>
        /// Reactions open on their impact key (clips_core.py: stance at 0, snap at 2, hold at 9, stance at 20), so
        /// the victim shows the hit pose through hitstop and each combo hit re-snaps.
        /// </summary>
        public const int ReactionSnapFrame = 2;
        public static readonly string[] Reactions = 
        {
            FighterAnimationSet.Keys.HitStand, FighterAnimationSet.Keys.HitCrouch,
            FighterAnimationSet.Keys.HitHeadLight, FighterAnimationSet.Keys.HitHeadHeavy,
            FighterAnimationSet.Keys.HitBodyLight, FighterAnimationSet.Keys.HitBodyHeavy,
            FighterAnimationSet.Keys.HitLegLight, FighterAnimationSet.Keys.HitLegHeavy,
            FighterAnimationSet.Keys.HitCrouchLight, FighterAnimationSet.Keys.HitCrouchHeavy,
            FighterAnimationSet.Keys.BlockHighLight, FighterAnimationSet.Keys.BlockHighHeavy,
            FighterAnimationSet.Keys.BlockBodyLight, FighterAnimationSet.Keys.BlockBodyHeavy,
            FighterAnimationSet.Keys.BlockCrouchLight, FighterAnimationSet.Keys.BlockCrouchHeavy,
            FighterAnimationSet.Keys.BlockLowLight, FighterAnimationSet.Keys.BlockLowHeavy,
        };

        /// <summary>
        /// Jump attacks that come down with a landing of their own instead of the plain one. To switch another one on, add
        /// it here and refresh the sets, or type the key into its entry's Landing field.
        /// </summary>
        public static readonly Dictionary<string, string> Landings = new Dictionary<string, string>
        {
            ["j.LP"] = FighterAnimationSet.Keys.LandingKneel,
            ["j.MP"] = FighterAnimationSet.Keys.LandingKneel,
            ["j.HP"] = FighterAnimationSet.Keys.LandingKneel,
        };

        /// <summary>Clip frame of LandingKneel on which the feet arrive (TOUCHDOWN in clips_landing.py).</summary>
        public const int KneelTouchdown = 8;

        /// <summary>
        /// The limb a move strikes with, and the metres between the fighters it is drawn from at the least: about the
        /// reach of the clip less what the elbow or knee can bend. Moves not listed here play as keyed.
        /// </summary>
        public struct Contact
        {
            public string Key, Fighter;
            public FighterAnimationSet.ContactLimb Limb;
            public float Room;
            public bool Hold;

            public Contact(string key, FighterAnimationSet.ContactLimb limb, float room, bool hold = false, string fighter = null)
            {
                Key = key; Limb = limb; Room = room; Hold = hold; Fighter = fighter;
            }
        }

        const FighterAnimationSet.ContactLimb
            RH = FighterAnimationSet.ContactLimb.RightHand, LH = FighterAnimationSet.ContactLimb.LeftHand,
            RF = FighterAnimationSet.ContactLimb.RightFoot, LF = FighterAnimationSet.ContactLimb.LeftFoot,
            Both = FighterAnimationSet.ContactLimb.BothHands;

        public static readonly Contact[] Contacts =
        {
            new Contact("5LP", LH, 1.04f), new Contact("5LK", LF, 0.95f), new Contact("5MP", RH, 1.12f),
            new Contact("5MK", RF, 1.17f), new Contact("5HP", RH, 1.26f), new Contact("5HK", RF, 1.24f),
            new Contact("2LP", LH, 1.04f), new Contact("2LK", LF, 0.95f), new Contact("2MP", RH, 1.06f),
            new Contact("2MK", RF, 1.06f), new Contact("2HP", RH, 1.02f), new Contact("2HK", RF, 1.08f),
            new Contact("j.LP", LH, 0.97f), new Contact("j.LK", LF, 0.87f), new Contact("j.MP", RH, 1.02f),
            new Contact("j.MK", LF, 0.97f), new Contact("j.HP", RH, 1.05f), new Contact("j.HK", RF, 1.02f),
            new Contact("DI", RH, 1.26f), new Contact("Throw", Both, 0.80f), new Contact("BackThrow", Both, 0.80f),
            new Contact("236LP", Both, 1.14f), new Contact("236MP", Both, 1.14f), new Contact("236HP", Both, 1.14f), new Contact("236PP", Both, 1.14f),
            new Contact("623LP", RH, 1.33f), new Contact("623MP", RH, 1.33f), new Contact("623HP", RH, 1.33f), new Contact("623PP", RH, 1.33f),
            new Contact("214LK", RF, 1.05f, true), new Contact("214MK", RF, 1.05f, true), new Contact("214HK", RF, 1.05f, true), new Contact("214KK", RF, 1.05f, true),
            new Contact("236LK", LF, 1.24f, fighter: "Kaito"), new Contact("236MK", LF, 1.24f, fighter: "Kaito"),
            new Contact("236HK", LF, 1.24f, fighter: "Kaito"), new Contact("236KK", LF, 1.24f, fighter: "Kaito"),
            new Contact("236LK", RF, 1.24f, fighter: "Ren"), new Contact("236MK", RF, 1.24f, fighter: "Ren"),
            new Contact("236HK", RF, 1.24f, fighter: "Ren"), new Contact("236KK", RF, 1.24f, fighter: "Ren"),
            new Contact("SA1", Both, 1.24f, fighter: "Kaito"), new Contact("SA3", RH, 1.26f, fighter: "Kaito"), new Contact("CA", RH, 1.26f, fighter: "Kaito"),
            new Contact("SA1", RF, 1.24f, fighter: "Ren"), new Contact("SA3", RH, 1.26f, fighter: "Ren"), new Contact("CA", RH, 1.26f, fighter: "Ren"),
        };

        public static Contact ContactFor(string key, string fighter) =>
            Contacts.FirstOrDefault(c => c.Key == key && (c.Fighter == null || c.Fighter == fighter));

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
                int marked = Apply(set, fighter);
                set.blendTable = table;
                set.breathing = breathing;
                EditorUtility.SetDirty(set);
                Debug.Log($"{fighter}: phase markers on {marked} entries, blend table and breathing assigned ({path})");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>After building clips: adds missing entries, assigns every clip and writes the markers.</summary>
        [MenuItem("Concept Haus/Animation/Refresh Animation Sets")]
        public static void RefreshSets()
        {
            AnimationSetGenerator.UpdateAll();
            SharedClipAssigner.AssignAll();
            ApplyAll();
        }

        /// <summary>Sets the markers on the entries this set has; returns how many were set.</summary>
        public static int Apply(FighterAnimationSet set, string fighter)
        {
            int marked = 0;
            foreach (var t in For(fighter))
            {
                int i = set.entries.FindIndex(e => e.key == t.Key);
                if (i < 0) continue;
                var e = set.entries[i];
                e.strikeMarkers = true;
                e.strikeStart = t.StrikeStart;
                e.strikeEnd = t.StrikeEnd;
                e.startFrame = 0;
                var contact = ContactFor(t.Key, fighter);
                e.contactLimb = contact.Limb;
                e.contactRoom = contact.Room;
                e.holdStrike = contact.Hold;
                e.landing = Landings.TryGetValue(t.Key, out var landing) ? landing : "";
                set.entries[i] = e;
                marked++;
                if (e.clip != null)
                {
                    int clipFrames = Mathf.RoundToInt(e.clip.length * 60f);
                    if (clipFrames != t.Frames)
                        Debug.LogWarning($"{set.name} {t.Key}: clip is {clipFrames} frames, markers assume {t.Frames}; " +
                                         "check the clip source in ArtSource/Blender/anim");
                }
            }
            int kneel = set.entries.FindIndex(e => e.key == FighterAnimationSet.Keys.LandingKneel);
            if (kneel >= 0)
            {
                var e = set.entries[kneel];
                e.startFrame = KneelTouchdown;
                set.entries[kneel] = e;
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
            if (table != null)
            {
                table.AddMissingRules();
                EditorUtility.SetDirty(table);
                return table;
            }
            Directory.CreateDirectory(AnimationSetGenerator.Folder);
            table = ScriptableObject.CreateInstance<AnimationBlendTable>();
            table.Reset();
            AssetDatabase.CreateAsset(table, BlendTablePath);
            return table;
        }

        /// <summary>
        /// The additive breathing loop (<see cref="BreathingClip"/>): chest, shoulders, neck and head only.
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

        /// <summary>The deep breath at the end of a match (<see cref="BreathingClip.BuildHeave"/>).</summary>
        public static AnimationClip GetOrCreateHeavingClip()
        {
            const string path = BreathingFolder + "/Heaving.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip != null) return clip;
            Directory.CreateDirectory(BreathingFolder);
            clip = BreathingClip.BuildHeave();
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        public const int BreathingFrames = BreathingClip.Frames;

        public static AnimationClip BuildBreathingClip() => BreathingClip.Build();
    }
}
