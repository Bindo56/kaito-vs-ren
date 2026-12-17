namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Drive and Super gauges. Drive refills on its own after a short delay, rises when hitting, falls when
    /// blocking, and on reaching zero puts the fighter in Burnout until it is completely full again.
    /// Super only rises, from dealing and taking damage, and carries over between rounds.
    /// </summary>
    public static class Gauges
    {
        /// <summary>Whether a Drive action costing <paramref name="cost"/> can be used now.</summary>
        public static bool CanSpendDrive(in FighterState f, int cost) => !f.Burnout && f.Drive >= cost;

        public static bool HasSuper(in FighterState f, int bars, in RulesConfig c) => f.Super >= bars * c.SuperBar;

        /// <summary>Spends Drive (or loses it to blocking and drain). Reaching zero starts Burnout.</summary>
        public static void LoseDrive(ref FighterState f, int amount, int player, int frame, in RulesConfig c, SimEvents events)
        {
            if (amount <= 0 || f.Burnout) return;
            f.Drive -= amount;
            f.DriveDelay = (short)c.DriveRegenDelay;
            if (f.Drive > 0) return;
            f.Drive = 0;
            f.Flags |= FighterFlags.Burnout;
            events.Add(SimEventType.Burnout, player, frame);
        }

        /// <summary>Drive gained from hitting and parrying. Burnout refills at its own rate only.</summary>
        public static void GainDrive(ref FighterState f, int amount, in RulesConfig c)
        {
            if (amount <= 0 || f.Burnout) return;
            f.Drive = Units.Min(c.DriveMax, f.Drive + amount);
        }

        /// <summary>Once per unfrozen frame: passive refill, and the end of Burnout.</summary>
        public static void Regen(ref FighterState f, int player, int frame, in RulesConfig c, SimEvents events)
        {
            if (f.DriveDelay > 0)
            {
                f.DriveDelay--;
                return;
            }
            // No refill while spending it: holding a parry or running.
            var a = f.ActionId;
            if (a == ActionId.Parry || a == ActionId.DriveRush) return;

            if (f.Burnout)
            {
                f.Drive = Units.Min(c.DriveMax, f.Drive + c.BurnoutRegenPerFrame);
                if (f.Drive == c.DriveMax)
                {
                    f.Flags &= ~FighterFlags.Burnout;
                    events.Add(SimEventType.BurnoutEnd, player, frame);
                }
                return;
            }
            f.Drive = Units.Min(c.DriveMax, f.Drive + c.DriveRegenPerFrame);
        }

        public static void GainSuper(ref FighterState f, int amount, in RulesConfig c)
        {
            if (amount <= 0) return;
            f.Super = Units.Min(c.SuperBar * c.SuperBars, f.Super + amount);
        }

        public static void SpendSuper(ref FighterState f, int bars, in RulesConfig c)
        {
            f.Super = Units.Max(0, f.Super - bars * c.SuperBar);
        }
    }
}
