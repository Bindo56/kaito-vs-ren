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

        /// <summary>Hitstun, blockstun, knockdown or throw frames left.</summary>
        public short Stun;

        /// <summary>Hitstop freeze frames left.</summary>
        public byte Hitstop;

        public int Health;
        public int Drive;
        public int Super;
        /// <summary>Frames before Drive refills again after being spent.</summary>
        public short DriveDelay;
        /// <summary>Armor hits already absorbed by the current move.</summary>
        public byte ArmorUsed;
        /// <summary>First Drive Rush frame that can be cancelled into an attack.</summary>
        public byte DriveRushAct;

        // Current move bookkeeping
        public MoveFlags Move;
        /// <summary>Bit per hit of the current move that already connected.</summary>
        public byte HitsLanded;

        // Being comboed (victim side)
        public byte ComboHits;
        public byte Juggle;
        public byte ComboScaling;
        /// <summary>Multiplier scaling collected this combo (Drive Rush), as a percentage; 0 means none.</summary>
        public byte ComboMultiplier;
        public int ComboDamage;
        /// <summary>A special has slowed the fight in this combo already.</summary>
        public bool ComboSlowed;

        /// <summary>Remaining pushback distance and its direction (away from the attacker).</summary>
        public int Pushback;
        public sbyte PushDir;

        /// <summary>Where the last hit landed and whether it was heavy: which reaction the victim plays.</summary>
        public HitZone HitZone;
        public bool HitHeavy;

        /// <summary>
        /// Row + 1 of the air attack this fighter is coming down from, until it does anything but fall, land, stand and
        /// crouch; 0 for none. A punch is landed on one knee, see <see cref="RulesConfig.KneelLandingFrames"/>.
        /// <see cref="Recovered"/> after being hit out of the air without being knocked down.
        /// </summary>
        public short AirMove;
        public const short Recovered = -1;

        /// <summary>Frames since it touched down out of <see cref="AirMove"/>, 1 on the first; 0 in the air and without one.</summary>
        public short LandAge;

        /// <summary>For drawing only: distance to the opponent on the frame it touched down. Never read by the sim and not hashed.</summary>
        public int LandGap;

        /// <summary>Damage dealt when a throw finishes.</summary>
        public int PendingDamage;

        public InputHistory Input;
        public Command Buffered;
        public short BufferedMove;
        public byte BufferAge;

        public ActionId ActionId => (ActionId)Action;
        public bool Airborne => (Flags & FighterFlags.Airborne) != 0;
        public bool InMove => Action >= (short)ActionId.FirstMove;
        public bool Burnout => (Flags & FighterFlags.Burnout) != 0;
        public int Multiplier => ComboMultiplier == 0 ? 100 : ComboMultiplier;
        public int MoveIndex => Action - (short)ActionId.FirstMove;

        /// <summary>Starts an action on this frame.</summary>
        public void Start(ActionId action)
        {
            Action = (short)action;
            ActionFrame = 1;
            if (action != ActionId.Jump && action != ActionId.Landing && action != ActionId.Stand && action != ActionId.Crouch) ForgetLanding();
        }

        public void ForgetLanding()
        {
            AirMove = 0;
            LandAge = 0;
        }

        /// <summary>Enters a looping action, or keeps counting if already in it.</summary>
        public void Continue(ActionId action)
        {
            if (Action != (short)action) Start(action);
        }

        public void ResetCombo()
        {
            ComboHits = 0;
            Juggle = 0;
            ComboScaling = 0;
            ComboMultiplier = 0;
            ComboDamage = 0;
            ComboSlowed = false;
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
                Drive = rules.DriveMax,
            };
        }

        internal void Hash(ref StateHasher h)
        {
            h.Add(X); h.Add(Y); h.Add(VelX); h.Add(VelY);
            h.Add(Facing); h.Add(Action); h.Add(ActionFrame); h.Add(JumpDir);
            h.Add((ushort)Flags); h.Add(Stun); h.Add(Hitstop); h.Add(Health); h.Add(Drive);
            h.Add(Super); h.Add(DriveDelay); h.Add(ArmorUsed); h.Add(ComboMultiplier); h.Add(DriveRushAct);
            h.Add((byte)Move); h.Add(HitsLanded);
            h.Add(ComboHits); h.Add(Juggle); h.Add(ComboScaling); h.Add(ComboDamage); h.Add(ComboSlowed);
            h.Add(Pushback); h.Add(PushDir); h.Add((byte)HitZone); h.Add(HitHeavy); h.Add(PendingDamage);
            h.Add((byte)Buffered); h.Add(BufferedMove); h.Add(BufferAge); h.Add(AirMove); h.Add(LandAge);
            Input.Hash(ref h);
        }
    }
}
