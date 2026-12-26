namespace ConceptHaus.Fighting.Sim
{
    public enum FinisherId : byte
    {
        None,
        WashedAway,
        BurntPage,
        FrozenSolid,
    }

    /// <summary>One finisher: whose it is, what the winner enters for it, and how long its film runs.</summary>
    public sealed class FinisherDef
    {
        public readonly FinisherId Id;
        /// <summary>Name of the character who has it.</summary>
        public readonly string Character;
        public readonly string Title;
        /// <summary><see cref="Motion.DownDown"/>, or <see cref="Motion.QuarterCircleForward"/> for down, then forward.</summary>
        public readonly Motion Motion;
        public readonly InputBits Button;
        public readonly short Frames;

        public FinisherDef(FinisherId id, string character, string title, Motion motion, InputBits button, int frames)
        {
            Id = id; Character = character; Title = title; Motion = motion; Button = button; Frames = (short)frames;
        }
    }

    /// <summary>
    /// The finishers, and how one is entered. A finisher follows the K.O. that decides the match: the loser stays on their feet
    /// (<see cref="ActionId.Dazed"/>), and the winner has a few seconds to enter the command (<see cref="RoundPhase.Finish"/>).
    /// The sim only knows which one it is and how long it takes. What it looks like is the view's.
    /// </summary>
    public static class Finishers
    {
        public static readonly FinisherDef[] All =
        {
            new FinisherDef(FinisherId.WashedAway, "Kaito", "WASHED AWAY", Motion.DownDown, InputBits.HP, 588),
            new FinisherDef(FinisherId.FrozenSolid, "Kaito", "FROZEN SOLID", Motion.QuarterCircleForward, InputBits.HK, 636),
            new FinisherDef(FinisherId.BurntPage, "Ren", "BURNT PAGE", Motion.DownDown, InputBits.HK, 564),
        };

        /// <summary>Frames a command may take from its first direction, and from its last one to the button. Nobody hits back here, so there is time.</summary>
        const int Window = 31, ButtonWindow = 20;

        public static FinisherDef Get(FinisherId id)
        {
            foreach (var f in All) if (f.Id == id) return f;
            return null;
        }

        public static bool Has(string character)
        {
            foreach (var f in All) if (f.Character == character) return true;
            return false;
        }

        /// <summary>The finisher that the newest input completes, or None.</summary>
        public static FinisherId Read(ref InputHistory h, int facing, string character)
        {
            foreach (var f in All)
                if (f.Character == character && h.PressedNow(f.Button) != 0 && MotionParser.Taps(ref h, facing, f.Motion, Window, ButtonWindow)) return f.Id;
            return FinisherId.None;
        }

        /// <summary>What to hold on a frame of entering the command, for the CPU: 0 is its first frame.</summary>
        public static InputFrame Entry(FinisherDef f, int frame, int facing)
        {
            const int hold = 5;
            if (frame < 0 || frame >= 4 * hold) return InputFrame.Neutral;
            bool twice = f.Motion == Motion.DownDown;
            int numpad = frame < hold ? 2 : frame < 2 * hold ? (twice ? 5 : 3) : twice ? 2 : 6;
            return InputFrame.FromNumpad(numpad, facing, frame >= 3 * hold ? f.Button : InputBits.None);
        }
    }
}
