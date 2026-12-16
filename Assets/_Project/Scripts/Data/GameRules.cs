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

        [Header("Super gauge")]
        [Min(1)] public int superBar = 10_000;
        [Min(1)] public int superBars = 3;

        [Header("Counter hits, throws, parry")]
        [Tooltip("verify")] public int counterHitstunBonus = 2;
        [Tooltip("verify")] public int punishCounterHitstunBonus = 4;
        public int counterDamagePercent = 120;
        public int punishCounterThrowDamagePercent = 170;
        public int throwStartup = 5;
        [Tooltip("verify")] public int throwTechWindow = 9;
        [Tooltip("verify")] public int perfectParryWindow = 2;
        public int perfectParryScalingPercent = 50;

        [Header("Hit reactions")]
        [Tooltip("Gravity for juggled fighters, sim units per frame squared.")]
        public int juggleGravity = 600;
        public int knockdownFrames = 40;
        public int throwTechFrames = 20;
        public float throwTechPushbackCm = 60f;
        [Tooltip("Extra frames the thrower is held after the victim lands.")]
        public int throwHoldFrames = 30;
        public int backDashThrowInvulnFrames = 15;

        [Header("Rounds")]
        public int roundReadyFrames = 90;
        public int roundEndFrames = 150;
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
            SuperBar = superBar,
            SuperBars = superBars,
            CounterHitstunBonus = counterHitstunBonus,
            PunishCounterHitstunBonus = punishCounterHitstunBonus,
            CounterDamagePercent = counterDamagePercent,
            PunishCounterThrowDamagePercent = punishCounterThrowDamagePercent,
            ThrowStartup = throwStartup,
            ThrowTechWindow = throwTechWindow,
            PerfectParryWindow = perfectParryWindow,
            PerfectParryScalingPercent = perfectParryScalingPercent,
            JuggleGravity = juggleGravity,
            KnockdownFrames = knockdownFrames,
            ThrowTechFrames = throwTechFrames,
            ThrowTechPushback = Cm(throwTechPushbackCm),
            ThrowHoldFrames = throwHoldFrames,
            BackDashThrowInvulnFrames = backDashThrowInvulnFrames,
            RoundReadyFrames = roundReadyFrames,
            RoundEndFrames = roundEndFrames,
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
