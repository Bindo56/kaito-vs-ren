using System.Collections.Generic;
using ConceptHaus.Fighting.Data;
using ConceptHaus.Fighting.Sim;
using Motion = ConceptHaus.Fighting.Sim.Motion;
using static ConceptHaus.Fighting.Editor.MoveSets.MoveBuilder;

namespace ConceptHaus.Fighting.Editor.MoveSets
{
    /// <summary>
    /// Ren's starting move list (Docs: MoveReference, Fighter B). Rushdown: faster normals, a quick light
    /// Cyclone Kick that launches for juggles, and Thunder Step as a forward-moving pressure tool.
    /// Thunder Step follow-ups and Quick Run need new mechanics and come with the full move sets.
    /// Boxes are placeholders sized for the capsule stand-ins.
    /// </summary>
    public static class RenMoveSet
    {
        public static List<MoveData> Build()
        {
            var moves = new List<MoveData>();

            // Standing normals
            moves.Add(Normal("5LP", "Standing Light Punch", Posture.Standing, 4, 3, 10, +4, -1, 300, InputBits.LP,
                new RectCm(20, 75, 120, 150), HitHeight.Mid, 8, 20, CancelKinds.Chain | CancelKinds.Special, light: true));
            moves.Add(Normal("5LK", "Standing Light Kick", Posture.Standing, 5, 2, 15, 0, -2, 300, InputBits.LK,
                new RectCm(20, 85, 40, 80), HitHeight.Mid, 8, 20, CancelKinds.Special));
            moves.Add(Normal("5MP", "Standing Medium Punch", Posture.Standing, 6, 4, 18, +4, -2, 600, InputBits.MP,
                new RectCm(25, 90, 110, 136), HitHeight.Mid, 11, 25, CancelKinds.Special));
            moves.Add(Normal("5MK", "Standing Medium Kick", Posture.Standing, 10, 3, 27, +3, -5, 600, InputBits.MK,
                new RectCm(25, 110, 50, 100), HitHeight.Mid, 11, 30, CancelKinds.None));
            moves.Add(Normal("5HP", "Standing Heavy Punch", Posture.Standing, 12, 5, 23, +3, -2, 800, InputBits.HP,
                new RectCm(25, 95, 130, 162), HitHeight.Mid, 14, 35, CancelKinds.Special));
            moves.Add(Normal("5HK", "Standing Heavy Kick", Posture.Standing, 14, 2, 31, +1, -5, 800, InputBits.HK,
                new RectCm(30, 110, 88, 124), HitHeight.Mid, 14, 40, CancelKinds.None));

            // Crouching normals
            moves.Add(Normal("2LP", "Crouching Light Punch", Posture.Crouching, 4, 2, 12, +5, -1, 300, InputBits.LP,
                new RectCm(20, 75, 60, 90), HitHeight.Mid, 8, 20, CancelKinds.Chain | CancelKinds.Special, light: true));
            moves.Add(Normal("2LK", "Crouching Light Kick", Posture.Crouching, 5, 3, 13, +1, -3, 200, InputBits.LK,
                new RectCm(20, 85, 0, 30), HitHeight.Low, 8, 20, CancelKinds.Chain | CancelKinds.Special, light: true));
            moves.Add(Normal("2MP", "Crouching Medium Punch", Posture.Crouching, 6, 3, 19, +5, 0, 600, InputBits.MP,
                new RectCm(25, 85, 60, 100), HitHeight.Mid, 11, 25, CancelKinds.Special));
            moves.Add(Normal("2MK", "Crouching Medium Kick", Posture.Crouching, 9, 3, 24, -2, -6, 500, InputBits.MK,
                new RectCm(25, 110, 0, 30), HitHeight.Low, 11, 30, CancelKinds.Special));
            moves.Add(Normal("2HP", "Crouching Heavy Punch", Posture.Crouching, 8, 4, 27, +3, -7, 800, InputBits.HP,
                new RectCm(15, 68, 90, 190), HitHeight.Mid, 14, 35, CancelKinds.Special));
            var sweep = Normal("2HK", "Sweep", Posture.Crouching, 11, 3, 27, 30, -10, 900, InputBits.HK,
                new RectCm(25, 120, 0, 25), HitHeight.Low, 14, 30, CancelKinds.None);
            sweep.hits[0].reaction = HitReaction.Knockdown;
            moves.Add(sweep);

            // Jumping normals (overhead; stun set directly)
            moves.Add(Air("j.LP", "Jumping Light Punch", 5, 4, 10, 300, InputBits.LP, new RectCm(10, 70, 56, 90), 8, 14, 10));
            moves.Add(Air("j.LK", "Jumping Light Kick", 6, 5, 10, 300, InputBits.LK, new RectCm(10, 75, 12, 50), 8, 14, 10));
            moves.Add(Air("j.MP", "Jumping Medium Punch", 6, 4, 12, 700, InputBits.MP, new RectCm(10, 80, 50, 80), 11, 18, 14));
            moves.Add(Air("j.MK", "Jumping Medium Kick", 7, 5, 12, 500, InputBits.MK, new RectCm(10, 85, 15, 50), 11, 18, 14));
            moves.Add(Air("j.HP", "Jumping Heavy Punch", 9, 5, 14, 800, InputBits.HP, new RectCm(10, 85, 32, 60), 14, 22, 18));
            moves.Add(Air("j.HK", "Jumping Heavy Kick", 10, 6, 14, 800, InputBits.HK, new RectCm(10, 90, 18, 50), 14, 22, 18));

            // Throws
            moves.Add(Throw("Throw", "Knee Bash", back: false, damage: 1200));
            moves.Add(Throw("BackThrow", "Hell Wheel", back: true, damage: 1200));

            // Flame Ki Blast (236P)
            moves.Add(KiBlast("236LP", "Flame Ki Blast (L)", InputBits.LP, 16, -7, 600, 4.5f));
            moves.Add(KiBlast("236MP", "Flame Ki Blast (M)", InputBits.MP, 14, -9, 600, 5.5f));
            moves.Add(KiBlast("236HP", "Flame Ki Blast (H)", InputBits.HP, 12, -11, 600, 7f));
            moves.Add(Launcher(Overdrive(KiBlast("236PP", "Flame Ki Blast (OD)", InputBits.Punches, 12, -2, 800, 6f)),
                0.5f, 12f, juggleStart: 1, juggleLimit: 3));

            // Flame Rising Fist (623P)
            moves.Add(RisingFist("623LP", "Flame Rising Fist (L)", InputBits.LP, 5, 10, 11f, 10, -23, 1100,
                new InvulnData { from = 1, to = 14, kinds = Invulnerability.AirAttacks }));
            moves.Add(RisingFist("623MP", "Flame Rising Fist (M)", InputBits.MP, 6, 8, 13f, 12, -28, 1300,
                new InvulnData { from = 1, to = 9, kinds = Invulnerability.AirAttacks }));
            moves.Add(RisingFist("623HP", "Flame Rising Fist (H)", InputBits.HP, 7, 8, 15f, 12, -36, 1400,
                new InvulnData { from = 1, to = 10, kinds = Invulnerability.AirAttacks }));
            moves.Add(Overdrive(RisingFist("623PP", "Flame Rising Fist (OD)", InputBits.Punches, 6, 8, 15f, 12, -36, 1600,
                new InvulnData { from = 1, to = 10, kinds = Invulnerability.Strike | Invulnerability.Throw | Invulnerability.Projectile }),
                OverdriveDpPriority));

            // Cyclone Kick (214K): the light version is a fast launcher for Rising Fist juggles.
            moves.Add(Launcher(Cyclone("214LK", "Cyclone Kick (L)", InputBits.LK, 4, 6, 18, -14, 700), 1f, 11f, juggleStart: 1));
            moves.Add(Cyclone("214MK", "Cyclone Kick (M)", InputBits.MK, 14, 6, 30, -12, 900));
            moves.Add(Cyclone("214HK", "Cyclone Kick (H)", InputBits.HK, 16, 8, 32, -12, 1000));
            moves.Add(Launcher(Overdrive(Cyclone("214KK", "Cyclone Kick (OD)", InputBits.Kicks, 9, 8, 20, -14, 1700)), 1f, 11f, juggleStart: 1));

            // Thunder Step (236K): forward step kick that leaves Ren close; no knockdown.
            moves.Add(Lunge("236LK", "Thunder Step (L)", InputBits.LK, 12, 26, -11, 900, 6f, knockdown: false));
            moves.Add(Lunge("236MK", "Thunder Step (M)", InputBits.MK, 16, 24, -7, 1000, 6f, knockdown: false));
            moves.Add(Lunge("236HK", "Thunder Step (H)", InputBits.HK, 25, 22, -2, 1100, 6f, knockdown: false));
            moves.Add(Overdrive(Lunge("236KK", "Thunder Step (OD)", InputBits.Kicks, 13, 20, -7, 1000, 7f, knockdown: false)));

            // Drive Impact and supers
            moves.Add(DriveImpact());
            moves.Add(SuperRush("SA1", "Blazing Heel", Motion.DoubleQuarterBack, InputBits.Kicks, 7, 2000, 30, 9, 1, false));
            moves.Add(SuperRise("SA3", "Inferno Dragon", Motion.DoubleQuarterForward, InputBits.Punches, 7, 4000, 50, 18, 3, false));
            moves.Add(SuperRise("CA", "Inferno Dragon (Critical Art)", Motion.DoubleQuarterForward, InputBits.Punches, 7, 4500, 50, 18, 3, true));

            return moves;
        }
    }
}
