namespace ConceptHaus.Fighting.Sim
{
    /// <summary>What a hit counts as when the game decides how long it stops for it.</summary>
    public enum HitStrength : byte
    {
        None, Light, Medium, Heavy, SpecialLight, SpecialMedium, SpecialHeavy, DriveImpact, SuperHit, SuperLast,
    }

    /// <summary>
    /// How long the game stops when something lands. Every length is in the rules ("Hit pause"); a hit with a
    /// hitstop of its own uses that instead. A strike stops both fighters for the same time, so frame advantage does
    /// not depend on it. A ball stops its victim alone, and that time comes out of the victim's stun.
    /// </summary>
    public static class HitPause
    {
        /// <summary>Most frames a ball stops its victim alone when there is no stun to take them out of.</summary>
        public const int BallAlone = 12;
        /// <summary>Stun a victim always has left after the pause of a ball, so that the reaction is seen.</summary>
        public const int StunLeft = 8;

        public static int Clean(in HitDef h, in RulesConfig c)
        {
            if (h.Hitstop > 0) return h.Hitstop;
            switch (h.Strength)
            {
                case HitStrength.Light: return c.PauseLight;
                case HitStrength.Medium: return c.PauseMedium;
                case HitStrength.Heavy: return c.PauseHeavy;
                case HitStrength.SpecialLight: return c.PauseSpecialLight;
                case HitStrength.SpecialMedium: return c.PauseSpecialMedium;
                case HitStrength.SpecialHeavy: return c.PauseSpecialHeavy;
                case HitStrength.DriveImpact: return c.PauseDriveImpact;
                case HitStrength.SuperHit: return c.PauseSuperHit;
                case HitStrength.SuperLast: return c.PauseSuperLast;
                default: return 0;
            }
        }

        /// <summary>A blocked or parried hit.</summary>
        public static int Blocked(in HitDef h, in RulesConfig c)
        {
            int clean = Clean(h, c);
            return h.Hitstop > 0 || clean == 0 ? clean : Units.Max(1, Units.DivRound(clean * c.PauseBlockedPercent, 100));
        }

        /// <summary>
        /// Frames of a ball's pause that its victim stops for alone. The thrower stops for the rest, so that a longer
        /// pause leaves the frame advantage as it is.
        /// </summary>
        public static int AloneFor(int pause, int stun, bool takesStun) =>
            Units.Min(pause, takesStun ? Units.Max(0, stun - StunLeft) : BallAlone);
    }
}
