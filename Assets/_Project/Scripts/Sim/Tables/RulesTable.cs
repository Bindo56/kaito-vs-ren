using System;

namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Baked, read-only rules. Built once before a match and shared by every tick; never rolled back.
    /// Derived values (jump arc, dash speeds) are computed here so the sim only reads plain integers.
    /// </summary>
    public sealed class RulesTable
    {
        public readonly RulesConfig Config;

        // Derived movement values (sim units per frame)
        public readonly int JumpVelocity;
        public readonly int Gravity;
        public readonly int JumpForwardSpeed;
        public readonly int JumpBackSpeed;
        public readonly int DashForwardSpeed;
        public readonly int DashBackSpeed;

        /// <summary>Hash of every baked value. Online peers compare it before a match.</summary>
        public readonly uint Checksum;

        public RulesTable(in RulesConfig config)
        {
            Validate(config);
            Config = config;

            // Arc that leaves the ground and lands exactly JumpAirFrames later with its apex at JumpHeight:
            // g = 8h / T^2 and v0 = g (T - 1) / 2 for the "move, then apply gravity" integration in Movement.
            int t = config.JumpAirFrames;
            Gravity = Units.Max(1, Units.DivRound(8 * config.JumpHeight, t * t));
            JumpVelocity = Gravity * (t - 1) / 2;
            JumpForwardSpeed = Units.DivRound(config.JumpForwardDistance, t);
            JumpBackSpeed = Units.DivRound(config.JumpBackDistance, t);
            DashForwardSpeed = Units.DivRound(config.DashForwardDistance, config.DashForwardMoveFrames);
            DashBackSpeed = Units.DivRound(config.DashBackDistance, config.DashBackMoveFrames);

            Checksum = ComputeChecksum();
        }

        public static RulesTable CreateDefault() => new RulesTable(RulesConfig.Default);

        static void Validate(in RulesConfig c)
        {
            if (c.JumpAirFrames < 2) throw new ArgumentException("JumpAirFrames must be at least 2");
            if (c.DashForwardMoveFrames < 1 || c.DashForwardMoveFrames > c.DashForwardFrames)
                throw new ArgumentException("DashForwardMoveFrames must be between 1 and DashForwardFrames");
            if (c.DashBackMoveFrames < 1 || c.DashBackMoveFrames > c.DashBackFrames)
                throw new ArgumentException("DashBackMoveFrames must be between 1 and DashBackFrames");
            if (c.StageHalfWidth <= c.StandPushHalfWidth) throw new ArgumentException("Stage is narrower than a fighter");
            if (c.MaxSeparation <= 2 * c.StandPushHalfWidth) throw new ArgumentException("MaxSeparation is too small");
            if (c.InputBufferFrames < 0) throw new ArgumentException("InputBufferFrames cannot be negative");
            if (c.JuggleGravity < 1) throw new ArgumentException("JuggleGravity must be positive");
            if (c.RoundsToWin < 1 || c.RoundTimerCounts < 1 || c.FramesPerTimerCount < 1)
                throw new ArgumentException("Round settings must be positive");
        }

        uint ComputeChecksum()
        {
            var h = StateHasher.Create();
            var c = Config;
            h.Add(c.MaxHealth); h.Add(c.CriticalArtHealth);
            h.Add(c.DriveMax); h.Add(c.DriveBar); h.Add(c.DriveImpactCost); h.Add(c.ParryCost);
            h.Add(c.ParryDriveRushCost); h.Add(c.CancelDriveRushCost); h.Add(c.OverdriveCost);
            h.Add(c.DriveReversalCost); h.Add(c.BurnoutBlockstunBonus);
            h.Add(c.SuperBar); h.Add(c.SuperBars);
            h.Add(c.CounterHitstunBonus); h.Add(c.PunishCounterHitstunBonus); h.Add(c.CounterDamagePercent);
            h.Add(c.PunishCounterThrowDamagePercent); h.Add(c.ThrowStartup); h.Add(c.ThrowTechWindow);
            h.Add(c.PerfectParryWindow); h.Add(c.PerfectParryScalingPercent);
            h.Add(c.JuggleGravity); h.Add(c.KnockdownFrames); h.Add(c.ThrowTechFrames); h.Add(c.ThrowTechPushback);
            h.Add(c.ThrowHoldFrames); h.Add(c.BackDashThrowInvulnFrames); h.Add(c.RoundReadyFrames); h.Add(c.RoundEndFrames);
            h.Add(c.RoundTimerCounts); h.Add(c.FramesPerTimerCount); h.Add(c.RoundsToWin);
            h.Add(c.InputBufferFrames); h.Add(c.MotionWindow); h.Add(c.SuperMotionWindow);
            h.Add(c.ButtonAfterMotionWindow); h.Add(c.DashInputWindow); h.Add(c.TwoButtonWindow);
            h.Add(c.WalkForwardSpeed); h.Add(c.WalkBackSpeed); h.Add(c.PreJumpFrames); h.Add(c.JumpAirFrames);
            h.Add(c.JumpHeight); h.Add(c.JumpForwardDistance); h.Add(c.JumpBackDistance); h.Add(c.LandingFrames);
            h.Add(c.DashForwardFrames); h.Add(c.DashForwardMoveFrames); h.Add(c.DashForwardDistance);
            h.Add(c.DashBackFrames); h.Add(c.DashBackMoveFrames); h.Add(c.DashBackDistance);
            h.Add(c.StageHalfWidth); h.Add(c.MaxSeparation); h.Add(c.StartDistance);
            h.Add(c.StandPushHalfWidth); h.Add(c.StandPushHeight); h.Add(c.CrouchPushHeight);
            h.Add(c.AirPushHalfWidth); h.Add(c.AirPushBottom); h.Add(c.AirPushHeight);
            return h.Value;
        }
    }
}
