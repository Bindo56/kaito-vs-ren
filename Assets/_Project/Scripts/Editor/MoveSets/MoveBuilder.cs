using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Sim;
using UnityEngine;
using Motion = ConceptHaus.Fighting.Sim.Motion;

namespace ConceptHaus.Fighting.Editor.MoveSets
{
    /// <summary>
    /// Shared building blocks for character move sets: one helper per move archetype (normal, jump attack,
    /// throw, projectile, rising uppercut, spinning kick, lunge). Boxes are in cm, facing right.
    /// </summary>
    public static class MoveBuilder
    {
        public const int NormalPriority = 10;
        public const int ThrowPriority = 40;
        public const int SpecialPriority = 60;
        public const int OverdrivePriority = 65;
        public const int DpPriority = 70;
        public const int OverdriveDpPriority = 75;
        public const int OverdriveCost = 20_000;

        /// <summary>Turns a move into its Overdrive version: two buttons, two Drive bars, higher priority.</summary>
        public static MoveData Overdrive(MoveData m, int priority = OverdrivePriority)
        {
            m.command.buttonCount = 2;
            m.command.driveCost = OverdriveCost;
            m.command.priority = priority;
            return m;
        }

        /// <summary>Makes the move's first hit a launcher the victim can be juggled from.</summary>
        public static MoveData Launcher(MoveData m, float velXCm, float velYCm, int juggleStart, int juggleLimit = 0, int juggleIncrease = 1)
        {
            ref var h = ref m.projectile != null && m.projectile.enabled ? ref m.projectile.hit : ref m.hits[0];
            h.reaction = HitReaction.Launch;
            h.launchVelXCm = velXCm;
            h.launchVelYCm = velYCm;
            h.juggleStart = juggleStart;
            h.juggleLimit = juggleLimit;
            h.juggleIncrease = juggleIncrease;
            h.hitstun = 1;
            return m;
        }

        public static MoveData Create(string id, string displayName, MoveKind kind, Posture posture,
            int startup, int active, int recovery, int onHit, int onBlock)
        {
            var m = ScriptableObject.CreateInstance<MoveData>();
            m.name = id;
            m.id = id;
            m.displayName = displayName;
            m.kind = kind;
            m.posture = posture;
            m.startup = startup;
            m.active = active;
            m.recovery = recovery;
            m.onHit = onHit;
            m.onBlock = onBlock;
            return m;
        }

        public static HitData Hit(int from, int to, RectCm box, int damage, HitHeight height, int hitstop, float pushbackCm) => new HitData
        {
            from = from,
            to = to,
            box = box,
            damage = damage,
            height = height,
            reaction = HitReaction.Stun,
            hitstop = hitstop,
            pushbackCm = pushbackCm,
            blockPushbackCm = pushbackCm * 1.2f,
        };

        public static CommandData Button(InputBits button, Posture posture, int priority) => new CommandData
        {
            buttons = button,
            buttonCount = 1,
            posture = posture,
            priority = priority,
        };

        public static CommandData Special(Motion motion, InputBits button, int priority) => new CommandData
        {
            motion = motion,
            buttons = button,
            buttonCount = 1,
            posture = Posture.Standing,
            priority = priority,
        };

        public static MoveData Normal(string id, string displayName, Posture posture, int startup, int active, int recovery,
            int onHit, int onBlock, int damage, InputBits button, RectCm box, HitHeight height, int hitstop,
            float pushbackCm, CancelKinds cancels, bool light = false)
        {
            var m = Create(id, displayName, MoveKind.Normal, posture, startup, active, recovery, onHit, onBlock);
            int last = startup + active - 1;
            m.isLight = light;
            m.hits = new[] { Hit(startup, last, box, damage, height, hitstop, pushbackCm) };
            // Extended limb: hittable a little beyond the body while the attack is out.
            m.hurtboxes = new[]
            {
                new BoxKeyData { from = startup, to = Mathf.Min(last + 2, m.TotalFrames),
                    box = new RectCm(box.left, box.right - 10, box.bottom, box.top) },
            };
            if (cancels != CancelKinds.None)
                m.cancels = new[] { new CancelData { from = startup, to = Mathf.Min(last + 3, m.TotalFrames), kinds = cancels } };
            m.command = Button(button, posture, NormalPriority);
            return m;
        }

        public static MoveData Air(string id, string displayName, int startup, int active, int recovery, int damage,
            InputBits button, RectCm box, int hitstop, int hitstun, int blockstun)
        {
            var m = Create(id, displayName, MoveKind.Normal, Posture.Airborne, startup, active, recovery, 0, 0);
            var hit = Hit(startup, startup + active - 1, box, damage, HitHeight.Overhead, hitstop, 15);
            hit.hitstun = hitstun;
            hit.blockstun = blockstun;
            m.hits = new[] { hit };
            m.command = Button(button, Posture.Airborne, NormalPriority);
            return m;
        }

        public static MoveData Throw(string id, string displayName, bool back, int damage)
        {
            var m = Create(id, displayName, MoveKind.Throw, Posture.Standing, 5, 3, 23, 0, 0);
            m.throwData = new ThrowData
            {
                enabled = true,
                range = new RectCm(0, 90, 0, 150),
                back = back,
                damage = damage,
                holdFrames = 30,
            };
            m.command = new CommandData
            {
                buttons = InputBits.LP | InputBits.LK,
                buttonCount = 2,
                posture = Posture.Standing,
                requireBack = back,
                priority = back ? ThrowPriority + 1 : ThrowPriority,
            };
            return m;
        }

        public static MoveData KiBlast(string id, string displayName, InputBits buttons, int startup, int onBlock, int damage, float speedCm)
        {
            const int recovery = 30;
            var m = Create(id, displayName, MoveKind.Special, Posture.Standing, startup, 1, recovery, onBlock + 4, onBlock);
            var hit = Hit(0, 0, new RectCm(-30, 30, -25, 25), damage, HitHeight.Mid, 12, 30);
            m.projectile = new ProjectileData
            {
                enabled = true,
                offsetXCm = 60,
                offsetYCm = 105,
                speedCm = speedCm,
                lifetime = 150,
                box = new RectCm(-30, 30, -25, 25),
                hit = hit,
                hits = 1,
                hitInterval = 8,
            };
            // The arm is out while the blast forms.
            m.hurtboxes = new[] { new BoxKeyData { from = startup - 2, to = startup + 8, box = new RectCm(20, 60, 90, 130) } };
            m.command = Special(Motion.QuarterCircleForward, buttons, SpecialPriority);
            return m;
        }

        public static MoveData RisingFist(string id, string displayName, InputBits buttons, int startup, int active,
            float riseCm, int landingRecovery, int onBlock, int damage, InvulnData invuln)
        {
            // Airtime under jump gravity: the move ends a few frames after landing.
            int gravity = RulesTable.CreateDefault().Gravity;
            int rise = Mathf.RoundToInt(riseCm * Units.PerCentimeter);
            int airtime = 2 * rise / gravity + 1;
            int total = startup + airtime + landingRecovery;
            int recovery = total - (startup + active - 1);

            var m = Create(id, displayName, MoveKind.Special, Posture.Standing, startup, active, recovery, 0, onBlock);
            var hit = Hit(startup, startup + active - 1, new RectCm(10, 75, 70, 210), damage, HitHeight.Mid, 12, 0);
            hit.reaction = HitReaction.Launch;
            hit.launchVelXCm = 2f;
            hit.launchVelYCm = 10f;
            hit.juggleStart = 4;
            hit.juggleLimit = 3;
            hit.juggleIncrease = 3;
            hit.hitstun = 1; // launch: stun is unused
            m.hits = new[] { hit };
            m.invulnerable = new[] { invuln };
            m.motion = new[]
            {
                new MotionKeyData { from = 1, to = startup - 1, velXCm = 3f },
                new MotionKeyData { from = startup, to = startup + active - 1, velXCm = 1.5f, takeOffVelYCm = riseCm },
            };
            m.command = Special(Motion.DragonPunch, buttons, DpPriority);
            return m;
        }

        public static MoveData Cyclone(string id, string displayName, InputBits buttons, int startup, int active, int recovery,
            int onBlock, int damage)
        {
            var m = Create(id, displayName, MoveKind.Special, Posture.Standing, startup, active, recovery, 0, onBlock);
            var hit = Hit(startup, startup + active - 1, new RectCm(-10, 95, 70, 135), damage, HitHeight.Mid, 12, 40);
            hit.reaction = HitReaction.Knockdown;
            hit.hitstun = 1; // knockdown: stun is unused
            m.hits = new[] { hit };
            m.motion = new[] { new MotionKeyData { from = 4, to = startup + active - 1, velXCm = 3f } };
            m.command = Special(Motion.QuarterCircleBack, buttons, SpecialPriority);
            return m;
        }

        public static MoveData Lunge(string id, string displayName, InputBits buttons, int startup, int recovery,
            int onBlock, int damage, float lungeCm, bool knockdown = true)
        {
            var m = Create(id, displayName, MoveKind.Special, Posture.Standing, startup, 3, recovery, knockdown ? 0 : onBlock + 4, onBlock);
            var hit = Hit(startup, startup + 2, new RectCm(20, 110, 90, 150), damage, HitHeight.Mid, 12, 45);
            if (knockdown)
            {
                hit.reaction = HitReaction.Knockdown;
                hit.hitstun = 1;
            }
            m.hits = new[] { hit };
            m.motion = new[] { new MotionKeyData { from = startup / 2, to = startup, velXCm = lungeCm } };
            m.command = Special(Motion.QuarterCircleForward, buttons, SpecialPriority);
            return m;
        }
    }
}
