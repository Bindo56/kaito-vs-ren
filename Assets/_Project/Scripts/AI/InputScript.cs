using System;
using ConceptHaus.Fighting.Sim;

namespace ConceptHaus.Fighting.AI
{
    public enum StepKind : byte
    {
        Press,          // input a move's command (motion digits, then the button on the last one)
        Hold,           // hold a direction (and buttons) for some frames
        WaitHit,        // hold until the combo counter reaches the next hit; abort if blocked or missed
        WaitRecovery,   // until the own move has at most N frames left
        WaitDriveRush,  // until a Drive Rush can attack
        WaitLanding,
        JumpIn,         // jump forward and press the button on the way down
        DriveRush,      // 66 out of a cancelable normal
    }

    public struct Step
    {
        public StepKind Kind;
        public MoveInfo Move;
        public int Numpad;
        public int Frames;
        public InputBits Buttons;

        public static Step Press(MoveInfo m) => new Step { Kind = StepKind.Press, Move = m };
        public static Step Hold(int numpad, int frames, InputBits buttons = InputBits.None) =>
            new Step { Kind = StepKind.Hold, Numpad = numpad, Frames = frames, Buttons = buttons };
        public static Step WaitHit() => new Step { Kind = StepKind.WaitHit };
        public static Step WaitRecovery(int framesLeft) => new Step { Kind = StepKind.WaitRecovery, Frames = framesLeft };
        public static Step WaitLanding() => new Step { Kind = StepKind.WaitLanding };
        public static Step JumpIn(MoveInfo m) => new Step { Kind = StepKind.JumpIn, Move = m };
        public static Step DriveRush() => new Step { Kind = StepKind.DriveRush };
    }

    /// <summary>
    /// The executor: plays a list of steps out as one <see cref="InputFrame"/> per tick, the way a player's
    /// hands would. Motions and buttons come from each move's command, link timing from waiting on the
    /// combo counter and the own move's recovery, as the combo tests do. Level-based errors press late.
    /// </summary>
    public sealed class InputScript
    {
        const int WaitLimit = 90;
        const int HitLimit = 45;

        Step[] _steps = new Step[24];
        int _count;
        int _index;
        int _sub;          // progress inside the current step
        int _waited;
        int _lateBy;       // execution error: frames to wait before the next press
        int _hitTarget;
        int _holdNumpad = 5;
        bool _confirmed;
        short _selfFrame, _selfAction, _foeFrame, _foeAction; // as last seen

        public bool Active => _index < _count;
        /// <summary>True once the script was cut short (blocked, whiffed or dropped).</summary>
        public bool Aborted { get; private set; }
        /// <summary>Hits this script has confirmed so far.</summary>
        public int HitsConfirmed { get; private set; }

        public void Clear()
        {
            _count = 0;
            _index = 0;
            Aborted = false;
        }

        public void Begin(Step[] steps, int length, int baseHits)
        {
            if (_steps.Length < length) _steps = new Step[length];
            Array.Copy(steps, _steps, length);
            _count = length;
            _index = 0;
            _sub = 0;
            _waited = 0;
            _lateBy = 0;
            _hitTarget = baseHits;
            _holdNumpad = 5;
            _confirmed = false;
            HitsConfirmed = 0;
            Aborted = false;
        }

        public void Begin(Step single) => Begin(new[] { single }, 1, 0);

        /// <param name="self">The CPU's own fighter, now.</param>
        /// <param name="table">The CPU's own move table, for its moves' lengths.</param>
        /// <param name="foe">The opponent now, read only for the combo counter and blockstun (hit confirm).</param>
        public InputFrame Next(in FighterState self, in FighterState foe, CharacterTable table, in RulesConfig rules, ref uint rng, int dropPercent)
        {
            while (_index < _count)
            {
                ref var step = ref _steps[_index];
                switch (step.Kind)
                {
                    case StepKind.Press:
                    {
                        if (_sub == 0 && _index > 0 && _lateBy == 0 && dropPercent > 0 && Rng.Chance(ref rng, dropPercent))
                            _lateBy = 4 + Rng.Range(ref rng, 7);
                        if (_lateBy > 0)
                        {
                            _lateBy--;
                            if (_lateBy > 0) return Pad(_holdNumpad, self.Facing);
                        }
                        var input = PressFrame(step.Move, _sub, self.Facing, out bool last);
                        _sub++;
                        if (last) Advance(step.Move.Def.Posture == Posture.Crouching ? 2 : 5);
                        return input;
                    }
                    case StepKind.Hold:
                        if (_sub < step.Frames)
                        {
                            _sub++;
                            if (_sub == step.Frames) Advance(_holdNumpad);
                            return InputFrame.FromNumpad(step.Numpad, self.Facing, step.Buttons);
                        }
                        Advance(_holdNumpad);
                        continue;
                    case StepKind.WaitHit:
                        if (foe.ComboHits >= _hitTarget + 1)
                        {
                            _hitTarget = foe.ComboHits;
                            HitsConfirmed++;
                            _confirmed = true;
                            Advance(_holdNumpad);
                            continue;
                        }
                        if (foe.ActionId.IsBlockstun() || foe.ActionId == ActionId.Parry || WaitedOver(HitLimit, self, foe) ||
                            (_confirmed && foe.ComboHits == 0))
                            return Abort(self.Facing);
                        return Pad(_holdNumpad, self.Facing);
                    case StepKind.WaitRecovery:
                        if (!self.InMove) { Advance(_holdNumpad); continue; }
                        if (self.Hitstop == 0 && SelfFramesLeft(self, table) <= step.Frames) { Advance(_holdNumpad); continue; }
                        if (WaitedOver(WaitLimit, self, foe)) return Abort(self.Facing);
                        return Pad(_holdNumpad, self.Facing);
                    case StepKind.WaitLanding:
                        if (!self.Airborne && self.ActionId != ActionId.Jump) { Advance(2); continue; }
                        if (WaitedOver(WaitLimit, self, foe)) return Abort(self.Facing);
                        return Pad(2, self.Facing);
                    case StepKind.DriveRush:
                        // 6, 5, 6 on three frames, then hold forward until the rush can attack.
                        if (_sub < 3)
                        {
                            int digit = _sub == 1 ? 5 : 6;
                            _sub++;
                            return Pad(digit, self.Facing);
                        }
                        if (self.ActionId == ActionId.DriveRush && self.ActionFrame >= rules.CancelDriveRushActFrame - 2)
                        {
                            Advance(5);
                            continue;
                        }
                        if (WaitedOver(40, self, foe)) return Abort(self.Facing);
                        return Pad(6, self.Facing);
                    case StepKind.JumpIn:
                        if (_sub < 4)
                        {
                            _sub++;
                            return Pad(9, self.Facing);
                        }
                        if (self.ActionId == ActionId.Jump && self.VelY < 0 && self.Y < Units.Cm(135))
                        {
                            var press = InputFrame.FromNumpad(5, self.Facing, step.Move.Def.Command.Buttons);
                            Advance(2);
                            return press;
                        }
                        if (!self.Airborne && self.ActionId != ActionId.PreJump && _sub > 6) return Abort(self.Facing);
                        _sub++;
                        if (WaitedOver(WaitLimit, self, foe)) return Abort(self.Facing);
                        return Pad(9, self.Facing);
                }
            }
            return InputFrame.Neutral;
        }

        /// <summary>Counts one more frame of waiting. Time stands still during a hit pause, so those frames do not count.</summary>
        bool WaitedOver(int limit, in FighterState self, in FighterState foe)
        {
            // nor do the ticks between two frames of slow motion, in which nobody moves on
            bool still = self.ActionFrame == _selfFrame && self.Action == _selfAction && foe.ActionFrame == _foeFrame && foe.Action == _foeAction;
            _selfFrame = self.ActionFrame; _selfAction = self.Action; _foeFrame = foe.ActionFrame; _foeAction = foe.Action;
            if (self.Hitstop == 0 && foe.Hitstop == 0 && !still) _waited++;
            return _waited > limit;
        }

        void Advance(int holdNumpad)
        {
            _holdNumpad = holdNumpad;
            _index++;
            _sub = 0;
            _waited = 0;
        }

        InputFrame Abort(int facing)
        {
            Aborted = true;
            _index = _count;
            return Pad(5, facing);
        }

        static InputFrame Pad(int numpad, int facing) => InputFrame.FromNumpad(numpad, facing);

        static int SelfFramesLeft(in FighterState f, CharacterTable table) =>
            table.IsMove(f.Action) ? table.MoveFor(f.Action).Total - f.ActionFrame : 0;

        /// <summary>The input for frame <paramref name="sub"/> of a move's command.</summary>
        static InputFrame PressFrame(MoveInfo m, int sub, int facing, out bool last)
        {
            var cmd = m.Def.Command;
            string digits = MotionDigits(cmd.Motion);
            var buttons = ButtonsOf(cmd);
            if (digits.Length == 0)
            {
                last = true;
                int numpad = m.Airborne ? 5 : cmd.Posture == Posture.Crouching ? 2 : cmd.RequireBack ? 4 : 5;
                return InputFrame.FromNumpad(numpad, facing, buttons);
            }
            last = sub >= digits.Length - 1;
            int d = digits[Math.Min(sub, digits.Length - 1)] - '0';
            return InputFrame.FromNumpad(d, facing, last ? buttons : InputBits.None);
        }

        public static string MotionDigits(Motion motion)
        {
            switch (motion)
            {
                case Motion.QuarterCircleForward: return "236";
                case Motion.QuarterCircleBack: return "214";
                case Motion.DragonPunch: return "623";
                case Motion.DownDown: return "252";
                case Motion.DoubleQuarterForward: return "236236";
                case Motion.DoubleQuarterBack: return "214214";
                case Motion.DashForward: return "656";
                case Motion.DashBack: return "454";
                default: return "";
            }
        }

        /// <summary>One button for a single-button command, the two lowest for a two-button one.</summary>
        public static InputBits ButtonsOf(in CommandDef cmd)
        {
            int bits = (int)cmd.Buttons;
            int want = cmd.ButtonCount >= 2 ? 2 : 1;
            int result = 0;
            for (int i = 0; i < 16 && want > 0; i++)
            {
                int b = 1 << i;
                if ((bits & b) == 0) continue;
                result |= b;
                want--;
            }
            return (InputBits)result;
        }
    }

    /// <summary>The CPU's own random numbers (xorshift). Separate from the sim's RNG, so it never affects the match state.</summary>
    public static class Rng
    {
        public static uint Next(ref uint s)
        {
            s ^= s << 13;
            s ^= s >> 17;
            s ^= s << 5;
            return s;
        }

        public static int Range(ref uint s, int n) => n <= 1 ? 0 : (int)(Next(ref s) % (uint)n);
        public static bool Chance(ref uint s, int percent) => percent > 0 && Range(ref s, 100) < percent;
    }
}
