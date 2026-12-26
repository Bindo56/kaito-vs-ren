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
            Gravity = GravityOf(config);
            JumpVelocity = Gravity * (t - 1) / 2;
            JumpForwardSpeed = Units.DivRound(config.JumpForwardDistance, t);
            JumpBackSpeed = Units.DivRound(config.JumpBackDistance, t);
            DashForwardSpeed = Units.DivRound(config.DashForwardDistance, config.DashForwardMoveFrames);
            DashBackSpeed = Units.DivRound(config.DashBackDistance, config.DashBackMoveFrames);

            Checksum = ComputeChecksum();
        }

        /// <summary>Fall speed gained per frame in a jump.</summary>
        public static int GravityOf(in RulesConfig c) =>
            Units.Max(1, Units.DivRound(8 * c.JumpHeight, c.JumpAirFrames * c.JumpAirFrames));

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
            if (c.KneelLandingFrames < 0 || c.KneelLandingFrames > 60) throw new ArgumentException("KneelLandingFrames must be 0 to 60");
            if (c.InputBufferFrames < 0) throw new ArgumentException("InputBufferFrames cannot be negative");
            if (c.JuggleGravity < 1) throw new ArgumentException("JuggleGravity must be positive");
            if (c.DriveBar < 1 || c.DriveMax < c.DriveBar) throw new ArgumentException("Drive gauge must hold at least one bar");
            if (c.SuperBar < 1 || c.SuperBars < 1) throw new ArgumentException("Super gauge must hold at least one bar");
            if (c.DriveRegenPerFrame < 0 || c.BurnoutRegenPerFrame < 1)
                throw new ArgumentException("Burnout must refill (BurnoutRegenPerFrame > 0)");
            if (c.ParryMinFrames < 1 || c.ParryDriveRushActFrame < 1 || c.CancelDriveRushActFrame < 1 ||
                c.ParryDriveRushActFrame > c.ParryDriveRushFrames || c.CancelDriveRushActFrame > c.CancelDriveRushFrames)
                throw new ArgumentException("Parry and Drive Rush frames must be positive and in order");
            if (c.DriveRushScalingPercent < 1 || c.DriveRushScalingPercent > 100)
                throw new ArgumentException("DriveRushScalingPercent must be 1 to 100");
            if (c.RoundsToWin < 1 || c.RoundTimerCounts < 1 || c.FramesPerTimerCount < 1)
                throw new ArgumentException("Round settings must be positive");
            if (c.SuperFreezeFrames < 0 || c.SuperFreezeFrames > 255 || c.CriticalArtFreezeFrames < 0 || c.CriticalArtFreezeFrames > 255)
                throw new ArgumentException("Super freeze frames must be 0 to 255");
            foreach (int pause in new[] { c.PauseLight, c.PauseMedium, c.PauseHeavy, c.PauseSpecialLight, c.PauseSpecialMedium, c.PauseSpecialHeavy, c.PauseDriveImpact, c.PauseSuperHit, c.PauseSuperLast, c.PauseThrow, c.PauseRoundEnd })
                if (pause < 0 || pause > 120) throw new ArgumentException("Hit pauses must be 0 to 120 frames");
            if (c.PauseBlockedPercent < 0 || c.PauseBlockedPercent > 100) throw new ArgumentException("PauseBlockedPercent must be 0 to 100");
            foreach (int percent in new[] { c.SlowHeavyPercent, c.SlowSpecialPercent, c.SlowSpecialFarPercent, c.SlowDriveImpactPercent, c.SlowSuperFirstPercent, c.SlowSuperLastPercent, c.SlowCriticalLastPercent, c.SlowRoundEndPercent })
                if (percent < 10 || percent > 100) throw new ArgumentException("Slow motion must run at 10 to 100 percent");
            foreach (int frames in new[] { c.SlowHeavyFrames, c.SlowSpecialFrames, c.SlowSpecialFarFrames, c.SlowDriveImpactFrames, c.SlowSuperFirstFrames, c.SlowSuperLastFrames, c.SlowCriticalLastFrames, c.SlowRoundEndFrames, c.SlowEaseFrames })
                if (frames < 0 || frames > 200) throw new ArgumentException("Slow motion must last 0 to 200 frames");
        }

        uint ComputeChecksum()
        {
            var h = StateHasher.Create();
            var c = Config;
            h.Add(c.MaxHealth); h.Add(c.CriticalArtHealth);
            h.Add(c.DriveMax); h.Add(c.DriveBar); h.Add(c.DriveImpactCost); h.Add(c.ParryCost);
            h.Add(c.ParryDriveRushCost); h.Add(c.CancelDriveRushCost); h.Add(c.OverdriveCost);
            h.Add(c.DriveReversalCost); h.Add(c.BurnoutBlockstunBonus);
            h.Add(c.DriveRegenPerFrame); h.Add(c.BurnoutRegenPerFrame); h.Add(c.DriveRegenDelay);
            h.Add(c.DriveGainOnHitPercent); h.Add(c.DriveGainOnBlockPercent); h.Add(c.BlockDriveDamagePercent);
            h.Add(c.PunishCounterDriveDrain); h.Add(c.BurnoutChipPercent); h.Add(c.SuperChipPercent);
            h.Add(c.ParryMinFrames); h.Add(c.ParryRecoveryFrames); h.Add(c.ParryHoldDrainPerFrame); h.Add(c.ParryDriveGain);
            h.Add(c.ParryDriveRushFrames); h.Add(c.ParryDriveRushActFrame); h.Add(c.CancelDriveRushFrames);
            h.Add(c.CancelDriveRushActFrame); h.Add(c.DriveRushMoveFrames); h.Add(c.DriveRushSpeed);
            h.Add(c.DriveRushStunBonus); h.Add(c.DriveRushScalingPercent);
            h.Add(c.WallSplatFrames); h.Add(c.WallSplatDistance); h.Add(c.WallSplatRoom); h.Add(c.CrumpleFrames); h.Add(c.BurnoutStunFrames);
            h.Add(c.SuperBar); h.Add(c.SuperBars);
            h.Add(c.SuperGainOnHitPercent); h.Add(c.SuperGainOnBlockPercent); h.Add(c.SuperGainWhenHitPercent);
            h.Add(c.CounterHitstunBonus); h.Add(c.PunishCounterHitstunBonus); h.Add(c.CounterDamagePercent);
            h.Add(c.PunishCounterThrowDamagePercent); h.Add(c.ThrowStartup); h.Add(c.ThrowTechWindow);
            h.Add(c.PerfectParryWindow); h.Add(c.PerfectParryScalingPercent);
            h.Add(c.PauseLight); h.Add(c.PauseMedium); h.Add(c.PauseHeavy); h.Add(c.PauseSpecialLight); h.Add(c.PauseSpecialMedium); h.Add(c.PauseSpecialHeavy);
            h.Add(c.PauseDriveImpact); h.Add(c.PauseSuperHit); h.Add(c.PauseSuperLast); h.Add(c.PauseThrow); h.Add(c.PauseRoundEnd); h.Add(c.PauseBlockedPercent);
            h.Add(c.SlowHeavyPercent); h.Add(c.SlowHeavyFrames);
            h.Add(c.SlowSpecialPercent); h.Add(c.SlowSpecialFrames);
            h.Add(c.SlowSpecialFarPercent); h.Add(c.SlowSpecialFarFrames);
            h.Add(c.SlowDriveImpactPercent); h.Add(c.SlowDriveImpactFrames);
            h.Add(c.SlowSuperFirstPercent); h.Add(c.SlowSuperFirstFrames);
            h.Add(c.SlowSuperLastPercent); h.Add(c.SlowSuperLastFrames);
            h.Add(c.SlowCriticalLastPercent); h.Add(c.SlowCriticalLastFrames);
            h.Add(c.SlowRoundEndPercent); h.Add(c.SlowRoundEndFrames);
            h.Add(c.SlowEaseFrames); h.Add(c.SlowFarDistance);
            h.Add(c.JuggleGravity); h.Add(c.KnockdownFrames); h.Add(c.ThrowTechFrames); h.Add(c.ThrowTechPushback);
            h.Add(c.ThrowHoldFrames); h.Add(c.BackDashThrowInvulnFrames); h.Add(c.RoundReadyFrames); h.Add(c.RoundEndFrames); h.Add(c.FinishWindowFrames);
            h.Add(c.RoundTimerCounts); h.Add(c.FramesPerTimerCount); h.Add(c.RoundsToWin);
            h.Add(c.SuperFreezeFrames); h.Add(c.CriticalArtFreezeFrames);
            h.Add(c.InputBufferFrames); h.Add(c.MotionWindow); h.Add(c.SuperMotionWindow);
            h.Add(c.ButtonAfterMotionWindow); h.Add(c.DashInputWindow); h.Add(c.TwoButtonWindow);
            h.Add(c.WalkForwardSpeed); h.Add(c.WalkBackSpeed); h.Add(c.PreJumpFrames); h.Add(c.JumpAirFrames);
            h.Add(c.JumpHeight); h.Add(c.JumpForwardDistance); h.Add(c.JumpBackDistance); h.Add(c.LandingFrames); h.Add(c.KneelLandingFrames);
            h.Add(c.DashForwardFrames); h.Add(c.DashForwardMoveFrames); h.Add(c.DashForwardDistance);
            h.Add(c.DashBackFrames); h.Add(c.DashBackMoveFrames); h.Add(c.DashBackDistance);
            h.Add(c.StageHalfWidth); h.Add(c.MaxSeparation); h.Add(c.StartDistance);
            h.Add(c.StandPushHalfWidth); h.Add(c.StandPushHeight); h.Add(c.CrouchPushHeight);
            h.Add(c.AirPushHalfWidth); h.Add(c.AirPushBottom); h.Add(c.AirPushHeight);
            return h.Value;
        }
    }
}
