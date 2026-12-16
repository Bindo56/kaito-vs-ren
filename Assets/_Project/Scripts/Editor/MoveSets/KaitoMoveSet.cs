using System.Collections.Generic;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Sim;
using UnityEngine;
using Motion = ConceptHaus.Fighting.Sim.Motion;

namespace ConceptHaus.Fighting.Editor.MoveSets
{
    /// <summary>
    /// Kaito's starting move list (Docs: MoveReference, Fighter A). Frame data follows the reference;
    /// boxes are placeholders sized for the capsule stand-ins and get re-fitted when animations land.
    /// Builds in-memory MoveData; <see cref="MoveSetGenerator"/> saves them as assets.
    /// </summary>
    public static class KaitoMoveSet
    {
        const int NormalPriority = 10;
        const int ThrowPriority = 40;
        const int SpecialPriority = 60;
        const int OverdrivePriority = 65;
        const int DpPriority = 70;
        const int OverdriveDpPriority = 75;
        const int OverdriveCost = 20_000;

        public static List<MoveData> Build()
        {
            var moves = new List<MoveData>();

            // Standing normals
            moves.Add(Normal("5LP", "Standing Light Punch", Posture.Standing, 4, 3, 7, +4, -1, 300, InputBits.LP,
                new RectCm(20, 75, 120, 150), HitHeight.Mid, 8, 20, CancelKinds.Chain | CancelKinds.Special, light: true));
            moves.Add(Normal("5LK", "Standing Light Kick", Posture.Standing, 5, 3, 11, +2, -4, 300, InputBits.LK,
                new RectCm(20, 85, 40, 80), HitHeight.Mid, 8, 20, CancelKinds.Special));
            moves.Add(Normal("5MP", "Standing Medium Punch", Posture.Standing, 6, 4, 11, +7, -1, 600, InputBits.MP,
                new RectCm(25, 90, 110, 145), HitHeight.Mid, 10, 25, CancelKinds.Special));
            moves.Add(Normal("5MK", "Standing Medium Kick", Posture.Standing, 9, 3, 18, +4, -4, 700, InputBits.MK,
                new RectCm(25, 110, 40, 90), HitHeight.Mid, 10, 30, CancelKinds.None));
            moves.Add(Normal("5HP", "Standing Heavy Punch", Posture.Standing, 10, 5, 18, +4, -2, 800, InputBits.HP,
                new RectCm(25, 95, 110, 160), HitHeight.Mid, 12, 35, CancelKinds.Special));
            moves.Add(Normal("5HK", "Standing Heavy Kick", Posture.Standing, 12, 4, 20, +9, +1, 900, InputBits.HK,
                new RectCm(30, 115, 90, 140), HitHeight.Mid, 12, 40, CancelKinds.None));

            // Crouching normals
            moves.Add(Normal("2LP", "Crouching Light Punch", Posture.Crouching, 4, 2, 9, +4, -1, 300, InputBits.LP,
                new RectCm(20, 75, 60, 90), HitHeight.Mid, 8, 20, CancelKinds.Chain | CancelKinds.Special, light: true));
            moves.Add(Normal("2LK", "Crouching Light Kick", Posture.Crouching, 5, 2, 10, +3, -1, 200, InputBits.LK,
                new RectCm(20, 85, 0, 30), HitHeight.Low, 8, 20, CancelKinds.Chain | CancelKinds.Special, light: true));
            moves.Add(Normal("2MP", "Crouching Medium Punch", Posture.Crouching, 6, 4, 13, +5, 0, 600, InputBits.MP,
                new RectCm(25, 85, 60, 100), HitHeight.Mid, 10, 25, CancelKinds.Special));
            moves.Add(Normal("2MK", "Crouching Medium Kick", Posture.Crouching, 8, 3, 19, +1, -6, 500, InputBits.MK,
                new RectCm(25, 110, 0, 30), HitHeight.Low, 10, 30, CancelKinds.Special));
            moves.Add(Normal("2HP", "Crouching Heavy Punch", Posture.Crouching, 9, 6, 22, +1, -7, 800, InputBits.HP,
                new RectCm(15, 70, 100, 200), HitHeight.Mid, 12, 35, CancelKinds.None));
            var sweep = Normal("2HK", "Sweep", Posture.Crouching, 9, 3, 23, 30, -12, 900, InputBits.HK,
                new RectCm(25, 120, 0, 25), HitHeight.Low, 12, 30, CancelKinds.None);
            sweep.hits[0].reaction = HitReaction.Knockdown;
            moves.Add(sweep);

            // Jumping normals: stun is set directly (air hits have no fixed advantage); all hit overhead.
            moves.Add(Air("j.LP", "Jumping Light Punch", 4, 4, 10, 300, InputBits.LP, new RectCm(10, 70, 40, 90), 8, 14, 10));
            moves.Add(Air("j.LK", "Jumping Light Kick", 6, 5, 10, 300, InputBits.LK, new RectCm(10, 75, 0, 50), 8, 14, 10));
            moves.Add(Air("j.MP", "Jumping Medium Punch", 8, 4, 12, 700, InputBits.MP, new RectCm(10, 80, 30, 80), 10, 18, 14));
            moves.Add(Air("j.MK", "Jumping Medium Kick", 7, 5, 12, 500, InputBits.MK, new RectCm(10, 85, 0, 50), 10, 18, 14));
            moves.Add(Air("j.HP", "Jumping Heavy Punch", 9, 5, 14, 800, InputBits.HP, new RectCm(10, 85, 0, 60), 12, 22, 18));
            moves.Add(Air("j.HK", "Jumping Heavy Kick", 10, 6, 14, 800, InputBits.HK, new RectCm(10, 90, -20, 40), 12, 22, 18));

            // Throws
            moves.Add(Throw("Throw", "Shoulder Throw", back: false, damage: 1200));
            moves.Add(Throw("BackThrow", "Over-the-Back Throw", back: true, damage: 1200));

            // Ki Blast (236P)
            moves.Add(KiBlast("236LP", "Ki Blast (L)", InputBits.LP, 16, -5, 700, 4.5f));
            moves.Add(KiBlast("236MP", "Ki Blast (M)", InputBits.MP, 14, -7, 700, 5.5f));
            moves.Add(KiBlast("236HP", "Ki Blast (H)", InputBits.HP, 12, -9, 700, 7f));
            var odBlast = KiBlast("236PP", "Ki Blast (OD)", InputBits.Punches, 12, -1, 1000, 6f);
            odBlast.command.buttonCount = 2;
            odBlast.command.driveCost = OverdriveCost;
            odBlast.command.priority = OverdrivePriority;
            ref var odBlastHit = ref odBlast.projectile.hit;
            odBlastHit.reaction = HitReaction.Launch;
            odBlastHit.launchVelXCm = 0.5f;
            odBlastHit.launchVelYCm = 14f;
            odBlastHit.juggleStart = 1;
            odBlastHit.juggleLimit = 3;
            odBlastHit.juggleIncrease = 1;
            moves.Add(odBlast);

            // Rising Fist (623P): rises on its first active frame, finishes recovery after landing.
            moves.Add(RisingFist("623LP", "Rising Fist (L)", InputBits.LP, 5, 10, 11f, 10, -23, 1100,
                new InvulnData { from = 1, to = 14, kinds = Invulnerability.AirAttacks }));
            moves.Add(RisingFist("623MP", "Rising Fist (M)", InputBits.MP, 6, 7, 13f, 12, -32, 1200,
                new InvulnData { from = 1, to = 9, kinds = Invulnerability.AirAttacks }));
            moves.Add(RisingFist("623HP", "Rising Fist (H)", InputBits.HP, 7, 8, 15f, 12, -36, 1400,
                new InvulnData { from = 1, to = 10, kinds = Invulnerability.AirAttacks }));
            var odFist = RisingFist("623PP", "Rising Fist (OD)", InputBits.Punches, 6, 8, 15f, 12, -36, 1600,
                new InvulnData { from = 1, to = 8, kinds = Invulnerability.Strike | Invulnerability.Throw | Invulnerability.Projectile });
            odFist.command.buttonCount = 2;
            odFist.command.driveCost = OverdriveCost;
            odFist.command.priority = OverdriveDpPriority;
            moves.Add(odFist);

            // Cyclone Kick (214K)
            moves.Add(Cyclone("214LK", "Cyclone Kick (L)", InputBits.LK, 12, 6, 20, -15, 900));
            moves.Add(Cyclone("214MK", "Cyclone Kick (M)", InputBits.MK, 14, 6, 20, -13, 1000));
            moves.Add(Cyclone("214HK", "Cyclone Kick (H)", InputBits.HK, 16, 8, 22, -13, 1200));
            var odCyclone = Cyclone("214KK", "Cyclone Kick (OD)", InputBits.Kicks, 13, 6, 18, -14, 1000);
            odCyclone.command.buttonCount = 2;
            odCyclone.command.driveCost = OverdriveCost;
            odCyclone.command.priority = OverdrivePriority;
            ref var odCycloneHit = ref odCyclone.hits[0];
            odCycloneHit.reaction = HitReaction.Launch;
            odCycloneHit.launchVelXCm = 1f;
            odCycloneHit.launchVelYCm = 11f;
            odCycloneHit.juggleStart = 1;
            odCycloneHit.juggleIncrease = 1;
            moves.Add(odCyclone);

            // Spear Kick (236K)
            moves.Add(SpearKick("236LK", "Spear Kick (L)", InputBits.LK, 14, 22, -11, 1100, 5f));
            moves.Add(SpearKick("236MK", "Spear Kick (M)", InputBits.MK, 18, 22, -8, 1200, 6f));
            moves.Add(SpearKick("236HK", "Spear Kick (H)", InputBits.HK, 27, 20, -3, 1300, 6f));
            var odSpear = SpearKick("236KK", "Spear Kick (OD)", InputBits.Kicks, 17, 30, -18, 800, 7f);
            odSpear.command.buttonCount = 2;
            odSpear.command.driveCost = OverdriveCost;
            odSpear.command.priority = OverdrivePriority;
            moves.Add(odSpear);

            return moves;
        }

        static MoveData Create(string id, string displayName, MoveKind kind, Posture posture,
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

        static HitData Hit(int from, int to, RectCm box, int damage, HitHeight height, int hitstop, float pushbackCm) => new HitData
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

        static CommandData Button(InputBits button, Posture posture, int priority) => new CommandData
        {
            buttons = button,
            buttonCount = 1,
            posture = posture,
            priority = priority,
        };

        static CommandData Special(Motion motion, InputBits button, int priority) => new CommandData
        {
            motion = motion,
            buttons = button,
            buttonCount = 1,
            posture = Posture.Standing,
            priority = priority,
        };

        static MoveData Normal(string id, string displayName, Posture posture, int startup, int active, int recovery,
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

        static MoveData Air(string id, string displayName, int startup, int active, int recovery, int damage,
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

        static MoveData Throw(string id, string displayName, bool back, int damage)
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

        static MoveData KiBlast(string id, string displayName, InputBits buttons, int startup, int onBlock, int damage, float speedCm)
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

        static MoveData RisingFist(string id, string displayName, InputBits buttons, int startup, int active,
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

        static MoveData Cyclone(string id, string displayName, InputBits buttons, int startup, int active, int recovery,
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

        static MoveData SpearKick(string id, string displayName, InputBits buttons, int startup, int recovery,
            int onBlock, int damage, float lungeCm)
        {
            var m = Create(id, displayName, MoveKind.Special, Posture.Standing, startup, 3, recovery, 0, onBlock);
            var hit = Hit(startup, startup + 2, new RectCm(20, 110, 90, 150), damage, HitHeight.Mid, 12, 45);
            hit.reaction = HitReaction.Knockdown;
            hit.hitstun = 1;
            m.hits = new[] { hit };
            m.motion = new[] { new MotionKeyData { from = startup / 2, to = startup, velXCm = lungeCm } };
            m.command = Special(Motion.QuarterCircleForward, buttons, SpecialPriority);
            return m;
        }
    }
}
