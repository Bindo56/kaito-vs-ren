namespace ConceptHaus.Fighting.Sim
{
    /// <summary>
    /// Turns input history into commands and keeps the newest one for a few frames, so a command pressed
    /// slightly early still comes out on the first frame the fighter can act.
    /// </summary>
    public static class CommandBuffer
    {
        public static void Update(ref FighterState f, RulesTable rules)
        {
            var cmd = Read(ref f.Input, f.Facing, rules);
            if (cmd != Command.None)
            {
                f.Buffered = cmd;
                f.BufferAge = 0;
            }
            else if (f.Buffered != Command.None && ++f.BufferAge > rules.Config.InputBufferFrames)
            {
                Clear(ref f);
            }
        }

        public static void Clear(ref FighterState f)
        {
            f.Buffered = Command.None;
            f.BufferAge = 0;
        }

        /// <summary>Highest-priority command started on the newest input frame.</summary>
        public static Command Read(ref InputHistory input, int facing, RulesTable rules)
        {
            switch (MotionParser.DetectDash(ref input, facing, rules.Config.DashInputWindow))
            {
                case Motion.DashForward: return Command.DashForward;
                case Motion.DashBack: return Command.DashBack;
                default: return Command.None;
            }
        }
    }
}
