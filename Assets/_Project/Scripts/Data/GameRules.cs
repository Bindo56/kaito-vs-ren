using ConceptHaus.Fighting.Sim;
using UnityEngine;

namespace ConceptHaus.Fighting.Data
{
    /// <summary>
    /// Designer-facing universal rules (tech design section 9). Distances are authored in centimetres
    /// and frames at 60 Hz; <see cref="Bake"/> converts everything to the integer <see cref="RulesTable"/>
    /// the simulation reads. Tooltips marked "verify" are start values to check in training mode.
    /// </summary>
    [CreateAssetMenu(menuName = "Concept Haus/Game Rules", fileName = "GameRules")]
    public sealed class GameRules : ScriptableObject
    {
        [Header("Health")]
        [Min(1)] public int maxHealth = 10_000;
        [Tooltip("Critical Art unlocks at or below this health.")]
        [Min(0)] public int criticalArtHealth = 2_500;

        [Header("Drive gauge (6 bars of 10,000)")]
        [Min(1)] public int driveMax = 60_000;
        [Min(1)] public int driveBar = 10_000;
        public int driveImpactCost = 10_000;
        [Tooltip("Cost on use; the drain while held is added with the parry itself.")]
        public int parryCost = 5_000;
        public int parryDriveRushCost = 10_000;
        public int cancelDriveRushCost = 30_000;
        public int overdriveCost = 20_000;
        [Tooltip("verify")] public int driveReversalCost = 20_000;
        [Tooltip("Extra blockstun frames while in Burnout. verify")] public int burnoutBlockstunBonus = 4;

        [Tooltip("Passive refill per frame. verify")] [Min(0)] public int driveRegenPerFrame = 20;
        [Tooltip("Refill per frame in Burnout. verify")] [Min(1)] public int burnoutRegenPerFrame = 50;
        [Tooltip("Frames after spending before Drive refills. verify")] [Min(0)] public int driveRegenDelay = 60;
        [Tooltip("Attacker's Drive gain, % of damage on hit. verify")] public int driveGainOnHitPercent = 100;
        [Tooltip("Attacker's Drive gain, % of damage on block. verify")] public int driveGainOnBlockPercent = 50;
        [Tooltip("Defender's Drive loss on block, % of damage. verify")] public int blockDriveDamagePercent = 200;
        [Tooltip("Drive drained by a Punish Counter. verify")] public int punishCounterDriveDrain = 2_500;
        [Tooltip("Chip from specials against Burnout, %. verify")] public int burnoutChipPercent = 25;
        [Tooltip("Chip from supers, %. verify")] public int superChipPercent = 25;

        [Header("Drive Parry and Drive Rush")]
        [Min(1)] public int parryMinFrames = 12;
        public int parryRecoveryFrames = 33;
        [Tooltip("verify")] public int parryHoldDrainPerFrame = 40;
        [Tooltip("Drive gained per parried attack. verify")] public int parryDriveGain = 2_500;
        public int parryDriveRushFrames = 45;
        [Min(1)] public int parryDriveRushActFrame = 9;
        public int cancelDriveRushFrames = 46;
        [Min(1)] public int cancelDriveRushActFrame = 10;
        [Tooltip("verify")] public int driveRushMoveFrames = 30;
        [Tooltip("cm per frame. verify")] public float driveRushSpeedCm = 8f;
        public int driveRushStunBonus = 4;
        [Range(1, 100)] public int driveRushScalingPercent = 85;

        [Header("Drive Impact")]
        [Tooltip("verify")] public int wallSplatFrames = 60;
        public float wallSplatDistanceCm = 100f;
        [Tooltip("A wall splat pushes the two at least this far apart.")] public float wallSplatRoomCm = 95f;
        [Tooltip("verify")] public int crumpleFrames = 60;
        [Tooltip("verify")] public int burnoutStunFrames = 120;

        [Header("Super gauge")]
        [Min(1)] public int superBar = 10_000;
        [Min(1)] public int superBars = 3;
        [Tooltip("Frames the fight stops for when a super starts.")]
        [Min(0)] public int superFreezeFrames = 30;
        [Min(0)] public int criticalArtFreezeFrames = 45;
        [Tooltip("verify")] public int superGainOnHitPercent = 150;
        [Tooltip("verify")] public int superGainOnBlockPercent = 50;
        [Tooltip("verify")] public int superGainWhenHitPercent = 25;

        [Header("Counter hits, throws, parry")]
        [Tooltip("verify")] public int counterHitstunBonus = 2;
        [Tooltip("verify")] public int punishCounterHitstunBonus = 4;
        public int counterDamagePercent = 120;
        public int punishCounterThrowDamagePercent = 170;
        public int throwStartup = 5;
        [Tooltip("verify")] public int throwTechWindow = 9;
        [Tooltip("verify")] public int perfectParryWindow = 2;
        public int perfectParryScalingPercent = 50;

        [Header("Hit pause (frames both fighters hold still when something lands)")]
        [Tooltip("Light normals, on the ground and in the air.")] [Range(0, 120)] public int pauseLight = 10;
        [Range(0, 120)] public int pauseMedium = 13;
        [Range(0, 120)] public int pauseHeavy = 18;
        [Tooltip("Light special or fireball.")] [Range(0, 120)] public int pauseSpecialLight = 14;
        [Range(0, 120)] public int pauseSpecialMedium = 16;
        [Tooltip("Heavy and Overdrive.")] [Range(0, 120)] public int pauseSpecialHeavy = 18;
        [Range(0, 120)] public int pauseDriveImpact = 24;
        [Tooltip("Every hit of a super but its last.")] [Range(0, 120)] public int pauseSuperHit = 6;
        [Tooltip("The last hit of a super.")] [Range(0, 120)] public int pauseSuperLast = 30;
        [Tooltip("When the thrown body hits the floor.")] [Range(0, 120)] public int pauseThrow = 12;
        [Tooltip("The hit that ends the round.")] [Range(0, 120)] public int pauseRoundEnd = 36;
        [Tooltip("A blocked or parried hit stops for this share of the clean one.")] [Range(0, 100)] public int pauseBlockedPercent = 78;

        [Header("Slow motion after a hit (speed in percent, and 60ths of a second it lasts after the pause)")]
        [Tooltip("A heavy punch or kick that begins a combo.")] [Range(10, 100)] public int slowHeavyPercent = 45;
        [Range(0, 200)] public int slowHeavyFrames = 18;
        [Tooltip("The first clean hit of a special in a combo.")] [Range(10, 100)] public int slowSpecialPercent = 40;
        [Range(0, 200)] public int slowSpecialFrames = 21;
        [Tooltip("A ball that hits from far.")] [Range(10, 100)] public int slowSpecialFarPercent = 45;
        [Range(0, 200)] public int slowSpecialFarFrames = 12;
        [Tooltip("Drive Impact on a counter, or against the wall.")] [Range(10, 100)] public int slowDriveImpactPercent = 35;
        [Range(0, 200)] public int slowDriveImpactFrames = 30;
        [Tooltip("The first hit of a super.")] [Range(10, 100)] public int slowSuperFirstPercent = 40;
        [Range(0, 200)] public int slowSuperFirstFrames = 18;
        [Tooltip("The last hit of a super.")] [Range(10, 100)] public int slowSuperLastPercent = 28;
        [Range(0, 200)] public int slowSuperLastFrames = 54;
        [Tooltip("The last hit of a Critical Art.")] [Range(10, 100)] public int slowCriticalLastPercent = 25;
        [Range(0, 200)] public int slowCriticalLastFrames = 66;
        [Tooltip("The hit that ends the round.")] [Range(10, 100)] public int slowRoundEndPercent = 25;
        [Range(0, 200)] public int slowRoundEndFrames = 60;
        [Tooltip("Its last ticks, in which the speed comes back.")] [Range(0, 60)] public int slowEaseFrames = 12;
        [Tooltip("A ball that hits from further than this counts as far, in centimetres.")] public float slowFarDistanceCm = 250f;

        [Header("Hit reactions")]
        [Tooltip("Gravity for juggled fighters, sim units per frame squared.")]
        public int juggleGravity = 600;
        public int knockdownFrames = 72;
        public int throwTechFrames = 20;
        public float throwTechPushbackCm = 60f;
        [Tooltip("Extra frames the thrower is held after the victim lands.")]
        public int throwHoldFrames = 30;
        public int backDashThrowInvulnFrames = 15;

        [Header("Rounds")]
        public int roundReadyFrames = 90;
        public int roundEndFrames = 150;
        [Tooltip("Time for the winner of the match to enter a finisher. 0 for a match without finishers.")]
        [Range(0, 600)] public int finishWindowFrames = 300;
        public int roundTimerCounts = 99;
        public int framesPerTimerCount = 60;
        public int roundsToWin = 2;

        [Header("Input (frames)")]
        [Tooltip("How long a recognised command waits for the fighter to become actionable. verify")]
        [Min(0)] public int inputBufferFrames = 4;
        public int motionWindow = MotionParser.DefaultMotionWindow;
        public int superMotionWindow = MotionParser.DefaultSuperWindow;
        public int buttonAfterMotionWindow = MotionParser.DefaultButtonWindow;
        public int dashInputWindow = MotionParser.DefaultDashWindow;
        public int twoButtonWindow = 3;

        [Header("Movement")]
        [Tooltip("cm per frame. verify")] public float walkForwardSpeedCm = 4f;
        [Tooltip("cm per frame. verify")] public float walkBackSpeedCm = 3f;
        [Min(1)] public int preJumpFrames = 4;
        [Min(2)] public int jumpAirFrames = 38;
        public float jumpHeightCm = 140f;
        public float jumpForwardDistanceCm = 200f;
        public float jumpBackDistanceCm = 170f;
        [Min(0)] public int landingFrames = 3;
        [Tooltip("Frames from touchdown that getting up from the knee takes after a jumping punch or a hit in the air, before a held direction walks. Attacks, blocks, jumps and dashes do not wait.")]
        [Range(0, 60)] public int kneelLandingFrames = 23;
        [Min(1)] public int dashForwardFrames = 19;
        [Min(1)] public int dashForwardMoveFrames = 13;
        public float dashForwardDistanceCm = 120f;
        [Min(1)] public int dashBackFrames = 23;
        [Min(1)] public int dashBackMoveFrames = 15;
        public float dashBackDistanceCm = 95f;

        [Header("Stage and pushboxes (cm)")]
        public float stageHalfWidthCm = 750f;
        [Tooltip("Furthest the fighters can be apart; keeps both on screen.")]
        public float maxSeparationCm = 450f;
        public float startDistanceCm = 250f;
        public float standPushHalfWidthCm = 30f;
        public float standPushHeightCm = 130f;
        public float crouchPushHeightCm = 90f;
        public float airPushHalfWidthCm = 25f;
        [Tooltip("Gap between the fighter's feet and the bottom of the air pushbox, so jumps can cross over.")]
        public float airPushBottomCm = 35f;
        public float airPushHeightCm = 80f;

        RulesTable _baked;

        /// <summary>Baked table, cached until the asset changes.</summary>
        public RulesTable Table => _baked ??= Bake();

        void OnValidate() => _baked = null;

        /// <summary>Converts the authored values to sim integers. The only place floats meet the sim.</summary>
        public RulesTable Bake() => new RulesTable(ToConfig());

        public RulesConfig ToConfig() => new RulesConfig
        {
            MaxHealth = maxHealth,
            CriticalArtHealth = criticalArtHealth,
            DriveMax = driveMax,
            DriveBar = driveBar,
            DriveImpactCost = driveImpactCost,
            ParryCost = parryCost,
            ParryDriveRushCost = parryDriveRushCost,
            CancelDriveRushCost = cancelDriveRushCost,
            OverdriveCost = overdriveCost,
            DriveReversalCost = driveReversalCost,
            BurnoutBlockstunBonus = burnoutBlockstunBonus,
            DriveRegenPerFrame = driveRegenPerFrame,
            BurnoutRegenPerFrame = burnoutRegenPerFrame,
            DriveRegenDelay = driveRegenDelay,
            DriveGainOnHitPercent = driveGainOnHitPercent,
            DriveGainOnBlockPercent = driveGainOnBlockPercent,
            BlockDriveDamagePercent = blockDriveDamagePercent,
            PunishCounterDriveDrain = punishCounterDriveDrain,
            BurnoutChipPercent = burnoutChipPercent,
            SuperChipPercent = superChipPercent,
            ParryMinFrames = parryMinFrames,
            ParryRecoveryFrames = parryRecoveryFrames,
            ParryHoldDrainPerFrame = parryHoldDrainPerFrame,
            ParryDriveGain = parryDriveGain,
            ParryDriveRushFrames = parryDriveRushFrames,
            ParryDriveRushActFrame = parryDriveRushActFrame,
            CancelDriveRushFrames = cancelDriveRushFrames,
            CancelDriveRushActFrame = cancelDriveRushActFrame,
            DriveRushMoveFrames = driveRushMoveFrames,
            DriveRushSpeed = Cm(driveRushSpeedCm),
            DriveRushStunBonus = driveRushStunBonus,
            DriveRushScalingPercent = driveRushScalingPercent,
            WallSplatFrames = wallSplatFrames,
            WallSplatDistance = Cm(wallSplatDistanceCm),
            WallSplatRoom = Cm(wallSplatRoomCm),
            CrumpleFrames = crumpleFrames,
            BurnoutStunFrames = burnoutStunFrames,
            SuperBar = superBar,
            SuperBars = superBars,
            SuperFreezeFrames = superFreezeFrames,
            CriticalArtFreezeFrames = criticalArtFreezeFrames,
            SuperGainOnHitPercent = superGainOnHitPercent,
            SuperGainOnBlockPercent = superGainOnBlockPercent,
            SuperGainWhenHitPercent = superGainWhenHitPercent,
            CounterHitstunBonus = counterHitstunBonus,
            PunishCounterHitstunBonus = punishCounterHitstunBonus,
            CounterDamagePercent = counterDamagePercent,
            PunishCounterThrowDamagePercent = punishCounterThrowDamagePercent,
            ThrowStartup = throwStartup,
            ThrowTechWindow = throwTechWindow,
            PerfectParryWindow = perfectParryWindow,
            PerfectParryScalingPercent = perfectParryScalingPercent,
            PauseLight = pauseLight,
            PauseMedium = pauseMedium,
            PauseHeavy = pauseHeavy,
            PauseSpecialLight = pauseSpecialLight,
            PauseSpecialMedium = pauseSpecialMedium,
            PauseSpecialHeavy = pauseSpecialHeavy,
            PauseDriveImpact = pauseDriveImpact,
            PauseSuperHit = pauseSuperHit,
            PauseSuperLast = pauseSuperLast,
            PauseThrow = pauseThrow,
            PauseRoundEnd = pauseRoundEnd,
            PauseBlockedPercent = pauseBlockedPercent,
            SlowHeavyPercent = slowHeavyPercent,
            SlowHeavyFrames = slowHeavyFrames,
            SlowSpecialPercent = slowSpecialPercent,
            SlowSpecialFrames = slowSpecialFrames,
            SlowSpecialFarPercent = slowSpecialFarPercent,
            SlowSpecialFarFrames = slowSpecialFarFrames,
            SlowDriveImpactPercent = slowDriveImpactPercent,
            SlowDriveImpactFrames = slowDriveImpactFrames,
            SlowSuperFirstPercent = slowSuperFirstPercent,
            SlowSuperFirstFrames = slowSuperFirstFrames,
            SlowSuperLastPercent = slowSuperLastPercent,
            SlowSuperLastFrames = slowSuperLastFrames,
            SlowCriticalLastPercent = slowCriticalLastPercent,
            SlowCriticalLastFrames = slowCriticalLastFrames,
            SlowRoundEndPercent = slowRoundEndPercent,
            SlowRoundEndFrames = slowRoundEndFrames,
            SlowEaseFrames = slowEaseFrames,
            SlowFarDistance = Cm(slowFarDistanceCm),
            JuggleGravity = juggleGravity,
            KnockdownFrames = knockdownFrames,
            ThrowTechFrames = throwTechFrames,
            ThrowTechPushback = Cm(throwTechPushbackCm),
            ThrowHoldFrames = throwHoldFrames,
            BackDashThrowInvulnFrames = backDashThrowInvulnFrames,
            RoundReadyFrames = roundReadyFrames,
            RoundEndFrames = roundEndFrames,
            FinishWindowFrames = finishWindowFrames,
            RoundTimerCounts = roundTimerCounts,
            FramesPerTimerCount = framesPerTimerCount,
            RoundsToWin = roundsToWin,
            InputBufferFrames = inputBufferFrames,
            MotionWindow = motionWindow,
            SuperMotionWindow = superMotionWindow,
            ButtonAfterMotionWindow = buttonAfterMotionWindow,
            DashInputWindow = dashInputWindow,
            TwoButtonWindow = twoButtonWindow,
            WalkForwardSpeed = Cm(walkForwardSpeedCm),
            WalkBackSpeed = Cm(walkBackSpeedCm),
            PreJumpFrames = preJumpFrames,
            JumpAirFrames = jumpAirFrames,
            JumpHeight = Cm(jumpHeightCm),
            JumpForwardDistance = Cm(jumpForwardDistanceCm),
            JumpBackDistance = Cm(jumpBackDistanceCm),
            LandingFrames = landingFrames,
            KneelLandingFrames = kneelLandingFrames,
            DashForwardFrames = dashForwardFrames,
            DashForwardMoveFrames = dashForwardMoveFrames,
            DashForwardDistance = Cm(dashForwardDistanceCm),
            DashBackFrames = dashBackFrames,
            DashBackMoveFrames = dashBackMoveFrames,
            DashBackDistance = Cm(dashBackDistanceCm),
            StageHalfWidth = Cm(stageHalfWidthCm),
            MaxSeparation = Cm(maxSeparationCm),
            StartDistance = Cm(startDistanceCm),
            StandPushHalfWidth = Cm(standPushHalfWidthCm),
            StandPushHeight = Cm(standPushHeightCm),
            CrouchPushHeight = Cm(crouchPushHeightCm),
            AirPushHalfWidth = Cm(airPushHalfWidthCm),
            AirPushBottom = Cm(airPushBottomCm),
            AirPushHeight = Cm(airPushHeightCm),
        };

        static int Cm(float centimetres) => Mathf.RoundToInt(centimetres * Units.PerCentimeter);
    }
}
