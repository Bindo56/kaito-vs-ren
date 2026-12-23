using System;
using System.Collections.Generic;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>
    /// Which clip poses a fighter for each sim state. Keys are the universal state names in
    /// <see cref="FighterAnimationSet.Keys"/> or a move id ("5LP", "236HP"). Presentation only: the sim never reads it.
    /// </summary>
    [CreateAssetMenu(menuName = "Concept Haus/Fighter Animation Set", fileName = "AnimationSet")]
    public sealed class FighterAnimationSet : ScriptableObject
    {
        public enum Timing
        {
            /// <summary>Stretch the clip over the action's length in sim frames (moves, dashes, landings).</summary>
            MatchFrames,
            /// <summary>Play at the clip's own speed, 60 sim frames per second (idles, walks).</summary>
            Native,
        }

        /// <summary>The limb a move strikes with, for the contact correction on hit.</summary>
        public enum ContactLimb : byte { None, RightHand, RightFoot }

        [Serializable]
        public struct Entry
        {
            public string key;
            public AnimationClip clip;
            public bool loop;
            public Timing timing;

            // Phase markers, in clip frames at 60 fps. Flags rather than -1 sentinels so entries saved before the
            // markers existed (all zeros) keep the plain behaviour.
            [Tooltip("The clip has strike markers: startup, active and recovery are each fitted to their own span of the clip.")]
            public bool strikeMarkers;
            [Tooltip("Clip frame where the strike pose is reached; shown on the move's first active frame.")]
            public int strikeStart;
            [Tooltip("Clip frame where the strike pose is left; shown on the move's last active frame.")]
            public int strikeEnd;
            [Tooltip("Clip frame shown on the action's first frame, for reactions that open on the impact pose. 0: the clip's start.")]
            public int startFrame;
            [Tooltip("Use blendIn instead of the blend table for crossfades into this clip.")]
            public bool overrideBlend;
            [Tooltip("Crossfade frames into this clip when overrideBlend is on. 0 snaps.")]
            public int blendIn;
            [Tooltip("On hit, this limb is drawn onto the victim's body during hitstop. None: the clip plays as keyed.")]
            public ContactLimb contactLimb;

            /// <summary>Strike markers are set and ordered.</summary>
            public bool HasStrikeMarkers => strikeMarkers && strikeStart >= 0 && strikeEnd >= strikeStart;

            /// <summary>Blend-in override in frames, or -1 when the blend table decides.</summary>
            public int BlendInOverride => overrideBlend ? Mathf.Max(0, blendIn) : -1;
        }

        /// <summary>Universal state keys, in the order the editor lists them.</summary>
        public static class Keys
        {
            public const string Idle = "Idle";
            public const string WalkForward = "WalkForward";
            public const string WalkBack = "WalkBack";
            public const string Crouch = "Crouch";
            public const string PreJump = "PreJump";
            public const string JumpNeutral = "JumpNeutral";
            public const string JumpForward = "JumpForward";
            public const string JumpBack = "JumpBack";
            public const string Landing = "Landing";
            public const string DashForward = "DashForward";
            public const string DashBack = "DashBack";
            public const string BlockStand = "BlockStand";
            public const string BlockCrouch = "BlockCrouch";
            public const string HitStand = "HitStand";
            public const string HitCrouch = "HitCrouch";
            // Grounded hits by where they landed and how hard; HitStand and HitCrouch are the fallbacks.
            public const string HitHeadLight = "HitHeadLight";
            public const string HitHeadHeavy = "HitHeadHeavy";
            public const string HitBodyLight = "HitBodyLight";
            public const string HitBodyHeavy = "HitBodyHeavy";
            public const string HitLegLight = "HitLegLight";
            public const string HitLegHeavy = "HitLegHeavy";
            public const string HitCrouchLight = "HitCrouchLight";
            public const string HitCrouchHeavy = "HitCrouchHeavy";
            public const string AirHit = "AirHit";
            public const string Knockdown = "Knockdown";
            public const string Thrown = "Thrown";
            public const string ThrowHold = "ThrowHold";
            public const string ThrowTech = "ThrowTech";
            public const string KO = "KO";
            public const string Parry = "Parry";
            public const string ParryRecovery = "ParryRecovery";
            public const string DriveRush = "DriveRush";
            public const string Crumple = "Crumple";
            public const string WallSplat = "WallSplat";
            /// <summary>Upright, relaxed walk on the spot for the match walk-in, before the entrance.</summary>
            public const string WalkIn = "WalkIn";
            /// <summary>Round 1 entrance, sampled by time while the match intro plays.</summary>
            public const string Intro = "Intro";
            /// <summary>Victory pose for the match winner, sampled by time once the deciding round is won.</summary>
            public const string Win = "Win";

            public static readonly string[] All =
            {
                Idle, WalkForward, WalkBack, Crouch, PreJump, JumpNeutral, JumpForward, JumpBack, Landing,
                DashForward, DashBack, BlockStand, BlockCrouch, HitStand, HitCrouch,
                HitHeadLight, HitHeadHeavy, HitBodyLight, HitBodyHeavy,
                HitLegLight, HitLegHeavy, HitCrouchLight, HitCrouchHeavy, AirHit, Knockdown,
                Thrown, ThrowHold, ThrowTech, KO, Parry, ParryRecovery, DriveRush, Crumple, WallSplat, WalkIn, Intro, Win,
            };

            /// <summary>Loops by default: everything else plays once over the action.</summary>
            public static bool LoopsByDefault(string key) =>
                key == Idle || key == WalkForward || key == WalkIn || key == WalkBack || key == Crouch || key == AirHit ||
                key == BlockStand || key == BlockCrouch || key == Parry || key == DriveRush;
        }

        public List<Entry> entries = new List<Entry>();

        [Tooltip("Optional additive breathing loop (chest, upper chest and neck only), layered over walk, long recoveries and held poses.")]
        public AnimationClip breathing;

        [Tooltip("Optional additive flinches (spine, chest, neck and head), played when a fighter already in hit or block stun is hit again. Alternated left and right.")]
        public AnimationClip[] rehitJolts = new AnimationClip[0];

        [Tooltip("Crossfade lengths between states. Empty: the built-in defaults.")]
        public AnimationBlendTable blendTable;

        Dictionary<string, int> _lookup;

        public bool TryGet(string key, out Entry entry)
        {
            if (_lookup == null || _lookup.Count != entries.Count) BuildLookup();
            if (key != null && _lookup.TryGetValue(key, out int i) && entries[i].clip != null)
            {
                entry = entries[i];
                return true;
            }
            entry = default;
            return false;
        }

        void BuildLookup()
        {
            _lookup = new Dictionary<string, int>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
                if (!string.IsNullOrEmpty(entries[i].key)) _lookup[entries[i].key] = i;
        }

        void OnValidate() => _lookup = null;
    }
}
