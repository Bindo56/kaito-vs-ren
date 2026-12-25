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

    /// <summary>What the CPU knows about whose turn it is after a hit or a block.</summary>
    public enum EdgeSense : byte
    {
        None,   // does not think about it
        Sign,   // knows who is ahead
        Exact,  // knows by how many frames
    }

    /// <summary>
    /// One CPU level: how fast it sees, how well its hands work, and what it understands. Which tactics it has at all
    /// is in <see cref="Tactics"/>. Percentages are 0 to 100. The ladder and style tests check the result over
    /// many CPU-vs-CPU matches.
    /// </summary>
    public struct DifficultyProfile
    {
        public int Level;

        // Eyes
        /// <summary>The CPU sees the opponent as they were this many frames ago.</summary>
        public int ReactionFrames;
        /// <summary>Up to this many frames more before it answers something it saw.</summary>
        public int ReactionSpread;

        // Defence
        /// <summary>Chance of guarding when attacked, and again of guarding at the right height.</summary>
        public int BlockPercent;
        /// <summary>Chance of answering a jump with something better than a block.</summary>
        public int AntiAirPercent;
        /// <summary>Chance of using an opening: an unsafe move it blocked, or a miss it saw.</summary>
        public int PunishPercent;
        public int TechPercent;
        /// <summary>Chance of answering a Drive Impact with something that beats it.</summary>
        public int ImpactPercent;

        // Hands
        public ComboTier Combos;
        /// <summary>Chance per link of pressing late (usually drops the combo).</summary>
        public int DropPercent;
        /// <summary>Chance per motion of losing its last direction.</summary>
        public int FumblePercent;
        /// <summary>Chance of stopping a combo that was blocked instead of pressing on.</summary>
        public int ConfirmPercent;

        // Head
        /// <summary>Usual length, in frames, of a walk or a wait before the next idea.</summary>
        public int ThinkInterval;
        public EdgeSense Edge;
        public bool Overdrive, Parry, Super, BigSuper;
        /// <summary>Saves three bars for the Critical Art once its health gets low.</summary>
        public bool SavesForCriticalArt;
        /// <summary>Notices what the opponent keeps doing and leans against it.</summary>
        public bool ReadsHabits;

        public const int MinLevel = 1, MaxLevel = 8;

        public static DifficultyProfile ForLevel(int level)
        {
            if (level < MinLevel) level = MinLevel;
            if (level > MaxLevel) level = MaxLevel;
            var p = new DifficultyProfile { Level = level };
            switch (level)
            {
                case 1: p.See(40, 14); p.Defend(15, 5, 0, 0, 0);     p.Execute(ComboTier.Single, 0, 25, 20); p.ThinkInterval = 44; break;
                case 2: p.See(34, 12); p.Defend(25, 15, 10, 5, 5);   p.Execute(ComboTier.Chain, 30, 20, 30); p.ThinkInterval = 36; break;
                case 3: p.See(28, 10); p.Defend(40, 30, 25, 15, 15); p.Execute(ComboTier.Short, 25, 14, 45); p.ThinkInterval = 30; break;
                case 4: p.See(24, 8);  p.Defend(55, 45, 40, 25, 30); p.Execute(ComboTier.BnB, 18, 10, 60); p.ThinkInterval = 25; break;
                case 5: p.See(20, 7);  p.Defend(65, 60, 55, 35, 45); p.Execute(ComboTier.Super, 12, 7, 72); p.ThinkInterval = 21; break;
                case 6: p.See(17, 5);  p.Defend(75, 70, 70, 45, 60); p.Execute(ComboTier.DriveRush, 7, 4, 84); p.ThinkInterval = 18; break;
                case 7: p.See(14, 5);  p.Defend(84, 80, 80, 55, 75); p.Execute(ComboTier.Full, 9, 6, 90); p.ThinkInterval = 16; break;
                default: p.See(12, 2); p.Defend(94, 92, 92, 66, 90); p.Execute(ComboTier.Best, 2, 1, 96); p.ThinkInterval = 14; break;
            }
            p.Edge = level <= 2 ? EdgeSense.None : level <= 5 ? EdgeSense.Sign : EdgeSense.Exact;
            p.Overdrive = level >= 4;
            p.Parry = level >= 5;
            p.Super = level >= 5;
            p.BigSuper = level >= 6;
            p.SavesForCriticalArt = level >= 8;
            p.ReadsHabits = level >= 7;
            return p;
        }

        void See(int reaction, int spread)
        {
            ReactionFrames = reaction;
            ReactionSpread = spread;
        }

        void Defend(int block, int antiAir, int punish, int tech, int impact)
        {
            BlockPercent = block;
            AntiAirPercent = antiAir;
            PunishPercent = punish;
            TechPercent = tech;
            ImpactPercent = impact;
        }

        void Execute(ComboTier combos, int drop, int fumble, int confirm)
        {
            Combos = combos;
            DropPercent = drop;
            FumblePercent = fumble;
            ConfirmPercent = confirm;
        }
    }
}
