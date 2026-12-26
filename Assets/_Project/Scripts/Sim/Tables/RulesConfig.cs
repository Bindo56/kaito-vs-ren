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
        /// <summary>Passive refill per frame, and per frame while in Burnout.</summary>
        public int DriveRegenPerFrame;
        public int BurnoutRegenPerFrame;
        /// <summary>Frames after spending Drive before it refills again.</summary>
        public int DriveRegenDelay;
        /// <summary>Attacker gain as a percentage of the damage dealt (hit) or that would have been dealt (block).</summary>
        public int DriveGainOnHitPercent;
        public int DriveGainOnBlockPercent;
        /// <summary>Defender's Drive loss on block, as a percentage of the hit's damage, unless the hit sets its own.</summary>
        public int BlockDriveDamagePercent;
        public int PunishCounterDriveDrain;
        /// <summary>Chip damage, as a percentage: specials against a Burnout defender, supers always.</summary>
        public int BurnoutChipPercent;
        public int SuperChipPercent;

        // Drive Parry
        public int ParryMinFrames;
        public int ParryRecoveryFrames;
        public int ParryHoldDrainPerFrame;
        public int ParryDriveGain;

        // Drive Rush
        public int ParryDriveRushFrames;
        public int ParryDriveRushActFrame;
        public int CancelDriveRushFrames;
        public int CancelDriveRushActFrame;
        public int DriveRushMoveFrames;
        public int DriveRushSpeed;
        /// <summary>Extra hitstun and blockstun on the first normal out of a Drive Rush.</summary>
        public int DriveRushStunBonus;
        /// <summary>Multiplier applied to the rest of a combo when a Drive Rush is used in it.</summary>
        public int DriveRushScalingPercent;

        // Drive Impact results
        public int WallSplatFrames;
        public int WallSplatDistance;
        /// <summary>A wall splat pushes the two at least this far apart, so that they do not end up inside each other when the victim gets up.</summary>
        public int WallSplatRoom;
        public int CrumpleFrames;
        public int BurnoutStunFrames;

        // Super gauge
        public int SuperBar;
        public int SuperBars;
        /// <summary>Frames the whole fight stops for when a super starts (the flash); not counted in startup.</summary>
        public int SuperFreezeFrames;
        public int CriticalArtFreezeFrames;
        /// <summary>Super gain as a percentage of damage: attacker on hit and block, defender when hit.</summary>
        public int SuperGainOnHitPercent;
        public int SuperGainOnBlockPercent;
        public int SuperGainWhenHitPercent;

        // Counter hits, throws, parry
        public int CounterHitstunBonus;
        public int PunishCounterHitstunBonus;
        public int CounterDamagePercent;
        public int PunishCounterThrowDamagePercent;
        public int ThrowStartup;
        public int ThrowTechWindow;
        public int PerfectParryWindow;
        public int PerfectParryScalingPercent;

        // Hit pause: frames the game stops when something lands (see HitPause)
        public int PauseLight;
        public int PauseMedium;
        public int PauseHeavy;
        public int PauseSpecialLight;
        public int PauseSpecialMedium;
        public int PauseSpecialHeavy;
        public int PauseDriveImpact;
        public int PauseSuperHit;
        public int PauseSuperLast;
        public int PauseThrow;
        public int PauseRoundEnd;
        public int PauseBlockedPercent;

        // Slow motion after a hit: speed in percent, and ticks it lasts
        public int SlowHeavyPercent, SlowHeavyFrames;
        public int SlowSpecialPercent, SlowSpecialFrames;
        public int SlowSpecialFarPercent, SlowSpecialFarFrames;
        public int SlowDriveImpactPercent, SlowDriveImpactFrames;
        public int SlowSuperFirstPercent, SlowSuperFirstFrames;
        public int SlowSuperLastPercent, SlowSuperLastFrames;
        public int SlowCriticalLastPercent, SlowCriticalLastFrames;
        public int SlowRoundEndPercent, SlowRoundEndFrames;
        /// <summary>Its last ticks, in which the speed comes back.</summary>
        public int SlowEaseFrames;
        /// <summary>A ball that hits from further than this counts as far.</summary>
        public int SlowFarDistance;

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
        /// <summary>Time for the winner of the match to enter a finisher. 0 for a match without finishers.</summary>
        public int FinishWindowFrames;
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
        /// <summary>
        /// Frames from touchdown, <see cref="LandingFrames"/> among them, that a fighter coming down from a jumping punch, or
        /// hit out of the air without being knocked down, gets up from the knee before a held direction walks. Attacks, blocks, jumps and dashes do not wait for it.
        /// </summary>
        public int KneelLandingFrames;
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
            DriveRegenPerFrame = 20,        // verify: about 1 bar in 8 s
            BurnoutRegenPerFrame = 50,      // verify: empty to full in 20 s
            DriveRegenDelay = 60,           // verify
            DriveGainOnHitPercent = 100,    // verify
            DriveGainOnBlockPercent = 50,   // verify
            BlockDriveDamagePercent = 200,  // verify
            PunishCounterDriveDrain = 2_500, // verify
            BurnoutChipPercent = 25,        // verify
            SuperChipPercent = 25,          // verify

            ParryMinFrames = 12,
            ParryRecoveryFrames = 33,
            ParryHoldDrainPerFrame = 40,    // verify
            ParryDriveGain = 2_500,         // verify

            ParryDriveRushFrames = 45,
            ParryDriveRushActFrame = 9,
            CancelDriveRushFrames = 46,
            CancelDriveRushActFrame = 10,
            DriveRushMoveFrames = 30,       // verify
            DriveRushSpeed = Units.Cm(8),   // verify
            DriveRushStunBonus = 4,
            DriveRushScalingPercent = 85,

            WallSplatFrames = 60,           // verify: long enough to follow up after Drive Impact recovery
            WallSplatDistance = Units.Cm(100),
            WallSplatRoom = Units.Cm(95),
            CrumpleFrames = 60,             // verify
            BurnoutStunFrames = 120,        // verify

            SuperBar = 10_000,
            SuperBars = 3,
            SuperFreezeFrames = 30,
            CriticalArtFreezeFrames = 45,
            SuperGainOnHitPercent = 150,    // verify
            SuperGainOnBlockPercent = 50,   // verify
            SuperGainWhenHitPercent = 25,   // verify

            CounterHitstunBonus = 2,        // verify
            PunishCounterHitstunBonus = 4,  // verify
            CounterDamagePercent = 120,
            PunishCounterThrowDamagePercent = 170,
            ThrowStartup = 5,
            ThrowTechWindow = 9,            // verify
            PerfectParryWindow = 2,         // verify
            PerfectParryScalingPercent = 50,

            PauseLight = 10,
            PauseMedium = 13,
            PauseHeavy = 18,
            PauseSpecialLight = 14,
            PauseSpecialMedium = 16,
            PauseSpecialHeavy = 18,
            PauseDriveImpact = 24,
            PauseSuperHit = 6,
            PauseSuperLast = 30,
            PauseThrow = 12,
            PauseRoundEnd = 36,
            PauseBlockedPercent = 78,

            SlowHeavyPercent = 45, SlowHeavyFrames = 18,
            SlowSpecialPercent = 40, SlowSpecialFrames = 21,
            SlowSpecialFarPercent = 45, SlowSpecialFarFrames = 12,
            SlowDriveImpactPercent = 35, SlowDriveImpactFrames = 30,
            SlowSuperFirstPercent = 40, SlowSuperFirstFrames = 18,
            SlowSuperLastPercent = 28, SlowSuperLastFrames = 54,
            SlowCriticalLastPercent = 25, SlowCriticalLastFrames = 66,
            SlowRoundEndPercent = 25, SlowRoundEndFrames = 60,
            SlowEaseFrames = 12,
            SlowFarDistance = Units.Cm(250),

            JuggleGravity = 600,
            KnockdownFrames = 72,           // the falls and the ways up are keyed over this many frames
            ThrowTechFrames = 20,
            ThrowTechPushback = Units.Cm(60),
            ThrowHoldFrames = 30,
            BackDashThrowInvulnFrames = 15,

            RoundReadyFrames = 90,
            RoundEndFrames = 150,
            FinishWindowFrames = 300,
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
            KneelLandingFrames = 23,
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
