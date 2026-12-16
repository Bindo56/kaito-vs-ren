namespace ConceptHaus.Fighting.Sim
{
    /// <summary>Velocity per action, gravity and landing. Runs after the state machine each tick.</summary>
    public static class Movement
    {
        public static void Apply(ref FighterState f, int player, int frame, RulesTable rules, SimEvents events)
        {
            var c = rules.Config;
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
                default:
                    if (!f.Airborne) f.VelX = 0;
                    break;
            }

            f.X += f.VelX;
            if (!f.Airborne) return;

            // Move, then apply gravity. RulesTable picks JumpVelocity so this lands after JumpAirFrames.
            f.Y += f.VelY;
            f.VelY -= rules.Gravity;
            if (f.Y <= 0)
            {
                f.Y = 0;
                f.VelX = 0;
                f.VelY = 0;
                f.Flags &= ~FighterFlags.Airborne;
                f.Start(ActionId.Landing);
                events.Add(SimEventType.Land, player, frame);
            }
        }
    }
}
