namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Everything about one fighter that affects the future. A plain value type with no references,
    /// so saving a frame for rollback is a copy.
    /// </summary>
    public struct FighterState
    {
        // Position and velocity in sim units (1 cm = 1,000). Y = 0 is the floor.
        public int X, Y, VelX, VelY;

        /// <summary>+1 faces right, -1 faces left.</summary>
        public sbyte Facing;

        /// <summary>Current action: an <see cref="ActionId"/> or a row in the character's move table.</summary>
        public short Action;

        /// <summary>1-based frame inside the current action.</summary>
        public short ActionFrame;

        /// <summary>Jump direction chosen during pre-jump: -1 back, 0 neutral, +1 forward.</summary>
        public sbyte JumpDir;

        public FighterFlags Flags;

        /// <summary>Hitstun or blockstun frames left (combat core).</summary>
        public short Stun;

        /// <summary>Hitstop freeze frames left (combat core).</summary>
        public byte Hitstop;

        public int Health;

        public InputHistory Input;
        public Command Buffered;
        public byte BufferAge;

        public ActionId ActionId => (ActionId)Action;
        public bool Airborne => (Flags & FighterFlags.Airborne) != 0;

        /// <summary>Starts an action on this frame.</summary>
        public void Start(ActionId action)
        {
            Action = (short)action;
            ActionFrame = 1;
        }

        /// <summary>Enters a looping action, or keeps counting if already in it.</summary>
        public void Continue(ActionId action)
        {
            if (Action != (short)action) Start(action);
        }

        public static FighterState Create(int x, int facing, in RulesConfig rules)
        {
            return new FighterState
            {
                X = x,
                Facing = (sbyte)(facing < 0 ? -1 : 1),
                Action = (short)ActionId.Stand,
                ActionFrame = 1,
                Health = rules.MaxHealth,
            };
        }

        internal void Hash(ref StateHasher h)
        {
            h.Add(X); h.Add(Y); h.Add(VelX); h.Add(VelY);
            h.Add(Facing); h.Add(Action); h.Add(ActionFrame); h.Add(JumpDir);
            h.Add((ushort)Flags); h.Add(Stun); h.Add(Hitstop); h.Add(Health);
            h.Add((byte)Buffered); h.Add(BufferAge);
            Input.Hash(ref h);
        }
    }
}
