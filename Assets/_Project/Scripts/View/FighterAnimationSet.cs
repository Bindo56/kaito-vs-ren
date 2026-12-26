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
        public enum ContactLimb : byte { None, RightHand, RightFoot, LeftHand, LeftFoot, BothHands }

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
            [Tooltip("Metres between the fighters this strike needs to be drawn at full stretch; closer than that the attacker is drawn stepping back. 0: the limb's default.")]
            public float contactRoom;
            [Tooltip("Shows the strike pose for the whole freeze, on whichever active frame it landed (spinning kicks).")]
            public bool holdStrike;

            [Tooltip("Jump attacks only: key of the clip to come down with instead of the plain landing (\"LandingKneel\"). Its start frame is the one the feet arrive on. Empty: the plain landing.")]
            public string landing;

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
            /// <summary>Down on one knee and up again; only after jump attacks that ask for it, see <see cref="Entry.landing"/>.</summary>
            public const string LandingKneel = "LandingKneel";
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
            // Blocked hits by where the guard met them and how hard; BlockStand and BlockCrouch are the fallbacks.
            public const string BlockHighLight = "BlockHighLight";
            public const string BlockHighHeavy = "BlockHighHeavy";
            public const string BlockBodyLight = "BlockBodyLight";
            public const string BlockBodyHeavy = "BlockBodyHeavy";
            public const string BlockCrouchLight = "BlockCrouchLight";
            public const string BlockCrouchHeavy = "BlockCrouchHeavy";
            public const string BlockLowLight = "BlockLowLight";
            public const string BlockLowHeavy = "BlockLowHeavy";
            /// <summary>Launched or hit in the air; opens on a head blow. The others open folded over the blow, or swept.</summary>
            public const string AirHit = "AirHit";
            public const string AirHitBody = "AirHitBody";
            public const string AirHitLeg = "AirHitLeg";
            /// <summary>Knocked off standing feet by a blow to the head, the body or the legs, or already falling.</summary>
            public const string Knockdown = "Knockdown";
            public const string KnockdownBody = "KnockdownBody";
            public const string KnockdownLeg = "KnockdownLeg";
            public const string KnockdownLand = "KnockdownLand";
            /// <summary>From the knees on to the chest at the end of a crumple.</summary>
            public const string KnockdownSlump = "KnockdownSlump";
            /// <summary>Down the wall into a seat, after a wall splat.</summary>
            public const string KnockdownWall = "KnockdownWall";
            /// <summary>After a back throw: ends facing the other way, mirrored, which is the stance once the fighter has turned.</summary>
            public const string KnockdownTurn = "KnockdownTurn";
            public const string Thrown = "Thrown";
            public const string ThrowHold = "ThrowHold";
            public const string BackThrowHold = "BackThrowHold";
            /// <summary>What this fighter's throws do to the victim; played by the victim from the thrower's set.</summary>
            public const string ThrowVictim = "ThrowVictim";
            public const string BackThrowVictim = "BackThrowVictim";
            public const string ThrowTech = "ThrowTech";
            public const string KO = "KO";
            public const string KOBody = "KOBody";
            public const string KOLeg = "KOLeg";
            public const string KOLand = "KOLand";
            /// <summary>Off the knee and on the face, when nobody entered a finisher.</summary>
            public const string KOSlump = "KOSlump";
            public const string Parry = "Parry";
            public const string ParryRecovery = "ParryRecovery";
            public const string DriveRush = "DriveRush";
            public const string Crumple = "Crumple";
            public const string WallSplat = "WallSplat";
            /// <summary>The whole walk-in to the stop, on the spot: the stage moves the fighter over the clip's footsteps.</summary>
            public const string WalkIn = "WalkIn";
            /// <summary>Round 1 entrance, sampled by time while the match intro plays.</summary>
            public const string Intro = "Intro";
            /// <summary>The second entrance: its shots one after the other, with a pause between them (KicksIntro).</summary>
            public const string Intro2 = "Intro2";
            /// <summary>Victory pose for the match winner, sampled by time once the deciding round is won.</summary>
            public const string Win = "Win";
            /// <summary>After the K.O. that decides the match: the legs give way, and down on one knee they wait for the finisher.</summary>
            public const string DazedDrop = "DazedDrop";
            public const string Dazed = "Dazed";
            // The finishers, sampled by time (View/Finishers): the loser's and the winner's part in them.
            public const string FinishFreeze = "FinishFreeze";
            public const string FinishDrown = "FinishDrown";
            public const string FinishCoal = "FinishCoal";
            public const string FinishLift = "FinishLift", FinishReel = "FinishReel";
            public const string FinishBreath = "FinishBreath";
            public const string FinishTide = "FinishTide";
            public const string FinishTouch = "FinishTouch";
            public const string FinishFire = "FinishFire";

            public static readonly string[] All =
            {
                Idle, WalkForward, WalkBack, Crouch, PreJump, JumpNeutral, JumpForward, JumpBack, Landing, LandingKneel,
                DashForward, DashBack, BlockStand, BlockCrouch, HitStand, HitCrouch,
                HitHeadLight, HitHeadHeavy, HitBodyLight, HitBodyHeavy,
                HitLegLight, HitLegHeavy, HitCrouchLight, HitCrouchHeavy,
                BlockHighLight, BlockHighHeavy, BlockBodyLight, BlockBodyHeavy,
                BlockCrouchLight, BlockCrouchHeavy, BlockLowLight, BlockLowHeavy,
                AirHit, AirHitBody, AirHitLeg, Knockdown, KnockdownBody, KnockdownLeg, KnockdownLand, KnockdownSlump, KnockdownWall, KnockdownTurn,
                Thrown, ThrowHold, BackThrowHold, ThrowVictim, BackThrowVictim, ThrowTech,
                KO, KOBody, KOLeg, KOLand, KOSlump, Parry, ParryRecovery, DriveRush, Crumple, WallSplat, WalkIn, Intro, Intro2, Win,
                DazedDrop, Dazed, FinishFreeze, FinishDrown, FinishCoal, FinishLift, FinishReel, FinishBreath, FinishTide, FinishTouch, FinishFire,
            };

            /// <summary>Loops by default: everything else plays once over the action.</summary>
            public static bool LoopsByDefault(string key) =>
                key == Idle || key == WalkForward || key == WalkBack || key == Crouch ||
                key == BlockStand || key == BlockCrouch || key == Parry || key == DriveRush || key == Dazed || key == FinishReel;
        }

        public List<Entry> entries = new List<Entry>();

        [Tooltip("Optional additive breathing loop (chest, upper chest and neck only), layered over walk, long recoveries and held poses.")]
        public AnimationClip breathing;
        [Tooltip("Optional additive loop of a deep breath: chest, shoulders, arms and head. For the end of a match, when both are out of breath.")]
        public AnimationClip heaving;

        [Tooltip("Optional additive flinches (spine, chest, neck and head), played when a fighter already in hit or block stun is hit again. Alternated left and right.")]
        public AnimationClip[] rehitJolts = new AnimationClip[0];

        [Tooltip("Crossfade lengths between states. Empty: the built-in defaults.")]
        public AnimationBlendTable blendTable;

        [HideInInspector, Tooltip("Outermost points of skin and clothes, so that a lying body rests on the floor. Written by Concept Haus > Animation > Refresh Skin Points.")]
        public FloorContact.SkinPoint[] skin = new FloorContact.SkinPoint[0];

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

        /// <summary>Index of the entry for this key when it has a clip, or -1.</summary>
        public int IndexOf(string key) => TryGet(key, out _) ? _lookup[key] : -1;

        void BuildLookup()
        {
            _lookup = new Dictionary<string, int>(entries.Count);
            for (int i = 0; i < entries.Count; i++)
                if (!string.IsNullOrEmpty(entries[i].key)) _lookup[entries[i].key] = i;
        }

        void OnValidate() => _lookup = null;
    }
}
