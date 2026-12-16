namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Universal numbers for the match, all integers: frames, sim units (1 cm = 1,000) and percentages.
    /// Authored in the GameRules asset and baked into a read-only <see cref="RulesTable"/>.
    /// Values marked "verify" are start values checked in training mode against the reference.
    /// </summary>
    public struct RulesConfig
    {
        // Health
        public int MaxHealth;
        public int CriticalArtHealth;

        // Drive gauge (6 bars of 10,000)
        public int DriveMax;
        public int DriveBar;
        public int DriveImpactCost;
        public int ParryCost;
        public int ParryDriveRushCost;
        public int CancelDriveRushCost;
        public int OverdriveCost;
        public int DriveReversalCost;
        public int BurnoutBlockstunBonus;

        // Super gauge
        public int SuperBar;
        public int SuperBars;

        // Counter hits, throws, parry
        public int CounterHitstunBonus;
        public int PunishCounterHitstunBonus;
        public int CounterDamagePercent;
        public int PunishCounterThrowDamagePercent;
        public int ThrowStartup;
        public int ThrowTechWindow;
        public int PerfectParryWindow;
        public int PerfectParryScalingPercent;

        // Hit reactions
        public int JuggleGravity;
        public int KnockdownFrames;
        public int ThrowTechFrames;
        public int ThrowTechPushback;
        public int ThrowHoldFrames;
        public int BackDashThrowInvulnFrames;

        // Rounds
        public int RoundReadyFrames;
        public int RoundEndFrames;
        public int RoundTimerCounts;
        public int FramesPerTimerCount;
        public int RoundsToWin;

        // Input
        public int InputBufferFrames;
        public int MotionWindow;
        public int SuperMotionWindow;
        public int ButtonAfterMotionWindow;
        public int DashInputWindow;
        public int TwoButtonWindow;

        // Movement
        public int WalkForwardSpeed;
        public int WalkBackSpeed;
        public int PreJumpFrames;
        public int JumpAirFrames;
        public int JumpHeight;
        public int JumpForwardDistance;
        public int JumpBackDistance;
        public int LandingFrames;
        public int DashForwardFrames;
        public int DashForwardMoveFrames;
        public int DashForwardDistance;
        public int DashBackFrames;
        public int DashBackMoveFrames;
        public int DashBackDistance;

        // Stage and pushboxes
        public int StageHalfWidth;
        public int MaxSeparation;
        public int StartDistance;
        public int StandPushHalfWidth;
        public int StandPushHeight;
        public int CrouchPushHeight;
        public int AirPushHalfWidth;
        public int AirPushBottom;
        public int AirPushHeight;

        /// <summary>Start values from the tech design (section 9) and movement frame data.</summary>
        public static RulesConfig Default => new RulesConfig
        {
            MaxHealth = 10_000,
            CriticalArtHealth = 2_500,

            DriveMax = 60_000,
            DriveBar = 10_000,
            DriveImpactCost = 10_000,
            ParryCost = 5_000,
            ParryDriveRushCost = 10_000,
            CancelDriveRushCost = 30_000,
            OverdriveCost = 20_000,
            DriveReversalCost = 20_000,     // verify
            BurnoutBlockstunBonus = 4,      // verify

            SuperBar = 10_000,
            SuperBars = 3,

            CounterHitstunBonus = 2,        // verify
            PunishCounterHitstunBonus = 4,  // verify
            CounterDamagePercent = 120,
            PunishCounterThrowDamagePercent = 170,
            ThrowStartup = 5,
            ThrowTechWindow = 9,            // verify
            PerfectParryWindow = 2,         // verify
            PerfectParryScalingPercent = 50,

            JuggleGravity = 600,
            KnockdownFrames = 40,
            ThrowTechFrames = 20,
            ThrowTechPushback = Units.Cm(60),
            ThrowHoldFrames = 30,
            BackDashThrowInvulnFrames = 15,

            RoundReadyFrames = 90,
            RoundEndFrames = 150,
            RoundTimerCounts = 99,
            FramesPerTimerCount = 60,
            RoundsToWin = 2,

            InputBufferFrames = 4,          // verify
            MotionWindow = MotionParser.DefaultMotionWindow,
            SuperMotionWindow = MotionParser.DefaultSuperWindow,
            ButtonAfterMotionWindow = MotionParser.DefaultButtonWindow,
            DashInputWindow = MotionParser.DefaultDashWindow,
            TwoButtonWindow = 3,

            WalkForwardSpeed = Units.Cm(4),     // per frame, verify
            WalkBackSpeed = Units.Cm(3),        // per frame, verify
            PreJumpFrames = 4,
            JumpAirFrames = 38,
            JumpHeight = Units.Cm(140),
            JumpForwardDistance = Units.Cm(200),
            JumpBackDistance = Units.Cm(170),
            LandingFrames = 3,
            DashForwardFrames = 19,
            DashForwardMoveFrames = 13,
            DashForwardDistance = Units.Cm(120),
            DashBackFrames = 23,
            DashBackMoveFrames = 15,
            DashBackDistance = Units.Cm(95),

            StageHalfWidth = Units.Cm(750),
            MaxSeparation = Units.Cm(450),
            StartDistance = Units.Cm(250),
            StandPushHalfWidth = Units.Cm(30),
            StandPushHeight = Units.Cm(130),
            CrouchPushHeight = Units.Cm(90),
            AirPushHalfWidth = Units.Cm(25),
            AirPushBottom = Units.Cm(35),
            AirPushHeight = Units.Cm(80),
        };
    }
}
