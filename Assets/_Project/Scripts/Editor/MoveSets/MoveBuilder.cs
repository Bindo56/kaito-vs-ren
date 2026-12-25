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
        public const int DriveImpactPriority = 50;
        public const int SuperPriority = 90;
        public const int CriticalArtPriority = 95;
        public const int DriveImpactCost = 10_000;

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
            juggleIncrease = 1, // a juggled victim takes one normal at most
        };

        /// <summary>
        /// Freeze of a striking special by strength: light, medium, then heavy and Overdrive. Projectiles keep their own,
        /// since only the victim freezes there and it would change the frame advantage.
        /// </summary>
        static int SpecialHitstop(InputBits buttons) =>
            buttons == InputBits.LP || buttons == InputBits.LK ? 11 : buttons == InputBits.MP || buttons == InputBits.MK ? 12 : 14;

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
            int recovery = buttons == InputBits.Punches ? 30 : 36; // Overdrive stays short enough to follow up on its launch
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
            var hit = Hit(startup, startup + active - 1, new RectCm(10, 78, 92, 210), damage, HitHeight.Mid, SpecialHitstop(buttons), 0);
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
                new MotionKeyData { from = startup, to = startup + active - 1, velXCm = 0f, takeOffVelYCm = riseCm },
            };
            m.command = Special(Motion.DragonPunch, buttons, DpPriority);
            return m;
        }

        public static MoveData Cyclone(string id, string displayName, InputBits buttons, int startup, int active, int recovery,
            int onBlock, int damage)
        {
            var m = Create(id, displayName, MoveKind.Special, Posture.Standing, startup, active, recovery, 0, onBlock);
            var hit = Hit(startup, startup + active - 1, new RectCm(-10, 95, 70, 135), damage, HitHeight.Mid, SpecialHitstop(buttons), 40);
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
            var hit = Hit(startup, startup + 2, new RectCm(20, 110, 90, 150), damage, HitHeight.Mid, SpecialHitstop(buttons), 45);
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

        // ------------------------------------------------------------------ universal Drive move and supers

        /// <summary>
        /// Drive Impact (HP+HK): slow, armored through two hits, knocks down, splats a cornered victim against
        /// the wall, crumples on Punish Counter or after armoring, and stuns a Burnout defender who blocks it
        /// in the corner. Cancelable from special-cancelable normals.
        /// </summary>
        public static MoveData DriveImpact()
        {
            const int startup = 26, active = 2, recovery = 35;
            var m = Create("DI", "Drive Impact", MoveKind.Special, Posture.Standing, startup, active, recovery, 0, -3);
            var hit = Hit(startup, startup + active - 1, new RectCm(20, 100, 60, 150), 800, HitHeight.Mid, 20, 60);
            hit.reaction = HitReaction.Knockdown;
            hit.hitstun = 1; // knockdown: stun is unused
            hit.driveDamage = 5_000;
            hit.effects = HitEffects.WallSplat | HitEffects.Crumple | HitEffects.BurnoutStun;
            m.hits = new[] { hit };
            m.armorFrom = 1;
            m.armorTo = 27;
            m.armorHits = 2;
            m.motion = new[] { new MotionKeyData { from = 12, to = startup, velXCm = 2.5f } };
            m.command = new CommandData
            {
                buttons = InputBits.HP | InputBits.HK,
                buttonCount = 2,
                posture = Posture.Standing,
                driveCost = DriveImpactCost,
                priority = DriveImpactPriority,
            };
            return m;
        }

        static CommandData SuperCommand(Motion motion, InputBits buttons, int bars, bool criticalArt) => new CommandData
        {
            motion = motion,
            buttons = buttons,
            buttonCount = 1,
            posture = Posture.Standing,
            superCost = bars,
            criticalArt = criticalArt,
            priority = criticalArt ? CriticalArtPriority : SuperPriority,
        };

        /// <summary>A super's hit: juggles anything, ends in a knockdown, guarantees a share of its damage.</summary>
        static HitData SuperHit(int from, int to, RectCm box, int damage, int minPercent, int hitstop, bool last)
        {
            var h = Hit(from, to, box, damage, HitHeight.Mid, hitstop, last ? 60 : 5);
            h.minDamagePercent = minPercent;
            h.juggleLimit = 20;
            h.juggleIncrease = 0;
            if (last)
            {
                h.reaction = HitReaction.Launch;
                h.launchVelXCm = 2f;
                h.launchVelYCm = 9f;
                h.juggleStart = 20; // nothing follows a finished super
                h.hitstun = 1;
            }
            return h;
        }

        /// <summary>Multi-hit beam/fireball super.</summary>
        public static MoveData SuperProjectile(string id, string displayName, Motion motion, InputBits buttons, int startup,
            int onBlock, int damage, int hits, int minPercent, int invulnTo)
        {
            const int recovery = 40;
            var m = Create(id, displayName, MoveKind.Super, Posture.Standing, startup, 1, recovery, 0, onBlock);
            var hit = SuperHit(0, 0, new RectCm(-45, 45, -40, 40), damage / hits, minPercent, 6, last: false);
            hit.reaction = HitReaction.Knockdown; // a clean hit carries the victim to a knockdown
            hit.hitstun = 1;
            m.projectile = new ProjectileData
            {
                enabled = true,
                offsetXCm = 70,
                offsetYCm = 105,
                speedCm = 9f,
                lifetime = 120,
                box = new RectCm(-45, 45, -40, 40),
                hit = hit,
                hits = hits,
                hitInterval = 3,
            };
            m.invulnerable = new[] { new InvulnData { from = 1, to = invulnTo, kinds = Invulnerability.Strike | Invulnerability.Throw } };
            m.command = SuperCommand(motion, buttons, 1, false);
            return m;
        }

        /// <summary>Rising multi-hit uppercut super, fully invulnerable through its start.</summary>
        public static MoveData SuperRise(string id, string displayName, Motion motion, InputBits buttons, int startup,
            int damage, int minPercent, int invulnTo, int bars, bool criticalArt)
        {
            const int hits = 4, spacing = 4;
            int active = (hits - 1) * spacing + 1;
            int lastActive = startup + active - 1;
            var m = Create(id, displayName, MoveKind.Super, Posture.Standing, startup, active, 40, 0, -40);
            var list = new HitData[hits];
            int perHit = damage / hits;
            for (int i = 0; i < hits; i++)
            {
                int f = startup + i * spacing;
                bool last = i == hits - 1;
                int to = last ? lastActive : f;
                list[i] = SuperHit(f, to, new RectCm(0, 90, 0, 240), perHit, minPercent, last ? 16 : 4, last);
                if (!last)
                {
                    // Holds the victim in place between hits.
                    list[i].reaction = HitReaction.Launch;
                    list[i].launchVelXCm = 0.3f;
                    list[i].launchVelYCm = 5f;
                    list[i].juggleStart = 0;
                    list[i].hitstun = 1;
                }
            }
            m.hits = list;
            m.hitsInSequence = true;
            m.invulnerable = new[]
            {
                new InvulnData { from = 1, to = invulnTo, kinds = Invulnerability.Strike | Invulnerability.Throw | Invulnerability.Projectile },
            };
            m.motion = new[]
            {
                new MotionKeyData { from = 1, to = startup - 1, velXCm = 2f },
                new MotionKeyData { from = startup, to = lastActive, velXCm = 1f, takeOffVelYCm = 0 },
            };
            m.command = SuperCommand(motion, buttons, bars, criticalArt);
            return m;
        }

        /// <summary>Dashing multi-hit kick super.</summary>
        public static MoveData SuperRush(string id, string displayName, Motion motion, InputBits buttons, int startup,
            int damage, int minPercent, int invulnTo, int bars, bool criticalArt)
        {
            const int hits = 4, spacing = 3;
            const float rushCm = 6f;
            int active = (hits - 1) * spacing + 1;
            int lastActive = startup + active - 1;
            var m = Create(id, displayName, MoveKind.Super, Posture.Standing, startup, active, 36, 0, -30);
            var list = new HitData[hits];
            for (int i = 0; i < hits; i++)
            {
                int f = startup + i * spacing;
                bool last = i == hits - 1;
                list[i] = SuperHit(f, last ? lastActive : f, new RectCm(10, 105, 40, 150), damage / hits, minPercent, last ? 16 : 4, last);
                if (last) continue;
                list[i].hitstun = 12;
                // somebody caught in the air is carried along, level with the kicks
                list[i].launchVelXCm = rushCm;
                list[i].launchVelYCm = 1.5f;
            }
            m.hits = list;
            m.hitsInSequence = true;
            m.invulnerable = new[] { new InvulnData { from = 1, to = invulnTo, kinds = Invulnerability.Strike | Invulnerability.Throw } };
            m.motion = new[] { new MotionKeyData { from = 2, to = lastActive, velXCm = rushCm } };
            m.command = SuperCommand(motion, buttons, bars, criticalArt);
            return m;
        }
    }
}