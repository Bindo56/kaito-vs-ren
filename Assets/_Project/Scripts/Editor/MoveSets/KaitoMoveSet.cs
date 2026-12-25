using System.Collections.Generic;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Sim;
using UnityEngine;
using Motion = ConceptHaus.Fighting.Sim.Motion;
using static ConceptHaus.Fighting.Editor.MoveSets.MoveBuilder;

namespace ConceptHaus.Fighting.Editor.MoveSets
{
    /// <summary>
    /// Kaito's starting move list (Docs: MoveReference, Fighter A). Frame data follows the reference;
    /// boxes are placeholders sized for the capsule stand-ins and get re-fitted when animations land.
    /// Builds in-memory MoveData; <see cref="MoveSetGenerator"/> saves them as assets.
    /// </summary>
    public static class KaitoMoveSet
    {

        public static List<MoveData> Build()
        {
            var moves = new List<MoveData>();

            // Standing normals
            moves.Add(Normal("5LP", "Standing Light Punch", Posture.Standing, 4, 3, 10, +4, -1, 300, InputBits.LP,
                new RectCm(20, 75, 120, 150), HitHeight.Mid, 8, 20, CancelKinds.Chain | CancelKinds.Special, light: true));
            moves.Add(Normal("5LK", "Standing Light Kick", Posture.Standing, 5, 3, 14, +2, -4, 300, InputBits.LK,
                new RectCm(20, 85, 40, 80), HitHeight.Mid, 8, 20, CancelKinds.Special));
            moves.Add(Normal("5MP", "Standing Medium Punch", Posture.Standing, 6, 4, 16, +7, -1, 600, InputBits.MP,
                new RectCm(25, 90, 110, 136), HitHeight.Mid, 11, 25, CancelKinds.Special));
            moves.Add(Normal("5MK", "Standing Medium Kick", Posture.Standing, 11, 3, 25, +4, -4, 700, InputBits.MK,
                new RectCm(25, 110, 40, 90), HitHeight.Mid, 11, 30, CancelKinds.None));
            moves.Add(Normal("5HP", "Standing Heavy Punch", Posture.Standing, 12, 5, 24, +4, -2, 800, InputBits.HP,
                new RectCm(25, 95, 130, 162), HitHeight.Mid, 14, 35, CancelKinds.Special));
            moves.Add(Normal("5HK", "Standing Heavy Kick", Posture.Standing, 14, 4, 28, +9, +1, 900, InputBits.HK,
                new RectCm(30, 110, 88, 124), HitHeight.Mid, 14, 40, CancelKinds.None));

            // Crouching normals
            moves.Add(Normal("2LP", "Crouching Light Punch", Posture.Crouching, 4, 2, 12, +4, -1, 300, InputBits.LP,
                new RectCm(20, 75, 60, 90), HitHeight.Mid, 8, 20, CancelKinds.Chain | CancelKinds.Special, light: true));
            moves.Add(Normal("2LK", "Crouching Light Kick", Posture.Crouching, 5, 2, 13, +3, -1, 200, InputBits.LK,
                new RectCm(20, 85, 0, 30), HitHeight.Low, 8, 20, CancelKinds.Chain | CancelKinds.Special, light: true));
            moves.Add(Normal("2MP", "Crouching Medium Punch", Posture.Crouching, 6, 4, 18, +5, 0, 600, InputBits.MP,
                new RectCm(25, 85, 60, 100), HitHeight.Mid, 11, 25, CancelKinds.Special));
            moves.Add(Normal("2MK", "Crouching Medium Kick", Posture.Crouching, 10, 3, 24, +1, -6, 500, InputBits.MK,
                new RectCm(25, 110, 0, 30), HitHeight.Low, 11, 30, CancelKinds.Special));
            moves.Add(Normal("2HP", "Crouching Heavy Punch", Posture.Crouching, 11, 6, 25, +1, -7, 800, InputBits.HP,
                new RectCm(15, 66, 100, 200), HitHeight.Mid, 14, 35, CancelKinds.None));
            var sweep = Normal("2HK", "Sweep", Posture.Crouching, 12, 3, 26, 30, -12, 900, InputBits.HK,
                new RectCm(25, 120, 0, 25), HitHeight.Low, 14, 30, CancelKinds.None);
            sweep.hits[0].reaction = HitReaction.Knockdown;
            moves.Add(sweep);

            // Jumping normals: stun is set directly (air hits have no fixed advantage); all hit overhead.
            moves.Add(Air("j.LP", "Jumping Light Punch", 4, 4, 10, 300, InputBits.LP, new RectCm(10, 70, 56, 90), 8, 14, 10));
            moves.Add(Air("j.LK", "Jumping Light Kick", 6, 5, 10, 300, InputBits.LK, new RectCm(10, 75, 12, 50), 8, 14, 10));
            moves.Add(Air("j.MP", "Jumping Medium Punch", 8, 4, 12, 700, InputBits.MP, new RectCm(10, 80, 50, 80), 11, 18, 14));
            moves.Add(Air("j.MK", "Jumping Medium Kick", 7, 5, 12, 500, InputBits.MK, new RectCm(10, 85, 15, 50), 11, 18, 14));
            moves.Add(Air("j.HP", "Jumping Heavy Punch", 9, 5, 14, 800, InputBits.HP, new RectCm(10, 85, 32, 60), 14, 22, 18));
            moves.Add(Air("j.HK", "Jumping Heavy Kick", 10, 6, 14, 800, InputBits.HK, new RectCm(10, 90, 18, 50), 14, 22, 18));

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
            moves.Add(Cyclone("214LK", "Cyclone Kick (L)", InputBits.LK, 12, 6, 30, -15, 900));
            moves.Add(Cyclone("214MK", "Cyclone Kick (M)", InputBits.MK, 14, 6, 30, -13, 1000));
            moves.Add(Cyclone("214HK", "Cyclone Kick (H)", InputBits.HK, 16, 8, 32, -13, 1200));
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
            moves.Add(Lunge("236LK", "Spear Kick (L)", InputBits.LK, 14, 28, -11, 1100, 5f));
            moves.Add(Lunge("236MK", "Spear Kick (M)", InputBits.MK, 18, 28, -8, 1200, 6f));
            moves.Add(Lunge("236HK", "Spear Kick (H)", InputBits.HK, 27, 26, -3, 1300, 6f));
            var odSpear = Lunge("236KK", "Spear Kick (OD)", InputBits.Kicks, 17, 30, -18, 800, 7f);
            odSpear.command.buttonCount = 2;
            odSpear.command.driveCost = OverdriveCost;
            odSpear.command.priority = OverdrivePriority;
            moves.Add(odSpear);

            // Drive Impact and supers
            moves.Add(DriveImpact());
            moves.Add(SuperProjectile("SA1", "Great Ki Blast", Motion.DoubleQuarterForward, InputBits.Punches, 7, -10, 2000, 5, 30, 8));
            moves.Add(SuperRise("SA3", "Heavenly Rising Fist", Motion.DoubleQuarterForward, InputBits.Kicks, 5, 4000, 50, 16, 3, false));
            moves.Add(SuperRise("CA", "Heavenly Rising Fist (Critical Art)", Motion.DoubleQuarterForward, InputBits.Kicks, 5, 4500, 50, 16, 3, true));

            return moves;
        }
    }
}
