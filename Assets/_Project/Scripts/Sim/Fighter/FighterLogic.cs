namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// The fighter state machine. The whole state is <see cref="FighterState.Action"/> plus
    /// <see cref="FighterState.ActionFrame"/>; this class decides each tick whether to keep the action,
    /// finish it, or start a new one from the buffered command and held direction.
    /// </summary>
    public static class FighterLogic
    {
        public static void Tick(ref FighterState f, int player, int frame, RulesTable rules, SimEvents events)
        {
            CommandBuffer.Update(ref f, rules);
            f.ActionFrame++;

            var c = rules.Config;
            switch (f.ActionId)
            {
                case ActionId.PreJump:
                    f.JumpDir = JumpDirection(f.Input.Numpad(0, f.Facing), f.JumpDir);
                    if (f.ActionFrame > c.PreJumpFrames) TakeOff(ref f, player, frame, rules, events);
                    break;

                case ActionId.Jump:
                    break; // Movement lands the fighter.

                case ActionId.Landing:
                    if (f.ActionFrame > c.LandingFrames) Neutral(ref f, player, frame, events);
                    break;

                case ActionId.DashForward:
                    if (f.ActionFrame > c.DashForwardFrames) Neutral(ref f, player, frame, events);
                    break;

                case ActionId.DashBack:
                    if (f.ActionFrame > c.DashBackFrames) Neutral(ref f, player, frame, events);
                    break;

                default:
                    Neutral(ref f, player, frame, events);
                    break;
            }
        }

        /// <summary>Actionable: pick the next action from the buffer first, then from the held direction.</summary>
        static void Neutral(ref FighterState f, int player, int frame, SimEvents events)
        {
            switch (f.Buffered)
            {
                case Command.DashForward:
                    CommandBuffer.Clear(ref f);
                    f.Start(ActionId.DashForward);
                    events.Add(SimEventType.DashForward, player, frame);
                    return;
                case Command.DashBack:
                    CommandBuffer.Clear(ref f);
                    f.Start(ActionId.DashBack);
                    events.Add(SimEventType.DashBack, player, frame);
                    return;
            }

            int dir = f.Input.Numpad(0, f.Facing);
            if (dir >= 7)
            {
                f.Start(ActionId.PreJump);
                f.JumpDir = JumpDirection(dir, 0);
            }
            else if (dir <= 3) f.Continue(ActionId.Crouch);
            else if (dir == 6) f.Continue(ActionId.WalkForward);
            else if (dir == 4) f.Continue(ActionId.WalkBack);
            else f.Continue(ActionId.Stand);
        }

        /// <summary>Up-forward / up-back during pre-jump decide the arc; releasing up keeps the last choice.</summary>
        static sbyte JumpDirection(int numpad, sbyte current)
        {
            if (numpad == 9) return 1;
            if (numpad == 7) return -1;
            if (numpad == 8) return 0;
            return current;
        }

        static void TakeOff(ref FighterState f, int player, int frame, RulesTable rules, SimEvents events)
        {
            f.Start(ActionId.Jump);
            f.Flags |= FighterFlags.Airborne;
            f.VelY = rules.JumpVelocity;
            f.VelX = f.JumpDir > 0 ? f.Facing * rules.JumpForwardSpeed
                   : f.JumpDir < 0 ? -f.Facing * rules.JumpBackSpeed
                   : 0;
            events.Add(SimEventType.Jump, player, frame);
        }
    }
}
