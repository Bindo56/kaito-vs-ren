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

        [Serializable]
        public struct Entry
        {
            public string key;
            public AnimationClip clip;
            public bool loop;
            public Timing timing;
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
                DashForward, DashBack, BlockStand, BlockCrouch, HitStand, HitCrouch, AirHit, Knockdown,
                Thrown, ThrowHold, ThrowTech, KO, Parry, ParryRecovery, DriveRush, Crumple, WallSplat, WalkIn, Intro, Win,
            };

            /// <summary>Loops by default: everything else plays once over the action.</summary>
            public static bool LoopsByDefault(string key) =>
                key == Idle || key == WalkForward || key == WalkIn || key == WalkBack || key == Crouch || key == AirHit ||
                key == BlockStand || key == BlockCrouch || key == Parry || key == DriveRush;
        }

        public List<Entry> entries = new List<Entry>();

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
