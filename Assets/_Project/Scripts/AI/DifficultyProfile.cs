namespace ConceptHaus.Fighting.AI
{
    /// <summary>How long a combo the CPU may go for (TECH_DESIGN section 10, "Combos" column).</summary>
    public enum ComboTier : byte
    {
        Single = 0,     // one hit
        Chain = 1,      // two hits
        Short = 2,      // short bread-and-butter
        BnB = 3,        // bread-and-butter, Overdrive allowed
        Super = 4,      // ends in a super
        DriveRush = 5,  // Drive Rush routes
        Full = 6,
        Best = 7,
    }

    /// <summary>
    /// One CPU level. Percentages are 0 to 100. Start values from TECH_DESIGN section 10; the headless
    /// CPU-vs-CPU ladder test checks that win rates rise with level.
    /// </summary>
    public struct DifficultyProfile
    {
        public int Level;
        /// <summary>The CPU sees the opponent as they were this many frames ago.</summary>
        public int ReactionFrames;
        public int BlockPercent;
        public int AntiAirPercent;
        public int PunishPercent;
        public int TechPercent;
        public int WakeupReversalPercent;
        public ComboTier Combos;
        /// <summary>Chance per link of pressing late (usually drops the combo).</summary>
        public int DropPercent;
        /// <summary>Frames between neutral decisions.</summary>
        public int ThinkInterval;
        /// <summary>Random spread added to each option's score; high = erratic.</summary>
        public int Noise;
        /// <summary>Chance per neutral decision of standing still and guarding instead of acting.</summary>
        public int GuardPercent;
        public int DriveImpactPercent;
        public bool Overdrive, Parry, Super, CriticalArt;

        public const int MinLevel = 1, MaxLevel = 8;

        public static DifficultyProfile ForLevel(int level)
        {
            if (level < MinLevel) level = MinLevel;
            if (level > MaxLevel) level = MaxLevel;
            switch (level)
            {
                case 1: return Make(1, 40, 15, 5, 0, 0, 0, ComboTier.Single, 0, 40, 60, 10, 0);
                case 2: return Make(2, 34, 25, 15, 10, 5, 0, ComboTier.Chain, 30, 34, 50, 15, 0);
                case 3: return Make(3, 28, 40, 30, 25, 15, 5, ComboTier.Short, 25, 28, 40, 20, 3);
                case 4: return Make(4, 24, 55, 45, 40, 25, 10, ComboTier.BnB, 18, 22, 30, 25, 8, od: true);
                case 5: return Make(5, 20, 65, 60, 55, 35, 20, ComboTier.Super, 12, 18, 24, 25, 10, od: true, parry: true, super: true);
                case 6: return Make(6, 17, 75, 70, 70, 45, 30, ComboTier.DriveRush, 8, 14, 18, 25, 12, od: true, parry: true, super: true);
                case 7: return Make(7, 14, 85, 80, 80, 55, 40, ComboTier.Full, 5, 10, 12, 25, 14, od: true, parry: true, super: true);
                default: return Make(8, 12, 92, 90, 90, 65, 50, ComboTier.Best, 2, 8, 8, 25, 16, od: true, parry: true, super: true, ca: true);
            }
        }

        static DifficultyProfile Make(int level, int reaction, int block, int antiAir, int punish, int tech, int reversal,
            ComboTier combos, int drop, int think, int noise, int guard, int di,
            bool od = false, bool parry = false, bool super = false, bool ca = false) => new DifficultyProfile
        {
            Level = level,
            ReactionFrames = reaction,
            BlockPercent = block,
            AntiAirPercent = antiAir,
            PunishPercent = punish,
            TechPercent = tech,
            WakeupReversalPercent = reversal,
            Combos = combos,
            DropPercent = drop,
            ThinkInterval = think,
            Noise = noise,
            GuardPercent = guard,
            DriveImpactPercent = di,
            Overdrive = od,
            Parry = parry,
            Super = super,
            CriticalArt = ca,
        };
    }
}
