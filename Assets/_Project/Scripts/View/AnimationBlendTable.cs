using System;
using System.Collections.Generic;
using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.View
{
    /// <summary>Groups of states that share crossfade lengths in <see cref="AnimationBlendTable"/>.</summary>
    public enum BlendCategory : byte
    {
        /// <summary>Matches every category in a rule.</summary>
        Any,
        /// <summary>Stand, crouch, walks.</summary>
        Neutral,
        /// <summary>Block stun and parry.</summary>
        Guard,
        /// <summary>Normals, specials, supers, throws.</summary>
        Attack,
        /// <summary>Hit stun, juggles, being thrown, crumple, wall splat, K.O.</summary>
        Reaction,
        /// <summary>Pre-jump and jump.</summary>
        Air,
        Landing,
        /// <summary>Dashes and Drive Rush.</summary>
        Dash,
        /// <summary>On the floor, then waking up.</summary>
        Down,
        /// <summary>Poses with no sim state: walk-in, entrance, victory.</summary>
        Pose,
        /// <summary>Down on one knee after a jump attack: deep, so it takes a little longer to leave.</summary>
        Kneel,
    }

    /// <summary>
    /// How many sim frames a crossfade between two states lasts, by (from, to) category with per-key overrides.
    /// The new clip has weight frame / N on its N-th frame, so 0 and 1 both snap and 4 shows 1/4, 1/2, 3/4, full. Lookup order: key pair, exact category pair, (Any, to), (from, Any), then the default.
    /// Presentation only: frame data never depends on it.
    /// </summary>
    [CreateAssetMenu(menuName = "Concept Haus/Animation Blend Table", fileName = "BlendTable")]
    public sealed class AnimationBlendTable : ScriptableObject
    {
        [Serializable]
        public struct CategoryRule
        {
            public BlendCategory from;
            public BlendCategory to;
            [Min(0)] public int frames;

            public CategoryRule(BlendCategory from, BlendCategory to, int frames)
            {
                this.from = from;
                this.to = to;
                this.frames = frames;
            }
        }

        [Serializable]
        public struct KeyRule
        {
            [Tooltip("Animation set key the fighter leaves (\"WalkForward\", \"5LP\"). Empty matches any.")]
            public string from;
            [Tooltip("Animation set key the fighter enters. Empty matches any.")]
            public string to;
            [Min(0)] public int frames;

            public KeyRule(string from, string to, int frames)
            {
                this.from = from;
                this.to = to;
                this.frames = frames;
            }
        }

        [Tooltip("Frames when no rule matches.")]
        [Min(0)] public int defaultFrames = 3;
        public List<CategoryRule> rules = new List<CategoryRule>();
        public List<KeyRule> keys = new List<KeyRule>();

        static AnimationBlendTable _defaults;

        /// <summary>The built-in table, used when an animation set has none assigned.</summary>
        public static AnimationBlendTable Defaults
        {
            get
            {
                if (_defaults == null)
                {
                    _defaults = CreateInstance<AnimationBlendTable>();
                    _defaults.name = "Default Blend Table";
                    _defaults.hideFlags = HideFlags.HideAndDontSave;
                    _defaults.Reset();
                }
                return _defaults;
            }
        }

        /// <summary>Starting values (frames at 60 fps), to be tuned by eye in the animation viewer.</summary>
        public void Reset()
        {
            defaultFrames = 3;
            rules = new List<CategoryRule>
            {
                // Impact reads on the contact frame: never fade into a reaction.
                new CategoryRule(BlendCategory.Any, BlendCategory.Reaction, 0),
                // The same for a hit that knocks down: the hit freeze would hold a fade half way, still in the stance.
                new CategoryRule(BlendCategory.Any, BlendCategory.Down, 0),
                // Guard goes up fast and comes down softly.
                new CategoryRule(BlendCategory.Any, BlendCategory.Guard, 2),
                new CategoryRule(BlendCategory.Guard, BlendCategory.Neutral, 4),
                new CategoryRule(BlendCategory.Guard, BlendCategory.Attack, 2),
                // Stand <> crouch, idle <> walk.
                new CategoryRule(BlendCategory.Neutral, BlendCategory.Neutral, 4),
                // Out of neutral the startup shows almost at once; clamped under each move's startup anyway.
                new CategoryRule(BlendCategory.Neutral, BlendCategory.Attack, 2),
                // Chains and cancels: the next startup has to be visible right away (half weight on its first frame).
                new CategoryRule(BlendCategory.Attack, BlendCategory.Attack, 2),
                new CategoryRule(BlendCategory.Attack, BlendCategory.Neutral, 3),
                new CategoryRule(BlendCategory.Reaction, BlendCategory.Neutral, 4),
                new CategoryRule(BlendCategory.Reaction, BlendCategory.Attack, 2),
                // Jump takeoff and landing.
                new CategoryRule(BlendCategory.Any, BlendCategory.Air, 2),
                new CategoryRule(BlendCategory.Air, BlendCategory.Landing, 2),
                new CategoryRule(BlendCategory.Air, BlendCategory.Attack, 1),
                new CategoryRule(BlendCategory.Landing, BlendCategory.Neutral, 3),
                new CategoryRule(BlendCategory.Landing, BlendCategory.Attack, 1),
                new CategoryRule(BlendCategory.Attack, BlendCategory.Kneel, 4),
                new CategoryRule(BlendCategory.Air, BlendCategory.Kneel, 4),
                // Hit out of the air: from flat on the back to feet first, over most of what is left of the fall.
                new CategoryRule(BlendCategory.Reaction, BlendCategory.Kneel, 11),
                new CategoryRule(BlendCategory.Kneel, BlendCategory.Neutral, 9),
                new CategoryRule(BlendCategory.Kneel, BlendCategory.Attack, 3),
                new CategoryRule(BlendCategory.Kneel, BlendCategory.Dash, 4),
                new CategoryRule(BlendCategory.Any, BlendCategory.Dash, 2),
                new CategoryRule(BlendCategory.Dash, BlendCategory.Neutral, 3),
                new CategoryRule(BlendCategory.Down, BlendCategory.Neutral, 4),
                new CategoryRule(BlendCategory.Down, BlendCategory.Attack, 2),
                // One staged pose after another shows each as it is made. The entrance goes on in the very pose the walk-in
                // ends in, with the hands on their way: a blend would hold them still for a moment.
                new CategoryRule(BlendCategory.Pose, BlendCategory.Pose, 0),
                // Out of the walk-in, entrance or victory pose into the fight.
                new CategoryRule(BlendCategory.Pose, BlendCategory.Any, 4),
            };
            keys = new List<KeyRule>
            {
                // The stride can be anywhere when the walk stops.
                new KeyRule(FighterAnimationSet.Keys.WalkForward, FighterAnimationSet.Keys.Idle, 5),
                new KeyRule(FighterAnimationSet.Keys.WalkBack, FighterAnimationSet.Keys.Idle, 5),
                // Out of the hands and onto the floor: the arms and legs are still flying.
                new KeyRule(FighterAnimationSet.Keys.ThrowVictim, FighterAnimationSet.Keys.KnockdownLand, 5),
                new KeyRule(FighterAnimationSet.Keys.BackThrowVictim, FighterAnimationSet.Keys.KnockdownTurn, 5),
                // The body has turned round, and the model is mirrored on the next frame: nothing in between.
                new KeyRule(FighterAnimationSet.Keys.KnockdownTurn, "", 0),
                // Every other way up ends in the very stance the idle begins with, and the feet stay where they are.
                new KeyRule(FighterAnimationSet.Keys.Knockdown, FighterAnimationSet.Keys.Idle, 0),
                new KeyRule(FighterAnimationSet.Keys.KnockdownBody, FighterAnimationSet.Keys.Idle, 0),
                new KeyRule(FighterAnimationSet.Keys.KnockdownLeg, FighterAnimationSet.Keys.Idle, 0),
                new KeyRule(FighterAnimationSet.Keys.KnockdownLand, FighterAnimationSet.Keys.Idle, 0),
                new KeyRule(FighterAnimationSet.Keys.KnockdownSlump, FighterAnimationSet.Keys.Idle, 0),
                new KeyRule(FighterAnimationSet.Keys.KnockdownWall, FighterAnimationSet.Keys.Idle, 0),
                // The legs give way out of whatever the last blow left him in, and the loop goes on in the very pose the drop ends in.
                new KeyRule(FighterAnimationSet.Keys.DazedDrop, FighterAnimationSet.Keys.Dazed, 0),
                new KeyRule("", FighterAnimationSet.Keys.DazedDrop, 14),
                new KeyRule(FighterAnimationSet.Keys.Dazed, FighterAnimationSet.Keys.KOSlump, 10),
                // An escape is no hit: the hands leave the grip and push off.
                new KeyRule("", FighterAnimationSet.Keys.ThrowTech, 5),
                // Out of a juggle onto the floor: no new hit, so it flows.
                new KeyRule("", FighterAnimationSet.Keys.KnockdownLand, 3),
            };
        }

        /// <summary>Adds the built-in rules for category and key pairs this table says nothing about; tuned ones stay.</summary>
        public void AddMissingRules()
        {
            foreach (var rule in Defaults.rules)
                if (!rules.Exists(r => r.from == rule.from && r.to == rule.to)) rules.Add(rule);
            foreach (var key in Defaults.keys)
                if (!keys.Exists(k => k.from == key.from && k.to == key.to)) keys.Add(key);
        }

        /// <summary>Crossfade frames from one state to the next, before any per-move clamp.</summary>
        public int FramesFor(BlendCategory from, string fromKey, BlendCategory to, string toKey)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                var k = keys[i];
                if ((string.IsNullOrEmpty(k.from) || k.from == fromKey) && (string.IsNullOrEmpty(k.to) || k.to == toKey))
                    return Mathf.Max(0, k.frames);
            }
            if (Find(from, to, out int n)) return n;
            if (Find(BlendCategory.Any, to, out n)) return n;
            if (Find(from, BlendCategory.Any, out n)) return n;
            return Mathf.Max(0, defaultFrames);
        }

        bool Find(BlendCategory from, BlendCategory to, out int frames)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i].from != from || rules[i].to != to) continue;
                frames = Mathf.Max(0, rules[i].frames);
                return true;
            }
            frames = 0;
            return false;
        }

        /// <summary>The category a sim state blends as.</summary>
        public static BlendCategory CategoryOf(in FighterState f) => CategoryOf(f.ActionId);

        public static BlendCategory CategoryOf(ActionId a)
        {
            if (a.IsMove()) return BlendCategory.Attack;
            switch (a)
            {
                case ActionId.Stand:
                case ActionId.Crouch:
                case ActionId.WalkForward:
                case ActionId.WalkBack:
                    return BlendCategory.Neutral;
                case ActionId.Blockstun:
                case ActionId.CrouchBlockstun:
                case ActionId.Parry:
                case ActionId.ParryRecovery:
                    return BlendCategory.Guard;
                case ActionId.PreJump:
                case ActionId.Jump:
                    return BlendCategory.Air;
                case ActionId.Landing:
                    return BlendCategory.Landing;
                case ActionId.DashForward:
                case ActionId.DashBack:
                case ActionId.DriveRush:
                    return BlendCategory.Dash;
                case ActionId.Knockdown:
                    return BlendCategory.Down;
                case ActionId.ThrowHold:
                    return BlendCategory.Attack;
                default:
                    return BlendCategory.Reaction;
            }
        }

        /// <summary>The category of an animation set key, for previews with no sim state (the animation viewer).</summary>
        public static BlendCategory CategoryOf(string key)
        {
            switch (key)
            {
                case FighterAnimationSet.Keys.Idle:
                case FighterAnimationSet.Keys.Crouch:
                case FighterAnimationSet.Keys.WalkForward:
                case FighterAnimationSet.Keys.WalkBack:
                    return BlendCategory.Neutral;
                case FighterAnimationSet.Keys.BlockStand:
                case FighterAnimationSet.Keys.BlockCrouch:
                case FighterAnimationSet.Keys.BlockHighLight:
                case FighterAnimationSet.Keys.BlockHighHeavy:
                case FighterAnimationSet.Keys.BlockBodyLight:
                case FighterAnimationSet.Keys.BlockBodyHeavy:
                case FighterAnimationSet.Keys.BlockCrouchLight:
                case FighterAnimationSet.Keys.BlockCrouchHeavy:
                case FighterAnimationSet.Keys.BlockLowLight:
                case FighterAnimationSet.Keys.BlockLowHeavy:
                case FighterAnimationSet.Keys.Parry:
                case FighterAnimationSet.Keys.ParryRecovery:
                    return BlendCategory.Guard;
                case FighterAnimationSet.Keys.PreJump:
                case FighterAnimationSet.Keys.JumpNeutral:
                case FighterAnimationSet.Keys.JumpForward:
                case FighterAnimationSet.Keys.JumpBack:
                    return BlendCategory.Air;
                case FighterAnimationSet.Keys.Landing:
                    return BlendCategory.Landing;
                case FighterAnimationSet.Keys.LandingKneel:
                    return BlendCategory.Kneel;
                case FighterAnimationSet.Keys.DashForward:
                case FighterAnimationSet.Keys.DashBack:
                case FighterAnimationSet.Keys.DriveRush:
                    return BlendCategory.Dash;
                case FighterAnimationSet.Keys.Knockdown:
                case FighterAnimationSet.Keys.KnockdownBody:
                case FighterAnimationSet.Keys.KnockdownLeg:
                case FighterAnimationSet.Keys.KnockdownLand:
                case FighterAnimationSet.Keys.KnockdownSlump:
                case FighterAnimationSet.Keys.KnockdownWall:
                case FighterAnimationSet.Keys.KnockdownTurn:
                    return BlendCategory.Down;
                case FighterAnimationSet.Keys.BackThrowHold:
                case FighterAnimationSet.Keys.ThrowHold:
                    return BlendCategory.Attack;
                case FighterAnimationSet.Keys.HitStand:
                case FighterAnimationSet.Keys.HitCrouch:
                case FighterAnimationSet.Keys.HitHeadLight:
                case FighterAnimationSet.Keys.HitHeadHeavy:
                case FighterAnimationSet.Keys.HitBodyLight:
                case FighterAnimationSet.Keys.HitBodyHeavy:
                case FighterAnimationSet.Keys.HitLegLight:
                case FighterAnimationSet.Keys.HitLegHeavy:
                case FighterAnimationSet.Keys.HitCrouchLight:
                case FighterAnimationSet.Keys.HitCrouchHeavy:
                case FighterAnimationSet.Keys.AirHit:
                case FighterAnimationSet.Keys.AirHitBody:
                case FighterAnimationSet.Keys.AirHitLeg:
                case FighterAnimationSet.Keys.ThrowVictim:
                case FighterAnimationSet.Keys.BackThrowVictim:
                case FighterAnimationSet.Keys.KOBody:
                case FighterAnimationSet.Keys.KOLeg:
                case FighterAnimationSet.Keys.KOLand:
                case FighterAnimationSet.Keys.KOSlump:
                case FighterAnimationSet.Keys.Thrown:
                case FighterAnimationSet.Keys.ThrowTech:
                case FighterAnimationSet.Keys.KO:
                case FighterAnimationSet.Keys.Crumple:
                case FighterAnimationSet.Keys.WallSplat:
                case FighterAnimationSet.Keys.DazedDrop:
                case FighterAnimationSet.Keys.Dazed:
                    return BlendCategory.Reaction;
                case FighterAnimationSet.Keys.WalkIn:
                case FighterAnimationSet.Keys.Intro:
                case FighterAnimationSet.Keys.Intro2:
                case FighterAnimationSet.Keys.Win:
                case FighterAnimationSet.Keys.FinishFreeze:
                case FighterAnimationSet.Keys.FinishDrown:
                case FighterAnimationSet.Keys.FinishCoal:
                case FighterAnimationSet.Keys.FinishLift:
                case FighterAnimationSet.Keys.FinishReel:
                case FighterAnimationSet.Keys.FinishBreath:
                case FighterAnimationSet.Keys.FinishTide:
                case FighterAnimationSet.Keys.FinishTouch:
                case FighterAnimationSet.Keys.FinishFire:
                    return BlendCategory.Pose;
                default:
                    return BlendCategory.Attack; // move ids
            }
        }
    }
}
