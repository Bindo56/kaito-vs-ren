namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// The fighter state machine. The whole state is <see cref="FighterState.Action"/> plus
    /// <see cref="FighterState.ActionFrame"/>; this class decides each tick whether to keep the action,
    /// finish it, cancel it or start a new one from the buffered command and held direction.
    /// </summary>
    public static class FighterLogic
    {
        public static void Tick(ref FighterState f, int player, int frame, SimData data, SimEvents events)
        {
            var table = data.Character(player);
            var c = data.Rules.Config;
            bool frozen = f.Hitstop > 0;
            CommandBuffer.Update(ref f, table, data.Rules, frozen);
            if (frozen)
            {
                f.Hitstop--;
                return;
            }

            f.ActionFrame++;
            switch (f.ActionId)
            {
                case ActionId.PreJump:
                    f.JumpDir = JumpDirection(f.Input.Numpad(0, f.Facing), f.JumpDir);
                    if (f.ActionFrame > c.PreJumpFrames) TakeOff(ref f, player, frame, data.Rules, events);
                    break;

                case ActionId.Jump:
                    TryAirMove(ref f, player, frame, table, events);
                    break;

                case ActionId.Landing:
                    if (f.ActionFrame > c.LandingFrames) Neutral(ref f, player, frame, table, events);
                    break;

                case ActionId.DashForward:
                    if (f.ActionFrame > c.DashForwardFrames) Neutral(ref f, player, frame, table, events);
                    break;

                case ActionId.DashBack:
                    if (f.ActionFrame > c.DashBackFrames) Neutral(ref f, player, frame, table, events);
                    break;

                case ActionId.Hitstun:
                case ActionId.CrouchHitstun:
                case ActionId.Blockstun:
                case ActionId.CrouchBlockstun:
                case ActionId.Knockdown:
                case ActionId.ThrowHold:
                case ActionId.ThrowTech:
                    if (--f.Stun <= 0)
                    {
                        f.Stun = 0;
                        Neutral(ref f, player, frame, table, events);
                    }
                    break;

                case ActionId.AirHit:   // Movement lands it
                case ActionId.Thrown:   // Throws runs it
                case ActionId.KO:
                    break;

                default:
                    if (f.InMove) MoveTick(ref f, player, frame, table, events);
                    else Neutral(ref f, player, frame, table, events);
                    break;
            }
        }

        static void MoveTick(ref FighterState f, int player, int frame, CharacterTable table, SimEvents events)
        {
            var m = table.MoveFor(f.Action);

            if (f.Buffered == Command.Move && (f.Move & MoveFlags.Contact) != 0)
            {
                var next = table.Moves[f.BufferedMove];
                if (CanCancel(m.CancelsAt(f.ActionFrame), next))
                {
                    StartMove(ref f, f.BufferedMove, player, frame, table, events);
                    return;
                }
            }

            if (f.ActionFrame > m.Total)
            {
                if (f.Airborne)
                {
                    f.Start(ActionId.Jump);
                    f.Flags |= FighterFlags.AirActionUsed;
                }
                else Neutral(ref f, player, frame, table, events);
            }
        }

        static bool CanCancel(CancelKinds kinds, MoveDef next)
        {
            if (kinds == CancelKinds.None) return false;
            if ((kinds & CancelKinds.Chain) != 0 && next.IsLight && next.Posture != Posture.Airborne) return true;
            if ((kinds & CancelKinds.Special) != 0 && (next.Kind == MoveKind.Special || next.Kind == MoveKind.Super)) return true;
            if ((kinds & CancelKinds.Super) != 0 && next.Kind == MoveKind.Super) return true;
            return false;
        }

        /// <summary>Actionable: pick the next action from the buffer first, then from the held direction.</summary>
        static void Neutral(ref FighterState f, int player, int frame, CharacterTable table, SimEvents events)
        {
            f.ResetCombo();
            f.Flags &= ~FighterFlags.KnockdownOnLanding;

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
                case Command.Move:
                    if (table.Moves[f.BufferedMove].Posture != Posture.Airborne)
                    {
                        StartMove(ref f, f.BufferedMove, player, frame, table, events);
                        return;
                    }
                    break;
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

        static void TryAirMove(ref FighterState f, int player, int frame, CharacterTable table, SimEvents events)
        {
            if (f.Buffered != Command.Move || (f.Flags & FighterFlags.AirActionUsed) != 0) return;
            if (table.Moves[f.BufferedMove].Posture != Posture.Airborne) return;
            StartMove(ref f, f.BufferedMove, player, frame, table, events);
            f.Flags |= FighterFlags.AirActionUsed;
        }

        public static void StartMove(ref FighterState f, int moveIndex, int player, int frame, CharacterTable table, SimEvents events)
        {
            var m = table.Moves[moveIndex];
            CommandBuffer.Clear(ref f);
            f.Action = CharacterTable.ActionFor(moveIndex);
            f.ActionFrame = 1;
            f.Move = MoveFlags.None;
            f.HitsLanded = 0;
            f.Drive -= m.Command.DriveCost;
            if (f.Drive < 0) f.Drive = 0;
            events.Add(SimEventType.MoveStart, player, frame, moveIndex);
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
            f.Flags &= ~FighterFlags.AirActionUsed;
            f.VelY = rules.JumpVelocity;
            f.VelX = f.JumpDir > 0 ? f.Facing * rules.JumpForwardSpeed
                   : f.JumpDir < 0 ? -f.Facing * rules.JumpBackSpeed
                   : 0;
            events.Add(SimEventType.Jump, player, frame);
        }
    }
}
