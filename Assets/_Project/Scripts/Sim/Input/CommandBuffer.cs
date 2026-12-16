namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Turns input history into commands and keeps the newest one for a few frames, so a command pressed
    /// slightly early still comes out on the first frame the fighter can act. The buffer's timer pauses
    /// during hitstop, so cancels pressed during a hit freeze always come out.
    /// </summary>
    public static class CommandBuffer
    {
        public static void Update(ref FighterState f, CharacterTable table, RulesTable rules, bool frozen)
        {
            var cmd = Read(ref f, table, rules, out short move);
            if (cmd != Command.None)
            {
                f.Buffered = cmd;
                f.BufferedMove = move;
                f.BufferAge = 0;
            }
            else if (f.Buffered != Command.None && !frozen && ++f.BufferAge > rules.Config.InputBufferFrames)
            {
                Clear(ref f);
            }
        }

        public static void Clear(ref FighterState f)
        {
            f.Buffered = Command.None;
            f.BufferedMove = 0;
            f.BufferAge = 0;
        }

        /// <summary>
        /// Highest-priority command started on the newest input frame. Attack commands are checked in the
        /// table's priority order (supers, specials, Overdrive, throws, normals); dashes only when no button
        /// was pressed.
        /// </summary>
        public static Command Read(ref FighterState f, CharacterTable table, RulesTable rules, out short move)
        {
            move = 0;
            var c = rules.Config;
            ref var input = ref f.Input;

            if (input.PressedNow(InputBits.Attacks) != 0)
            {
                int dir = input.Numpad(0, f.Facing);
                var posture = f.Airborne ? Posture.Airborne : dir <= 3 ? Posture.Crouching : Posture.Standing;
                bool holdingBack = dir == 1 || dir == 4 || dir == 7;

                for (int i = 0; i < table.CommandCount; i++)
                {
                    int index = table.CommandAt(i);
                    var m = table.Moves[index];
                    var cmd = m.Command;

                    if ((cmd.Posture == Posture.Airborne) != (posture == Posture.Airborne)) continue;
                    if (cmd.Motion == Motion.None && cmd.Posture != posture) continue; // normals and throws
                    if (cmd.RequireBack && !holdingBack) continue;
                    if (cmd.Motion != Motion.None &&
                        !MotionParser.Has(ref input, f.Facing, cmd.Motion, c.MotionWindow, c.SuperMotionWindow, c.ButtonAfterMotionWindow))
                        continue;
                    if (cmd.ButtonCount >= 2)
                    {
                        if (!input.PressedTogether(cmd.Buttons, c.TwoButtonWindow)) continue;
                    }
                    else if (input.PressedNow(cmd.Buttons) == 0) continue;
                    if (f.Drive < cmd.DriveCost) continue; // Overdrive without gauge falls through to the normal version

                    move = (short)index;
                    return Command.Move;
                }
            }

            switch (MotionParser.DetectDash(ref input, f.Facing, c.DashInputWindow))
            {
                case Motion.DashForward: return Command.DashForward;
                case Motion.DashBack: return Command.DashBack;
                default: return Command.None;
            }
        }
    }
}
