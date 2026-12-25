namespace ConceptHaus.Fighting.AI
{
    /// <summary>What is going on, as the CPU sees it. Each situation has its own deck of cards.</summary>
    public enum Situation : byte
    {
        Far,        // out of reach of everything but projectiles
        Mid,        // the tips of the long normals
        Close,      // throw range, nobody clearly ahead
        Ahead,      // our turn: they blocked something safe, or we recover first
        Behind,     // their turn
        Oki,        // they are on the floor
        WakeUp,     // we are on the floor
        Jumped,     // they jump at us
        Shot,       // a projectile is coming
        Impact,     // a Drive Impact is coming
    }

    /// <summary>One idea the CPU can play in a situation.</summary>
    public enum Card : byte
    {
        None,
        WalkIn, WalkBack, Wait, Guard, DashIn, DashBack,
        JumpIn, JumpUp, JumpBack,
        Fireball, OverdriveFireball,
        Poke, Sweep, Lunge, Pressure,
        Throw, DashThrow, Shimmy,
        DriveImpact, Parry, DriveRush,
        AntiAir, AntiAirNormal,
        Reversal, SuperReversal, Super,
        Meaty, MeatyThrow, Bait,
    }

    /// <summary>A card in a deck: the level that first knows it, and its weight at that level and at level 8.</summary>
    public readonly struct DeckEntry
    {
        public readonly Card Card;
        public readonly byte Level, First, Last;

        public DeckEntry(Card card, int level, int first, int last)
        {
            Card = card;
            Level = (byte)level;
            First = (byte)first;
            Last = (byte)last;
        }

        public int WeightAt(int level) =>
            level < Level ? 0 : Level >= DifficultyProfile.MaxLevel ? Last
            : First + (Last - First) * (level - Level) / (DifficultyProfile.MaxLevel - Level);
    }

    /// <summary>
    /// The decks. Low levels know few cards and mostly walk; every level adds ideas and shifts the weights. The
    /// numbers are relative inside one deck; <see cref="CpuBrain"/> multiplies them by what the moment calls for.
    /// </summary>
    public static class Tactics
    {
        static readonly DeckEntry[][] Decks = Build();

        public static DeckEntry[] For(Situation s) => Decks[(int)s];

        static DeckEntry C(Card card, int level, int first, int last) => new DeckEntry(card, level, first, last);

        static DeckEntry[][] Build()
        {
            var d = new DeckEntry[(int)Situation.Impact + 1][];
            d[(int)Situation.Far] = new[]
            {
                C(Card.WalkIn, 1, 60, 30), C(Card.Wait, 1, 40, 8), C(Card.Guard, 1, 8, 12), C(Card.WalkBack, 1, 12, 6),
                C(Card.JumpIn, 2, 10, 6), C(Card.DashIn, 2, 8, 16), C(Card.Fireball, 3, 20, 34),
                C(Card.Lunge, 3, 10, 3), C(Card.OverdriveFireball, 5, 3, 6), C(Card.DriveRush, 6, 12, 18),
            };
            d[(int)Situation.Mid] = new[]
            {
                C(Card.WalkIn, 1, 34, 18), C(Card.Wait, 1, 40, 4), C(Card.WalkBack, 1, 16, 22), C(Card.Guard, 1, 10, 24),
                C(Card.Poke, 1, 22, 30), C(Card.JumpIn, 2, 12, 7), C(Card.Sweep, 2, 8, 4), C(Card.Fireball, 3, 10, 10),
                C(Card.Lunge, 3, 12, 4), C(Card.DriveImpact, 4, 5, 6), C(Card.DashThrow, 4, 5, 9),
                C(Card.Parry, 5, 3, 4), C(Card.DriveRush, 6, 8, 12), C(Card.JumpBack, 3, 4, 3),
            };
            d[(int)Situation.Close] = new[]
            {
                C(Card.Poke, 1, 24, 6), C(Card.Wait, 1, 40, 2), C(Card.WalkBack, 1, 22, 14), C(Card.Guard, 1, 14, 34),
                C(Card.Throw, 2, 10, 18), C(Card.Pressure, 2, 14, 28), C(Card.JumpBack, 2, 6, 4), C(Card.DashBack, 4, 6, 8),
                C(Card.DriveImpact, 4, 3, 3), C(Card.Parry, 5, 3, 5), C(Card.Reversal, 5, 2, 2),
            };
            d[(int)Situation.Ahead] = new[]
            {
                C(Card.Pressure, 1, 20, 38), C(Card.Wait, 1, 40, 2), C(Card.Guard, 1, 8, 8), C(Card.WalkIn, 1, 14, 8),
                C(Card.Throw, 2, 12, 26), C(Card.Poke, 2, 16, 12), C(Card.WalkBack, 2, 12, 4),
                C(Card.Shimmy, 5, 8, 18), C(Card.DriveImpact, 4, 4, 4), C(Card.DashThrow, 5, 4, 8),
            };
            d[(int)Situation.Behind] = new[]
            {
                C(Card.Guard, 1, 20, 62), C(Card.Pressure, 1, 24, 5), C(Card.Wait, 1, 24, 0), C(Card.JumpBack, 2, 10, 4),
                C(Card.WalkBack, 1, 14, 6), C(Card.DashBack, 3, 6, 8), C(Card.Throw, 2, 8, 5), C(Card.Parry, 5, 6, 8),
                C(Card.Reversal, 4, 5, 5), C(Card.DriveImpact, 5, 3, 4), C(Card.SuperReversal, 7, 2, 3),
            };
            d[(int)Situation.Oki] = new[]
            {
                C(Card.Wait, 1, 50, 2), C(Card.WalkBack, 1, 26, 6), C(Card.WalkIn, 1, 20, 0), C(Card.JumpIn, 2, 14, 3),
                C(Card.Meaty, 3, 20, 38), C(Card.MeatyThrow, 3, 10, 26), C(Card.Bait, 5, 10, 16), C(Card.Fireball, 3, 12, 6),
            };
            d[(int)Situation.WakeUp] = new[]
            {
                C(Card.Guard, 1, 20, 62), C(Card.Wait, 1, 40, 0), C(Card.Pressure, 1, 26, 5), C(Card.JumpBack, 2, 14, 5),
                C(Card.Throw, 2, 6, 6), C(Card.Reversal, 4, 10, 10), C(Card.Parry, 5, 8, 8), C(Card.DashBack, 4, 5, 6),
                C(Card.SuperReversal, 6, 3, 6),
            };
            d[(int)Situation.Jumped] = new[]
            {
                C(Card.AntiAirNormal, 1, 20, 26), C(Card.AntiAir, 3, 20, 62), C(Card.WalkBack, 1, 30, 4),
                C(Card.JumpBack, 2, 10, 2), C(Card.Parry, 5, 8, 8),
            };
            d[(int)Situation.Shot] = new[]
            {
                C(Card.Guard, 1, 40, 36), C(Card.JumpIn, 2, 20, 24), C(Card.JumpUp, 2, 16, 8), C(Card.Fireball, 4, 10, 12),
                C(Card.Parry, 5, 14, 30), C(Card.DriveImpact, 7, 3, 4),
                C(Card.Super, 5, 10, 16),
            };
            d[(int)Situation.Impact] = new[]
            {
                C(Card.DriveImpact, 3, 20, 60), C(Card.JumpBack, 2, 20, 10), C(Card.JumpUp, 2, 14, 10), C(Card.Guard, 1, 40, 12),
                C(Card.SuperReversal, 6, 5, 12),
            };
            return d;
        }
    }
}
