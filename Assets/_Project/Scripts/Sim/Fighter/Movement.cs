namespace ConceptHaus.Fighting.Sim
{
    /// <summary>Velocity per action, scripted move motion, gravity and landing. Skipped while in hitstop.</summary>
    public static class Movement
    {
        public static void Apply(ref FighterState f, int player, int frame, SimData data, SimEvents events)
        {
            var rules = data.Rules;
            var c = rules.Config;
            int gravity = rules.Gravity;

            switch (f.ActionId)
            {
                case ActionId.WalkForward:
                    f.VelX = f.Facing * c.WalkForwardSpeed;
                    break;
                case ActionId.WalkBack:
                    f.VelX = -f.Facing * c.WalkBackSpeed;
                    break;
                case ActionId.DashForward:
                    f.VelX = f.ActionFrame <= c.DashForwardMoveFrames ? f.Facing * rules.DashForwardSpeed : 0;
                    break;
                case ActionId.DashBack:
                    f.VelX = f.ActionFrame <= c.DashBackMoveFrames ? -f.Facing * rules.DashBackSpeed : 0;
                    break;
                case ActionId.Jump:
                    break; // keeps the take-off velocity
                case ActionId.DriveRush:
                    f.VelX = f.ActionFrame <= c.DriveRushMoveFrames ? f.Facing * c.DriveRushSpeed : 0;
                    break;
                case ActionId.WallSplat:
                    f.VelX = 0;
                    f.VelY = 0;
                    return; // pinned until it falls
                case ActionId.AirHit:
                    gravity = c.JuggleGravity;
                    break;
                case ActionId.KO:
                    if (f.Airborne) gravity = c.JuggleGravity;
                    else f.VelX = 0;
                    break;
                default:
                    if (f.InMove) ApplyMoveMotion(ref f, data.Character(player));
                    else if (!f.Airborne) f.VelX = 0;
                    break;
            }

            f.X += f.VelX;
            if (!f.Airborne) return;

            // Move, then apply gravity. RulesTable picks JumpVelocity so a jump lands after JumpAirFrames.
            f.Y += f.VelY;
            f.VelY -= gravity;
            if (f.Y <= 0) Land(ref f, player, frame, data, events);
        }

        static void ApplyMoveMotion(ref FighterState f, CharacterTable table)
        {
            var m = table.MoveFor(f.Action);
            if (m.Posture == Posture.Airborne) return; // air normals keep the jump arc
            if (!f.Airborne) f.VelX = 0;
            for (int i = 0; i < m.Motion.Length; i++)
            {
                var k = m.Motion[i];
                if (f.ActionFrame < k.From || f.ActionFrame > k.To) continue;
                f.VelX = f.Facing * k.VelX;
                if (k.TakeOffVelY != 0 && f.ActionFrame == k.From)
                {
                    f.VelY = k.TakeOffVelY;
                    f.Flags |= FighterFlags.Airborne;
                }
            }
        }

        static void Land(ref FighterState f, int player, int frame, SimData data, SimEvents events)
        {
            f.Y = 0;
            f.VelY = 0;
            f.VelX = 0;
            f.Flags &= ~(FighterFlags.Airborne | FighterFlags.AirActionUsed);

            switch (f.ActionId)
            {
                case ActionId.AirHit:
                    if ((f.Flags & FighterFlags.KnockdownOnLanding) != 0)
                    {
                        f.Flags &= ~FighterFlags.KnockdownOnLanding;
                        f.Start(ActionId.Knockdown);
                        if (f.HitZone != HitZone.Walled) f.HitZone = HitZone.Falling; // a hit on the way down has set its own
                        f.Stun = (short)data.Rules.Config.KnockdownFrames;
                        events.Add(SimEventType.Knockdown, player, frame);
                    }
                    else
                    {
                        f.Start(ActionId.Landing);
                        f.AirMove = FighterState.Recovered;
                        f.LandAge = 1;
                    }
                    break;
                case ActionId.KO:
                    break;
                default:
                    // Air normals end on landing; grounded moves that rose (uppercuts) finish their recovery.
                    if (!f.InMove || data.Character(player).MoveFor(f.Action).Posture == Posture.Airborne)
                    {
                        f.Start(ActionId.Landing);
                        if (f.AirMove > 0) f.LandAge = 1;
                    }
                    break;
            }
            events.Add(SimEventType.Land, player, frame);
        }
    }
}
