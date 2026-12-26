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

            Gauges.Regen(ref f, player, frame, c, events);
            f.ActionFrame++;
            if (f.LandAge > 0 && f.LandAge < short.MaxValue) f.LandAge++;
            switch (f.ActionId)
            {
                case ActionId.PreJump:
                    f.JumpDir = JumpDirection(f.Input.Numpad(0, f.Facing), f.JumpDir);
                    if (f.ActionFrame > c.PreJumpFrames) TakeOff(ref f, player, frame, data.Rules, events);
                    break;

                case ActionId.Jump:
                    TryAirMove(ref f, player, frame, table, c, events);
                    break;

                case ActionId.Landing:
                    if (f.ActionFrame > c.LandingFrames) Neutral(ref f, player, frame, table, c, events);
                    break;

                case ActionId.DashForward:
                    if (f.ActionFrame > c.DashForwardFrames) Neutral(ref f, player, frame, table, c, events);
                    break;

                case ActionId.DashBack:
                    if (f.ActionFrame > c.DashBackFrames) Neutral(ref f, player, frame, table, c, events);
                    break;

                case ActionId.Parry:
                    ParryTick(ref f, player, frame, table, c, events);
                    break;

                case ActionId.DriveRush:
                    DriveRushTick(ref f, player, frame, table, c, events);
                    break;

                case ActionId.Hitstun:
                case ActionId.CrouchHitstun:
                case ActionId.Blockstun:
                case ActionId.CrouchBlockstun:
                case ActionId.Knockdown:
                case ActionId.ThrowHold:
                case ActionId.ThrowTech:
                case ActionId.ParryRecovery:
                    if (--f.Stun <= 0)
                    {
                        f.Stun = 0;
                        Neutral(ref f, player, frame, table, c, events);
                    }
                    break;

                case ActionId.Crumple:
                    if (--f.Stun <= 0)
                    {
                        f.Start(ActionId.Knockdown);
                        f.HitZone = HitZone.Slumped;
                        f.Stun = (short)c.KnockdownFrames;
                        events.Add(SimEventType.Knockdown, player, frame);
                    }
                    break;

                case ActionId.WallSplat:
                    if (--f.Stun <= 0)
                    {
                        // Slides off the wall and falls.
                        f.Stun = 0;
                        f.Start(ActionId.AirHit);
                        f.HitZone = HitZone.Walled;
                        f.Flags |= FighterFlags.KnockdownOnLanding;
                        f.VelY = 0;
                    }
                    break;

                case ActionId.AirHit:   // Movement lands it
                case ActionId.Thrown:   // Throws runs it
                case ActionId.KO:
                case ActionId.Dazed:
                    break;

                default:
                    if (f.InMove) MoveTick(ref f, player, frame, table, c, events);
                    else Neutral(ref f, player, frame, table, c, events);
                    break;
            }
        }

        static void MoveTick(ref FighterState f, int player, int frame, CharacterTable table, in RulesConfig c, SimEvents events)
        {
            var m = table.MoveFor(f.Action);
            bool contact = (f.Move & MoveFlags.Contact) != 0;

            if (contact && f.Buffered == Command.Move)
            {
                var next = table.Moves[f.BufferedMove];
                if (CanCancel(m.CancelsAt(f.ActionFrame), next))
                {
                    StartMove(ref f, f.BufferedMove, player, frame, table, c, events);
                    return;
                }
            }

            // Cancel Drive Rush: 66 from a special-cancelable normal that made contact.
            if (contact && f.Buffered == Command.DashForward && m.Kind == MoveKind.Normal && !f.Airborne &&
                (m.CancelsAt(f.ActionFrame) & CancelKinds.Special) != 0 && Gauges.CanSpendDrive(f, c.CancelDriveRushCost))
            {
                StartDriveRush(ref f, fromParry: false, player, frame, c, events);
                return;
            }

            if (f.ActionFrame > m.Total)
            {
                if (f.Airborne)
                {
                    f.Start(ActionId.Jump);
                    f.Flags |= FighterFlags.AirActionUsed;
                }
                else Neutral(ref f, player, frame, table, c, events);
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
        static void Neutral(ref FighterState f, int player, int frame, CharacterTable table, in RulesConfig c, SimEvents events)
        {
            f.ResetCombo();
            f.Flags &= ~(FighterFlags.KnockdownOnLanding | FighterFlags.DriveRushBonus | FighterFlags.DriveRushScaling |
                         FighterFlags.Parried);

            if (f.Health <= 0)
            {
                // beaten in the last round: up once more, and then the legs give way
                f.Start(ActionId.Dazed);
                return;
            }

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
                case Command.Parry:
                    StartParry(ref f, player, frame, c, events);
                    return;
                case Command.Move:
                    if (table.Moves[f.BufferedMove].Posture != Posture.Airborne)
                    {
                        StartMove(ref f, f.BufferedMove, player, frame, table, c, events);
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
            else if (dir <= 3)
            {
                if (f.ActionId != ActionId.Crouch) LeaveKnee(ref f);
                f.Continue(ActionId.Crouch);
            }
            else
            {
                if (f.ActionId == ActionId.Crouch) LeaveKnee(ref f);
                if (dir == 5 || GetsUpFirst(f, table, c)) f.Continue(ActionId.Stand);
                else f.Continue(dir == 6 ? ActionId.WalkForward : ActionId.WalkBack);
            }
        }

        /// <summary>
        /// Down on one knee after a jumping punch, or after being hit out of the air and landing on the feet: a held direction alone does not walk yet. Only the steps wait. Everything
        /// that is pressed has been looked at before this, and blocking goes by the direction held.
        /// </summary>
        static bool GetsUpFirst(in FighterState f, CharacterTable table, in RulesConfig c) =>
            f.LandAge > 0 && f.LandAge <= c.KneelLandingFrames
            && (f.AirMove == FighterState.Recovered || f.AirMove > 0 && table.Moves[f.AirMove - 1].IsPunch);

        /// <summary>Frames after touchdown on which a crouch still begins or ends on the knee. After them it is a crouch like any other.</summary>
        public const int KneelFrames = 10;

        static void LeaveKnee(ref FighterState f)
        {
            if (f.LandAge > KneelFrames) f.ForgetLanding();
        }

        // ------------------------------------------------------------------ Drive Parry and Drive Rush

        static void StartParry(ref FighterState f, int player, int frame, in RulesConfig c, SimEvents events)
        {
            CommandBuffer.Clear(ref f);
            f.Start(ActionId.Parry);
            f.Move = MoveFlags.None;
            f.Flags &= ~FighterFlags.Parried;
            f.VelX = 0;
            Gauges.LoseDrive(ref f, c.ParryCost, player, frame, c, events);
        }

        /// <summary>
        /// Active while MP+MK is held (at least the minimum frames), draining Drive. Released after parrying
        /// something it ends at once; released empty-handed it has a long, punishable recovery. 66 turns it
        /// into a Drive Rush, and after a successful parry any move can come out.
        /// </summary>
        static void ParryTick(ref FighterState f, int player, int frame, CharacterTable table, in RulesConfig c, SimEvents events)
        {
            if (f.ActionFrame > 1) Gauges.LoseDrive(ref f, c.ParryHoldDrainPerFrame, player, frame, c, events);

            if (f.Buffered == Command.DashForward && Gauges.CanSpendDrive(f, c.ParryDriveRushCost))
            {
                StartDriveRush(ref f, fromParry: true, player, frame, c, events);
                return;
            }

            bool parried = (f.Flags & FighterFlags.Parried) != 0;
            if (parried && f.Buffered == Command.Move && table.Moves[f.BufferedMove].Posture != Posture.Airborne)
            {
                StartMove(ref f, f.BufferedMove, player, frame, table, c, events);
                return;
            }

            bool held = f.Input.Held(InputBits.MP | InputBits.MK);
            if (f.Burnout || (!held && f.ActionFrame >= c.ParryMinFrames))
            {
                if (parried) Neutral(ref f, player, frame, table, c, events);
                else
                {
                    f.Start(ActionId.ParryRecovery);
                    f.Stun = (short)c.ParryRecoveryFrames;
                }
            }
        }

        public static void StartDriveRush(ref FighterState f, bool fromParry, int player, int frame, in RulesConfig c, SimEvents events)
        {
            CommandBuffer.Clear(ref f);
            Gauges.LoseDrive(ref f, fromParry ? c.ParryDriveRushCost : c.CancelDriveRushCost, player, frame, c, events);
            f.Start(ActionId.DriveRush);
            f.Stun = (short)(fromParry ? c.ParryDriveRushFrames : c.CancelDriveRushFrames);
            f.DriveRushAct = (byte)(fromParry ? c.ParryDriveRushActFrame : c.CancelDriveRushActFrame);
            f.Flags = (f.Flags & ~FighterFlags.Parried) | FighterFlags.DriveRushScaling;
            events.Add(SimEventType.DriveRush, player, frame, fromParry ? 0 : 1);
        }

        /// <summary>Runs forward; from its act frame any grounded move comes out with the Drive Rush bonus.</summary>
        static void DriveRushTick(ref FighterState f, int player, int frame, CharacterTable table, in RulesConfig c, SimEvents events)
        {
            if (f.ActionFrame >= f.DriveRushAct && f.Buffered == Command.Move &&
                table.Moves[f.BufferedMove].Posture != Posture.Airborne)
            {
                StartMove(ref f, f.BufferedMove, player, frame, table, c, events);
                if (table.MoveFor(f.Action).Kind == MoveKind.Normal) f.Flags |= FighterFlags.DriveRushBonus;
                return;
            }
            if (f.ActionFrame > f.Stun)
            {
                f.Stun = 0;
                Neutral(ref f, player, frame, table, c, events);
            }
        }

        // ------------------------------------------------------------------ moves

        static void TryAirMove(ref FighterState f, int player, int frame, CharacterTable table, in RulesConfig c, SimEvents events)
        {
            if (f.Buffered != Command.Move || (f.Flags & FighterFlags.AirActionUsed) != 0) return;
            if (table.Moves[f.BufferedMove].Posture != Posture.Airborne) return;
            StartMove(ref f, f.BufferedMove, player, frame, table, c, events);
            f.Flags |= FighterFlags.AirActionUsed;
        }

        public static void StartMove(ref FighterState f, int moveIndex, int player, int frame, CharacterTable table,
            in RulesConfig c, SimEvents events)
        {
            var m = table.Moves[moveIndex];
            CommandBuffer.Clear(ref f);
            f.Action = CharacterTable.ActionFor(moveIndex);
            f.ActionFrame = 1;
            f.Move = MoveFlags.None;
            f.HitsLanded = 0;
            f.ArmorUsed = 0;
            f.AirMove = (short)(m.Posture == Posture.Airborne ? moveIndex + 1 : 0);
            f.LandAge = 0;
            f.Stun = 0;
            f.Flags &= ~(FighterFlags.DriveRushBonus | FighterFlags.Parried);
            Gauges.LoseDrive(ref f, m.Command.DriveCost, player, frame, c, events);
            if (m.Command.SuperCost > 0)
            {
                Gauges.SpendSuper(ref f, m.Command.SuperCost, c);
                events.Add(SimEventType.SuperStart, player, frame, moveIndex);
            }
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
